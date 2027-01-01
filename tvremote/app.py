"""HomeHub TV Remote — внутренний сервис Android TV Remote v2.

Обёртка над библиотекой androidtvremote2 (протокол Google TV / Android TV Remote v2):
сопряжение по 6-символьному hex-коду с ТВ и отправка команд (d-pad, громкость, приложения).
Сервис не публикуется наружу: хаб обращается к нему по внутренней сети Docker.
"""

from __future__ import annotations

import asyncio
import hashlib
import json
import logging
import os
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from fastapi import FastAPI, HTTPException, Query, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import BaseModel

from androidtvremote2 import (
    AndroidTVRemote,
    CannotConnect,
    ConnectionClosed,
    InvalidAuth,
)

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s [tvremote] %(message)s")
logger = logging.getLogger("tvremote")

DATA_DIR = Path(os.environ.get("TVREMOTE_DATA_DIR", "/data"))
DATA_DIR.mkdir(parents=True, exist_ok=True)

app = FastAPI(title="HomeHub TV Remote", version="0.1.0")


@app.exception_handler(HTTPException)
async def http_exception_handler(_: Request, exc: HTTPException) -> JSONResponse:
    return JSONResponse(status_code=exc.status_code, content={"error": exc.detail})


@app.exception_handler(RequestValidationError)
async def validation_exception_handler(_: Request, exc: RequestValidationError) -> JSONResponse:
    logger.warning("Ошибка валидации запроса: %s", exc)
    return JSONResponse(status_code=400, content={"error": "Некорректный запрос"})


@dataclass
class Session:
    tv_id: str
    host: str
    client_name: str
    certfile: str
    keyfile: str
    marker: str
    remote: AndroidTVRemote | None = None
    paired: bool = False
    pairing: bool = False
    connected: bool = False
    is_on: bool | None = None
    current_app: str | None = None
    volume: dict[str, Any] | None = None
    device: dict[str, Any] | None = None
    error: str | None = None
    connect_task: asyncio.Task[None] | None = None
    lock: asyncio.Lock = field(default_factory=asyncio.Lock)
    invalid_auth_callback: Any = None


sessions: dict[str, Session] = {}


def _tv_dir(tv_id: str) -> Path:
    digest = hashlib.sha256(tv_id.encode("utf-8")).hexdigest()[:24]
    return DATA_DIR / digest


def _write_marker(session: Session) -> None:
    try:
        Path(session.marker).write_text(
            json.dumps({"tvId": session.tv_id}, ensure_ascii=False), encoding="utf-8"
        )
    except OSError as exc:
        logger.warning("Не удалось сохранить отметку сопряжения: %s", exc)


def _remove_marker(session: Session) -> None:
    try:
        Path(session.marker).unlink(missing_ok=True)
    except OSError:
        pass


def _build_remote(session: Session) -> AndroidTVRemote:
    remote = AndroidTVRemote(
        session.client_name,
        session.certfile,
        session.keyfile,
        session.host,
        enable_ime=True,
        enable_voice=False,
    )

    def on_is_on(value: bool) -> None:
        session.is_on = bool(value)

    def on_current_app(value: str) -> None:
        session.current_app = value or None

    def on_volume(value: Any) -> None:
        session.volume = dict(value) if value else None

    def on_available(value: bool) -> None:
        session.connected = bool(value)
        if value:
            session.error = None
            logger.info("TV %s снова в сети", session.tv_id)
        else:
            session.error = "Соединение с ТВ потеряно"
            logger.info("TV %s отключился", session.tv_id)

    def on_invalid_auth() -> None:
        session.paired = False
        session.connected = False
        session.error = "ТВ больше не принимает сертификат — нужно сопряжение заново"
        _remove_marker(session)
        logger.warning("TV %s требует повторного сопряжения", session.tv_id)

    remote.add_is_on_updated_callback(on_is_on)
    remote.add_current_app_updated_callback(on_current_app)
    remote.add_volume_info_updated_callback(on_volume)
    remote.add_is_available_updated_callback(on_available)
    session.invalid_auth_callback = on_invalid_auth
    return remote


