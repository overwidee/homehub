"""HomeHub LG webOS — внутренний сервис управления LG Smart TV (webOS).

Обёртка над библиотекой aiowebostv: сопряжение по подтверждению на экране ТВ
(ключ клиента сохраняется в томе), отправка кнопок пульта, управление питанием,
громкостью, входами HDMI и запуск приложений. Сервис не публикуется наружу:
хаб обращается к нему по внутренней сети Docker.
"""

from __future__ import annotations

import asyncio
import hashlib
import json
import logging
import os
import time
from contextlib import asynccontextmanager, suppress
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from aiowebostv import (
    WebOsClient,
    WebOsTvCommandError,
    WebOsTvConnectionError,
    WebOsTvPairError,
    WebOsTvWakeError,
)
from aiowebostv.buttons import BUTTONS
from fastapi import FastAPI, HTTPException, Query, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import BaseModel

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s [webostv] %(message)s")
logger = logging.getLogger("webostv")

DATA_DIR = Path(os.environ.get("WEBOSTV_DATA_DIR", "/data"))
DATA_DIR.mkdir(parents=True, exist_ok=True)
DEFAULT_HOST = os.environ.get("WEBOSTV_HOST", "").strip()
RECONNECT_DELAY_SECONDS = 8.0

KNOWN_APPS = {
    "com.webos.app.hdmi1": "HDMI 1",
    "com.webos.app.hdmi2": "HDMI 2",
    "com.webos.app.hdmi3": "HDMI 3",
    "com.webos.app.hdmi4": "HDMI 4",
    "com.webos.app.livetv": "Эфирное ТВ",
    "com.webos.app.browser": "Браузер",
    "netflix": "Netflix",
    "youtube.leanback.v4": "YouTube",
    "com.webos.app.settings": "Настройки",
}

ALLOWED_BUTTONS = set(BUTTONS)


@dataclass
class Session:
    tv_id: str
    host: str
    folder: Path
    client: WebOsClient | None = None
    paired: bool = False
    pairing: bool = False
    connected: bool = False
    is_on: bool | None = None
    is_screen_on: bool | None = None
    current_app: str | None = None
    volume: int | None = None
    muted: bool | None = None
    sound_output: str | None = None
    apps: dict[str, dict[str, Any]] = field(default_factory=dict)
    inputs: list[dict[str, Any]] = field(default_factory=list)
    device: dict[str, Any] | None = None
    mac: str | None = None
    error: str | None = None
    pair_task: asyncio.Task[None] | None = None
    connect_task: asyncio.Task[None] | None = None
    last_connect_attempt: float = 0.0
    lock: asyncio.Lock = field(default_factory=asyncio.Lock)


sessions: dict[str, Session] = {}


def _session_dir(tv_id: str) -> Path:
    digest = hashlib.sha256(tv_id.encode("utf-8")).hexdigest()[:24]
    return DATA_DIR / digest


def _key_file(session: Session) -> Path:
    return session.folder / "key.json"