def _sync_fields(session: Session) -> None:
    remote = session.remote
    if remote is None:
        return
    info = remote.device_info
    if info:
        session.device = {
            "manufacturer": info.get("manufacturer"),
            "model": info.get("model"),
            "swVersion": info.get("sw_version"),
        }
    volume = remote.volume_info
    if volume is not None:
        session.volume = dict(volume)
    app = remote.current_app
    if app:
        session.current_app = app
    if remote.is_on is not None:
        session.is_on = bool(remote.is_on)


def _status(session: Session) -> dict[str, Any]:
    return {
        "tvId": session.tv_id,
        "host": session.host,
        "paired": session.paired,
        "connected": session.connected,
        "pairing": session.pairing,
        "isOn": session.is_on,
        "currentApp": session.current_app,
        "volume": session.volume,
        "device": session.device,
        "error": session.error,
    }


def get_session(tv_id: str, host: str, client_name: str = "HomeHub") -> Session:
    if not tv_id or not host:
        raise HTTPException(status_code=400, detail="Не указан идентификатор или адрес ТВ")

    session = sessions.get(tv_id)
    if session is None:
        folder = _tv_dir(tv_id)
        folder.mkdir(parents=True, exist_ok=True)
        certfile = folder / "cert.pem"
        keyfile = folder / "key.pem"
        marker = folder / "paired.json"
        session = Session(
            tv_id=tv_id,
            host=host,
            client_name=client_name or "HomeHub",
            certfile=str(certfile),
            keyfile=str(keyfile),
            marker=str(marker),
            paired=marker.exists() and certfile.exists() and keyfile.exists(),
        )
        sessions[tv_id] = session
        if session.paired:
            session.remote = _build_remote(session)
            logger.info("Загружена сохранённая пара для TV %s (%s)", tv_id, host)
        return session

    if session.host != host:
        logger.info("TV %s сменил адрес: %s -> %s", tv_id, session.host, host)
        if session.connect_task and not session.connect_task.done():
            session.connect_task.cancel()
        session.connect_task = None
        if session.remote is not None:
            try:
                session.remote.disconnect()
            except Exception:
                pass
        session.remote = None
        session.host = host
        session.connected = False
        session.pairing = False
        session.error = None
        if session.paired:
            session.remote = _build_remote(session)
    return session


async def _connect(session: Session) -> None:
    async with session.lock:
        if session.connected:
            return
        if not session.paired:
            return
        if session.remote is None:
            session.remote = _build_remote(session)
        remote = session.remote
        session.error = None
        try:
            await remote.async_connect()
        except InvalidAuth:
            session.paired = False
            session.connected = False
            session.error = "ТВ больше не принимает сертификат — нужно сопряжение заново"
            _remove_marker(session)
            logger.warning("TV %s отклонил сохранённый сертификат", session.tv_id)
            return
        except (CannotConnect, ConnectionClosed) as exc:
            session.connected = False
            session.error = "Не удалось подключиться к ТВ"
            logger.info("Не удалось подключиться к TV %s (%s): %s", session.tv_id, session.host, exc)
            return
        except Exception as exc:  # noqa: BLE001
            session.connected = False
            session.error = f"Ошибка подключения к ТВ: {exc}"
            logger.exception("Ошибка подключения к TV %s", session.tv_id)
            return

        session.connected = True
        session.error = None
        _sync_fields(session)
        remote.keep_reconnecting(invalid_auth_callback=session.invalid_auth_callback)
        logger.info("Подключено к TV %s (%s)", session.tv_id, session.host)


def _schedule_connect(session: Session) -> None:
    if (
        session.paired
        and not session.connected
        and not session.pairing
        and (session.connect_task is None or session.connect_task.done())
    ):
        session.connect_task = asyncio.create_task(_connect(session))


async def _ensure_connected(session: Session, timeout: float = 6.0) -> bool:
    if session.connected and session.remote is not None:
        return True
    if not session.paired:
        return False

    task = session.connect_task
    if task is None or task.done():
        task = asyncio.create_task(_connect(session))
        session.connect_task = task
    try:
        await asyncio.wait_for(asyncio.shield(task), timeout=timeout)
    except asyncio.TimeoutError:
        session.error = "ТВ не ответил вовремя"
        return False
    except Exception as exc:  # noqa: BLE001
        logger.exception("Ошибка задачи подключения к TV %s", session.tv_id)
        session.error = f"Ошибка подключения к ТВ: {exc}"
        return False
    return session.connected


class PairStartRequest(BaseModel):
    tvId: str
    host: str
    clientName: str = "HomeHub"


class PairFinishRequest(BaseModel):
    tvId: str
    host: str
    code: str


class CommandRequest(BaseModel):
    tvId: str
    host: str
    action: str
    key: str | None = None
    direction: str | None = None
    target: str | None = None
    text: str | None = None


class UnpairRequest(BaseModel):
    tvId: str
    host: str = ""


@app.get("/health")
async def health() -> dict[str, str]:
    return {"status": "ok", "service": "tvremote"}


@app.get("/status")
async def status(
    tv_id: str = Query(alias="tvId"),
    host: str = Query(...),
    client_name: str = Query("HomeHub", alias="clientName"),
) -> dict[str, Any]:
    session = get_session(tv_id.strip(), host.strip(), client_name)
    if session.connected and session.remote is not None:
        _sync_fields(session)
    elif session.paired and not session.pairing:
        _schedule_connect(session)
    return _status(session)


@app.post("/pair/start")
async def pair_start(req: PairStartRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip(), req.clientName or "HomeHub")

    async with session.lock:
        if session.connected:
            return _status(session)

        if session.connect_task and not session.connect_task.done():
            session.connect_task.cancel()
        session.connect_task = None

        if session.remote is not None:
            try:
                session.remote.disconnect()
            except Exception:
                pass
            session.remote = None

        folder = Path(session.certfile).parent
        folder.mkdir(parents=True, exist_ok=True)
        remote = AndroidTVRemote(
            session.client_name,
            session.certfile,
            session.keyfile,
            session.host,
            enable_ime=True,
            enable_voice=False,
        )
        try:
            await remote.async_generate_cert_if_missing()
            await remote.async_start_pairing()
        except CannotConnect as exc:
            logger.info("TV %s недоступен для сопряжения: %s", session.tv_id, exc)
            raise HTTPException(
                status_code=502,
                detail="Не удалось подключиться к ТВ (порт 6467). Убедитесь, что ТВ включён и находится в той же сети.",
            ) from exc
        except Exception as exc:  # noqa: BLE001
            logger.exception("Не удалось начать сопряжение с TV %s", session.tv_id)
            raise HTTPException(status_code=502, detail=f"Не удалось начать сопряжение: {exc}") from exc

        session.remote = remote
        session.pairing = True
        session.paired = False
        session.connected = False
        session.error = None
        _remove_marker(session)
        logger.info("Начато сопряжение с TV %s (%s)", session.tv_id, session.host)
        return _status(session)