def _load_key(session: Session) -> None:
    try:
        data = json.loads(_key_file(session).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return
    key = data.get("clientKey")
    if isinstance(key, str) and key:
        session.paired = True
    saved_mac = data.get("mac")
    if isinstance(saved_mac, str) and saved_mac and not session.mac:
        session.mac = saved_mac


def _save_key(session: Session) -> None:
    client = session.client
    if client is None or not client.client_key:
        return
    try:
        session.folder.mkdir(parents=True, exist_ok=True)
        _key_file(session).write_text(
            json.dumps({"clientKey": client.client_key, "mac": session.mac}, ensure_ascii=False),
            encoding="utf-8",
        )
    except OSError as exc:
        logger.warning("Не удалось сохранить ключ сопряжения: %s", exc)


def _remove_key(session: Session) -> None:
    try:
        _key_file(session).unlink(missing_ok=True)
    except OSError:
        pass


def _apply_state(session: Session, state: Any) -> None:
    """Переносит состояние webOS в сессию (только для живого соединения)."""
    client = session.client
    if client is None or not client.is_connected():
        session.connected = False
        return

    session.connected = True
    session.is_on = bool(state.is_on)
    session.is_screen_on = bool(state.is_screen_on)
    session.current_app = state.current_app_id or None
    session.volume = state.volume
    session.muted = state.muted
    session.sound_output = state.sound_output or None

    if state.apps:
        session.apps = {
            app_id: {"id": app_id, "title": (app or {}).get("title") or KNOWN_APPS.get(app_id, app_id)}
            for app_id, app in state.apps.items()
        }
    if state.inputs:
        inputs = []
        for item in state.inputs.values():
            app_id = item.get("appId") or item.get("id")
            label = item.get("label") or item.get("id") or KNOWN_APPS.get(app_id, app_id)
            inputs.append({"id": item.get("id") or app_id, "appId": app_id, "label": label})
        session.inputs = sorted(inputs, key=lambda x: str(x.get("label") or ""))
    elif not session.inputs:
        # Если ТВ не отдал список входов, показываем хотя бы HDMI 1–4.
        session.inputs = [
            {"id": f"HDMI_{i}", "appId": f"com.webos.app.hdmi{i}", "label": f"HDMI {i}"}
            for i in range(1, 5)
        ]

    info = client.tv_info
    hello = info.hello or {}
    system = info.system or {}
    software = info.software or {}
    model = hello.get("modelName") or system.get("modelName") or system.get("model_name")
    version = (
        hello.get("deviceOSReleaseVersion")
        or software.get("version")
        or software.get("productVersion")
    )
    macs = client.mac_addresses
    tv_mac = next(iter(macs.values()), None)
    if tv_mac and not session.mac:
        session.mac = tv_mac
    session.device = {"model": model, "version": version, "mac": tv_mac or session.mac}


def _app_title(session: Session, app_id: str | None) -> str | None:
    if not app_id:
        return None
    if app_id in session.apps:
        title = session.apps[app_id].get("title")
        if title:
            return str(title)
    if app_id in KNOWN_APPS:
        return KNOWN_APPS[app_id]
    for item in session.inputs:
        if item.get("appId") == app_id and item.get("label"):
            return str(item["label"])
    return app_id


def _status(session: Session) -> dict[str, Any]:
    return {
        "tvId": session.tv_id,
        "host": session.host,
        "mac": session.mac,
        "paired": session.paired,
        "connected": session.connected,
        "pairing": session.pairing,
        "isOn": session.is_on,
        "isScreenOn": session.is_screen_on,
        "currentApp": session.current_app,
        "currentAppName": _app_title(session, session.current_app),
        "volumeLevel": session.volume,
        "muted": session.muted,
        "soundOutput": session.sound_output,
        "inputs": session.inputs,
        "apps": list(session.apps.values())[:80],
        "device": session.device,
        "error": session.error,
    }


async def _make_client(session: Session, client_key: str | None) -> WebOsClient:
    client = WebOsClient(session.host, client_key)
    client.set_volume_step_delay(None)

    async def on_state(state: Any) -> None:
        _apply_state(session, state)

    await client.register_state_update_callback(on_state)
    return client


async def _ensure_client(session: Session) -> None:
    if session.client is not None:
        return
    key = None
    if session.paired:
        try:
            data = json.loads(_key_file(session).read_text(encoding="utf-8"))
            key = data.get("clientKey")
        except (OSError, ValueError):
            key = None
        if not key:
            session.paired = False
            return
    session.client = await _make_client(session, key)


def get_session(tv_id: str, host: str, mac: str | None = None) -> Session:
    if not tv_id or not host:
        raise HTTPException(status_code=400, detail="Не указан идентификатор или адрес ТВ")

    session = sessions.get(tv_id)
    if session is None:
        folder = _session_dir(tv_id)
        folder.mkdir(parents=True, exist_ok=True)
        session = Session(tv_id=tv_id, host=host, folder=folder, mac=mac or None)
        _load_key(session)
        sessions[tv_id] = session
        if session.paired:
            logger.info("Загружена сохранённая пара для LG TV %s (%s)", tv_id, host)
        return session

    if mac:
        session.mac = mac
    if session.host != host:
        logger.info("LG TV %s сменил адрес: %s -> %s", tv_id, session.host, host)
        old_client = session.client
        for task in (session.pair_task, session.connect_task):
            if task is not None and not task.done():
                task.cancel()
        session.pair_task = None
        session.connect_task = None
        session.client = None
        session.connected = False
        session.pairing = False
        session.error = None
        session.host = host
        if old_client is not None:
            asyncio.ensure_future(_safe_disconnect(old_client))
        if session.paired:
            asyncio.ensure_future(_ensure_client(session))
    return session


async def _safe_disconnect(client: WebOsClient) -> None:
    with suppress(Exception):
        await client.disconnect()


async def _cancel_tasks(session: Session, *, disconnect: bool) -> None:
    tasks = [t for t in (session.pair_task, session.connect_task) if t is not None and not t.done()]
    for task in tasks:
        task.cancel()
    if tasks:
        await asyncio.gather(*tasks, return_exceptions=True)
    session.pair_task = None
    session.connect_task = None
    client = session.client
    session.client = None
    if disconnect and client is not None:
        with suppress(Exception):
            await client.disconnect()


def _schedule_connect(session: Session) -> None:
    if not session.paired or session.pairing or session.connected:
        return
    if session.client is None:
        return
    if session.connect_task is not None and not session.connect_task.done():
        return
    if time.monotonic() - session.last_connect_attempt < RECONNECT_DELAY_SECONDS:
        return
    session.connect_task = asyncio.create_task(_run_connect(session))


async def _run_connect(session: Session) -> None:
    session.last_connect_attempt = time.monotonic()
    client = session.client
    if client is None:
        return
    try:
        ok = await client.connect()
    except WebOsTvPairError:
        session.paired = False
        session.connected = False
        session.error = "ТВ отклонил сохранённый ключ сопряжения — нужно сопрячь заново"
        _remove_key(session)
        logger.warning("LG TV %s отклонил сохранённый ключ", session.tv_id)
        return
    except WebOsTvConnectionError:
        session.connected = False
        return
    except asyncio.CancelledError:
        raise
    except Exception as exc:  # noqa: BLE001
        session.connected = False
        logger.debug("LG TV %s: ошибка подключения: %s", session.tv_id, exc)
        return

    if ok and client.is_connected():
        session.connected = True
        session.error = None
        _apply_state(session, client.tv_state)
        logger.info("Подключено к LG TV %s (%s)", session.tv_id, session.host)


async def _run_pair(session: Session) -> None:
    client = session.client
    if client is None:
        session.pairing = False
        return
    try:
        ok = await client.connect()
    except asyncio.CancelledError:
        raise
    except WebOsTvPairError:
        session.pairing = False
        session.paired = False
        session.connected = False
        session.error = "Сопряжение отклонено на ТВ или время ожидания истекло. Нажмите «Сопрячь с LG» ещё раз."
        logger.info("LG TV %s: сопряжение отклонено или истекло", session.tv_id)
        with suppress(Exception):
            await client.disconnect()
        return
    except WebOsTvConnectionError:
        session.pairing = False
        session.paired = False
        session.connected = False
        session.error = (
            "Не удалось подключиться к ТВ (порты webOS 3000/3001). "
            "Убедитесь, что телевизор включён и в той же сети."
        )
        logger.info("LG TV %s недоступен для сопряжения", session.tv_id)
        with suppress(Exception):
            await client.disconnect()
        return
    except Exception as exc:  # noqa: BLE001
        session.pairing = False
        session.paired = False
        session.connected = False
        session.error = f"Не удалось начать сопряжение: {exc}"
        logger.exception("LG TV %s: ошибка сопряжения", session.tv_id)
        with suppress(Exception):
            await client.disconnect()
        return

    if ok and client.client_key:
        session.pairing = False
        session.paired = True
        session.connected = client.is_connected()
        session.error = None
        session.last_connect_attempt = time.monotonic()
        _save_key(session)
        _apply_state(session, client.tv_state)
        logger.info("LG TV %s успешно сопряжён", session.tv_id)
    else:
        session.pairing = False
        session.paired = False
        session.connected = False
        session.error = "Сопряжение не завершено"
        with suppress(Exception):
            await client.disconnect()


async def _ensure_connected(session: Session, timeout: float = 8.0) -> bool:
    client = session.client
    if client is not None and client.is_connected():
        session.connected = True
        return True
    if not session.paired or client is None or session.pairing:
        return False
    task = session.connect_task
    if task is None or task.done():
        session.last_connect_attempt = time.monotonic()
        task = asyncio.create_task(_run_connect(session))
        session.connect_task = task
    try:
        await asyncio.wait_for(asyncio.shield(task), timeout=timeout)
    except asyncio.TimeoutError:
        return False
    except Exception:  # noqa: BLE001
        return False
    return session.connected and client.is_connected()


async def _wake(session: Session) -> None:
    macs = [session.mac] if session.mac else None
    client = session.client
    if client is None:
        client = WebOsClient(session.host)
    try:
        await client.turn_on(mac_addresses=macs)
    except WebOsTvWakeError as exc:
        message = str(exc)
        if "No MAC address known" in message:
            raise HTTPException(
                status_code=409,
                detail="Не известен MAC-адрес ТВ для включения через Wake-on-LAN",
            ) from exc
        raise HTTPException(status_code=502, detail=f"Не удалось отправить Wake-on-LAN: {message}") from exc
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=f"Некорректный MAC-адрес: {exc}") from exc
    session.is_on = True
    session.is_screen_on = True
    logger.info("LG TV %s: отправлен Wake-on-LAN", session.tv_id)


class PairStartRequest(BaseModel):
    tvId: str
    host: str
    mac: str | None = None


class CommandRequest(BaseModel):
    tvId: str
    host: str
    mac: str | None = None
    action: str
    key: str | None = None
    target: str | None = None
    level: int | None = None
    muted: bool | None = None


class UnpairRequest(BaseModel):
    tvId: str
    host: str = ""
    mac: str | None = None


@asynccontextmanager
async def lifespan(_: FastAPI):
    try:
        yield
    finally:
        for session in list(sessions.values()):
            await _cancel_tasks(session, disconnect=True)


app = FastAPI(title="HomeHub LG webOS", version="0.1.0", lifespan=lifespan)


@app.exception_handler(HTTPException)
async def http_exception_handler(_: Request, exc: HTTPException) -> JSONResponse:
    return JSONResponse(status_code=exc.status_code, content={"error": exc.detail})


@app.exception_handler(RequestValidationError)
async def validation_exception_handler(_: Request, exc: RequestValidationError) -> JSONResponse:
    logger.warning("Ошибка валидации запроса: %s", exc)
    return JSONResponse(status_code=400, content={"error": "Некорректный запрос"})


@app.get("/health")
async def health() -> dict[str, str]:
    return {"status": "ok", "service": "webostv"}