@app.post("/pair/finish")
async def pair_finish(req: PairFinishRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip(), "HomeHub")
    code = req.code.strip().upper()
    if len(code) != 6 or any(ch not in "0123456789ABCDEF" for ch in code):
        raise HTTPException(status_code=400, detail="Код должен состоять из 6 символов 0–9 и A–F")

    async with session.lock:
        if not session.pairing or session.remote is None:
            raise HTTPException(
                status_code=409,
                detail="Сопряжение не начато. Нажмите «Сопрячь с ТВ» и введите код с экрана телевизора.",
            )
        try:
            await session.remote.async_finish_pairing(code)
        except InvalidAuth as exc:
            logger.info("Неверный код сопряжения для TV %s", session.tv_id)
            raise HTTPException(
                status_code=400, detail="Неверный код. Проверьте код на экране ТВ и попробуйте снова."
            ) from exc
        except ConnectionClosed as exc:
            session.pairing = False
            logger.info("Сопряжение с TV %s отменено или истекло", session.tv_id)
            raise HTTPException(
                status_code=400,
                detail="Сопряжение отменено на ТВ или время истекло. Нажмите «Сопрячь с ТВ» заново.",
            ) from exc
        except Exception as exc:  # noqa: BLE001
            session.pairing = False
            logger.exception("Ошибка завершения сопряжения с TV %s", session.tv_id)
            raise HTTPException(status_code=502, detail=f"Не удалось завершить сопряжение: {exc}") from exc

        session.pairing = False
        session.paired = True
        session.connected = False
        session.error = None
        session.remote = _build_remote(session)
        _write_marker(session)
        logger.info("TV %s успешно сопряжён", session.tv_id)

    await _ensure_connected(session, timeout=6.0)
    if session.connected:
        _sync_fields(session)
    return _status(session)


@app.post("/command")
async def command(req: CommandRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip(), "HomeHub")
    if session.pairing:
        raise HTTPException(status_code=409, detail="Идёт сопряжение. Введите код с экрана ТВ.")
    if not session.paired:
        raise HTTPException(status_code=409, detail="ТВ не сопряжён. Сначала выполните сопряжение.")
    if not await _ensure_connected(session, timeout=6.0) or session.remote is None:
        raise HTTPException(status_code=409, detail=session.error or "Нет связи с ТВ")

    remote = session.remote
    action = req.action.strip().lower()
    try:
        if action == "key":
            if not req.key or not req.key.strip():
                raise HTTPException(status_code=400, detail="Не указана кнопка")
            remote.send_key_command(
                req.key.strip(), (req.direction or "SHORT").strip().upper()
            )
        elif action == "launch":
            if not req.target or not req.target.strip():
                raise HTTPException(status_code=400, detail="Не указана ссылка или приложение")
            remote.send_launch_app_command(req.target.strip())
        elif action == "text":
            if not req.text:
                raise HTTPException(status_code=400, detail="Не указан текст")
            remote.send_text(req.text)
        else:
            raise HTTPException(status_code=400, detail=f"Неизвестное действие: {req.action}")
    except HTTPException:
        raise
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=f"Неизвестная команда: {exc}") from exc
    except ConnectionClosed as exc:
        session.connected = False
        session.error = "Соединение с ТВ потеряно"
        raise HTTPException(status_code=409, detail="Соединение с ТВ потеряно, попробуйте ещё раз") from exc
    except Exception as exc:  # noqa: BLE001
        logger.exception("Ошибка отправки команды %s на TV %s", action, session.tv_id)
        raise HTTPException(status_code=502, detail=f"Не удалось отправить команду: {exc}") from exc

    return {"ok": True, "tvId": session.tv_id}


@app.post("/unpair")
async def unpair(req: UnpairRequest) -> dict[str, Any]:
    session = get_session(req.tvId.strip(), req.host.strip() or "0.0.0.0", "HomeHub")
    async with session.lock:
        if session.connect_task and not session.connect_task.done():
            session.connect_task.cancel()
        session.connect_task = None
        if session.remote is not None:
            try:
                session.remote.disconnect()
            except Exception:
                pass
        session.remote = None
        session.paired = False
        session.pairing = False
        session.connected = False
        session.is_on = None
        session.current_app = None
        session.volume = None
        session.device = None
        session.error = None
        _remove_marker(session)
        for path in (session.certfile, session.keyfile):
            try:
                Path(path).unlink(missing_ok=True)
            except OSError:
                pass
        logger.info("Сопряжение с TV %s сброшено", session.tv_id)
    return _status(session)


@app.on_event("shutdown")
async def shutdown() -> None:
    for session in sessions.values():
        if session.connect_task and not session.connect_task.done():
            session.connect_task.cancel()
        if session.remote is not None:
            try:
                session.remote.disconnect()
            except Exception:
                pass