@app.get("/status")
async def status(
    tv_id: str = Query(alias="tvId"),
    host: str = Query(...),
    mac: str | None = Query(None),
) -> dict[str, Any]:
    session = get_session(tv_id.strip(), host.strip(), mac)
    await _ensure_client(session)
    client = session.client
    if client is not None and client.is_connected():
        session.connected = True
        _apply_state(session, client.tv_state)
    else:
        session.connected = False
        if session.paired and not session.pairing:
            _schedule_connect(session)
    return _status(session)


@app.post("/pair/start")
async def pair_start(req: PairStartRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip(), req.mac)
    async with session.lock:
        await _cancel_tasks(session, disconnect=True)
        session.paired = False
        session.pairing = True
        session.connected = False
        session.is_on = None
        session.is_screen_on = None
        session.current_app = None
        session.volume = None
        session.muted = None
        session.error = None
        _remove_key(session)
        session.client = await _make_client(session, None)
        session.pair_task = asyncio.create_task(_run_pair(session))
        logger.info("Начато сопряжение с LG TV %s (%s)", session.tv_id, session.host)
    return _status(session)


@app.post("/command")
async def command(req: CommandRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip(), req.mac)
    await _ensure_client(session)
    if session.pairing:
        raise HTTPException(status_code=409, detail="Идёт сопряжение. Подтвердите запрос на экране телевизора.")
    if not session.paired:
        raise HTTPException(status_code=409, detail="ТВ не сопряжён. Сначала выполните сопряжение.")

    action = req.action.strip()
    lowered = action.lower()

    # Включение по Wake-on-LAN работает и без активного соединения.
    if lowered in {"power", "poweron", "wake", "turnon"}:
        client = session.client
        if lowered == "power" and client is not None and client.is_connected() and client.tv_state.is_on:
            try:
                await client.power_off()
            except Exception as exc:  # noqa: BLE001
                raise HTTPException(status_code=502, detail=f"Не удалось выключить ТВ: {exc}") from exc
            session.is_on = False
            session.is_screen_on = False
            session.current_app = None
            return {"ok": True, "tvId": session.tv_id}
        await _wake(session)
        return {"ok": True, "tvId": session.tv_id}

    if not await _ensure_connected(session) or session.client is None:
        raise HTTPException(status_code=409, detail="Нет связи с ТВ. Проверьте, что телевизор включён и в той же сети.")

    client = session.client
    try:
        if lowered == "poweroff":
            await client.power_off()
            session.is_on = False
            session.is_screen_on = False
            session.current_app = None
        elif lowered == "screenoff":
            await client.set_screen_state(False)
            session.is_screen_on = False
        elif lowered == "screenon":
            await client.set_screen_state(True)
            session.is_screen_on = True
        elif lowered == "button":
            name = (req.key or "").strip().upper()
            if not name:
                raise HTTPException(status_code=400, detail="Не указана кнопка")
            if name not in ALLOWED_BUTTONS:
                raise HTTPException(status_code=400, detail=f"Неизвестная кнопка: {name}")
            await client.button(name)
        elif lowered == "volumeup":
            await client.volume_up()
        elif lowered == "volumedown":
            await client.volume_down()
        elif lowered == "setvolume":
            if req.level is None or not 0 <= req.level <= 100:
                raise HTTPException(status_code=400, detail="Громкость должна быть от 0 до 100")
            await client.set_volume(req.level)
            session.volume = req.level
        elif lowered == "mute":
            target = req.muted if req.muted is not None else not bool(client.tv_state.muted or session.muted)
            await client.set_mute(target)
            session.muted = target
        elif lowered == "launch":
            target = (req.target or "").strip()
            if not target:
                raise HTTPException(status_code=400, detail="Не указано приложение")
            await client.launch_app(target)
        elif lowered == "input":
            target = (req.target or "").strip()
            if not target:
                raise HTTPException(status_code=400, detail="Не указан вход")
            if target.startswith("com.") or target.startswith("."):
                await client.launch_app(target)
            else:
                await client.set_input(target)
        elif lowered == "channelup":
            await client.channel_up()
        elif lowered == "channeldown":
            await client.channel_down()
        elif lowered == "play":
            await client.play()
        elif lowered == "pause":
            await client.pause()
        elif lowered == "stop":
            await client.stop()
        elif lowered == "rewind":
            await client.rewind()
        elif lowered == "fastforward":
            await client.fast_forward()
        else:
            raise HTTPException(status_code=400, detail=f"Неизвестное действие: {req.action}")
    except HTTPException:
        raise
    except WebOsTvCommandError as exc:
        if not client.is_connected():
            session.connected = False
            raise HTTPException(status_code=409, detail="Соединение с ТВ потеряно, попробуйте ещё раз") from exc
        logger.info("LG TV %s: ошибка команды %s: %s", session.tv_id, action, exc)
        raise HTTPException(status_code=502, detail=f"Не удалось выполнить команду: {exc}") from exc
    except Exception as exc:  # noqa: BLE001
        logger.exception("LG TV %s: ошибка команды %s", session.tv_id, action)
        raise HTTPException(status_code=502, detail=f"Не удалось выполнить команду: {exc}") from exc

    if client.is_connected():
        _apply_state(session, client.tv_state)
    return {"ok": True, "tvId": session.tv_id}


@app.post("/unpair")
async def unpair(req: UnpairRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip() or "0.0.0.0", req.mac)
    async with session.lock:
        await _cancel_tasks(session, disconnect=True)
        session.paired = False
        session.pairing = False
        session.connected = False
        session.is_on = None
        session.is_screen_on = None
        session.current_app = None
        session.volume = None
        session.muted = None
        session.sound_output = None
        session.apps = {}
        session.inputs = []
        session.device = None
        session.error = None
        session.last_connect_attempt = 0.0
        _remove_key(session)
        logger.info("Сопряжение с LG TV %s сброшено", session.tv_id)
    return _status(session)
