"""HomeHub Router — опрос TP-Link Archer C80 (локальный API TPOS).

Сервис раз в N секунд логинится в веб-API роутера через tplinkrouterc6u,
забирает список клиентов (MAC, IP, имя, тип подключения, онлайн) и отдаёт
его хабу по HTTP. Пароль роутера передаётся только через переменные окружения
и не логируется. Сервис не публикуется наружу.
"""

from __future__ import annotations

import asyncio
import copy
import logging
import os
import time
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from typing import Any

from fastapi import FastAPI
from tplinkrouterc6u import TplinkC80Router
from tplinkrouterc6u.common.exception import AuthorizeError, ClientException

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s [router] %(message)s")
logger = logging.getLogger("router")

RAW_HOST = os.environ.get("TPLINK_HOST", "http://192.168.1.19").strip().rstrip("/")
HOST = RAW_HOST if RAW_HOST.startswith(("http://", "https://")) else f"http://{RAW_HOST}"
USERNAME = os.environ.get("TPLINK_USERNAME", "admin").strip() or "admin"
PASSWORD = os.environ.get("TPLINK_PASSWORD", "")
ROUTER_NAME = (os.environ.get("ROUTER_NAME", "TP-Link Archer C80").strip() or "TP-Link Archer C80")
try:
    POLL_SECONDS = max(15, int(os.environ.get("TPLINK_POLL_SECONDS", "45")))
except ValueError:
    POLL_SECONDS = 45

CONNECTION_LABELS = {
    "wired": "Проводное",
    "host_2g": "Wi-Fi 2.4 ГГц",
    "host_5g": "Wi-Fi 5 ГГц",
    "host_5g_2": "Wi-Fi 5 ГГц",
    "host_6g": "Wi-Fi 6 ГГц",
    "host_mlo": "Wi-Fi MLO",
    "guest_2g": "Гостевая Wi-Fi 2.4 ГГц",
    "guest_5g": "Гостевая Wi-Fi 5 ГГц",
    "guest_5g_2": "Гостевая Wi-Fi 5 ГГц",
    "guest_6g": "Гостевая Wi-Fi 6 ГГц",
    "iot_2g": "IoT Wi-Fi 2.4 ГГц",
    "iot_5g": "IoT Wi-Fi 5 ГГц",
    "iot_6g": "IoT Wi-Fi 6 ГГц",
    "unknown": "Неизвестное подключение",
}

state: dict[str, Any] = {
    "ok": False,
    "configured": bool(PASSWORD),
    "name": ROUTER_NAME,
    "host": HOST,
    "model": None,
    "firmware": None,
    "error": None if PASSWORD else "Пароль C80 не задан (TPLINK_PASSWORD)",
    "lastPollUtc": None,
    "lastSuccessUtc": None,
    "clients": [],
}

_lock = asyncio.Lock()
_stop = asyncio.Event()
_cached_firmware: str | None = None


def _iso(ts: float | None) -> str | None:
    if ts is None:
        return None
    return datetime.fromtimestamp(ts, tz=timezone.utc).isoformat(timespec="seconds").replace("+00:00", "Z")


def _normalize_mac(value: str) -> str:
    hex_only = "".join(ch for ch in value if ch.isalnum()).upper()
    if len(hex_only) == 12:
        return ":".join(hex_only[i:i + 2] for i in range(0, 12, 2))
    return value.strip().upper().replace("-", ":")


def _poll_once() -> tuple[list[dict[str, Any]], str | None]:
    """Синхронный опрос роутера (выполняется в отдельном потоке)."""
    router = TplinkC80Router(HOST, PASSWORD, username=USERNAME, verify_ssl=False, timeout=20)
    try:
        router.authorize()
        status = router.get_status()

        firmware_text = None
        try:
            fw = router.get_firmware()
            model = (fw.model or "").strip()
            fw_version = (fw.firmware_version or "").strip()
            firmware_text = " ".join(p for p in (model, fw_version) if p) or None
        except Exception as exc:  # noqa: BLE001
            logger.debug("C80: не удалось получить версию прошивки: %s", exc)

        clients_by_mac: dict[str, dict[str, Any]] = {}
        for device in status.devices or []:
            connection = device.type.value if hasattr(device.type, "value") else str(device.type)
            mac = _normalize_mac(str(device.macaddr)) if device.macaddr else None
            if not mac:
                continue
            client = {
                "mac": mac,
                "ip": str(device.ipaddr) if device.ipaddr else None,
                "hostname": (device.hostname or "").strip() or None,
                "connection": connection,
                "connectionLabel": CONNECTION_LABELS.get(connection, connection),
                "online": bool(device.active),
                "signal": getattr(device, "signal", None),
                "upSpeed": getattr(device, "up_speed", None),
                "downSpeed": getattr(device, "down_speed", None),
                "txRate": getattr(device, "tx_rate", None),
                "rxRate": getattr(device, "rx_rate", None),
                "ssid": getattr(device, "ssid", None),
            }
            previous = clients_by_mac.get(mac)
            if previous is None or (client["online"] and not previous["online"]):
                clients_by_mac[mac] = client

        clients = sorted(
            clients_by_mac.values(),
            key=lambda c: (not c["online"], c["hostname"] or c["ip"] or c["mac"]),
        )
        return clients, firmware_text
    finally:
        try:
            router.logout()
        except Exception:  # noqa: BLE001
            pass


async def refresh_state() -> bool:
    global _cached_firmware
    async with _lock:
        now = time.time()
        if not PASSWORD:
            state.update(ok=False, error="Пароль C80 не задан (TPLINK_PASSWORD)", lastPollUtc=_iso(now))
            return False
        try:
            clients, firmware_text = await asyncio.to_thread(_poll_once)
        except AuthorizeError as exc:
            message = str(exc).strip() or "Неверный локальный пароль C80"
            logger.warning("C80: ошибка авторизации: %s", message)
            state.update(ok=False, error=f"Авторизация C80: {message}", lastPollUtc=_iso(now))
            return False
        except ClientException as exc:
            message = str(exc).strip() or "Ошибка клиента C80"
            logger.warning("C80: ошибка опроса: %s", message)
            state.update(ok=False, error=message, lastPollUtc=_iso(now))
            return False
        except Exception as exc:  # noqa: BLE001
            logger.exception("C80: неожиданная ошибка опроса")
            state.update(ok=False, error=f"{exc.__class__.__name__}: {exc}", lastPollUtc=_iso(now))
            return False

        if firmware_text:
            _cached_firmware = firmware_text
        success_at = _iso(time.time())
        state.update(
            ok=True,
            error=None,
            firmware=_cached_firmware,
            clients=clients,
            lastPollUtc=success_at,
            lastSuccessUtc=success_at,
        )
        logger.info("C80: получено клиентов %d (онлайн %d)", len(clients), sum(1 for c in clients if c["online"]))
        return True


async def _poll_loop() -> None:
    failures = 0
    if not PASSWORD:
        logger.warning("C80: TPLINK_PASSWORD не задан — опрос отключён")
    while not _stop.is_set():
        ok = await refresh_state() if PASSWORD else False
        if ok:
            failures = 0
            delay = POLL_SECONDS
        else:
            failures += 1
            # При ошибках (особенно при неверном пароле) не долбим роутер часто.
            delay = min(300, POLL_SECONDS * (2 ** min(failures - 1, 3)))
        try:
            await asyncio.wait_for(_stop.wait(), timeout=delay)
        except asyncio.TimeoutError:
            pass


@asynccontextmanager
async def lifespan(_: FastAPI):
    task = asyncio.create_task(_poll_loop())
    try:
        yield
    finally:
        _stop.set()
        task.cancel()
        try:
            await task
        except (asyncio.CancelledError, Exception):  # noqa: BLE001
            pass


app = FastAPI(title="HomeHub Router", version="0.1.0", lifespan=lifespan)


@app.get("/health")
async def health() -> dict[str, Any]:
    return {"status": "ok", "service": "router", "configured": bool(PASSWORD)}


@app.get("/clients")
async def clients() -> dict[str, Any]:
    async with _lock:
        return copy.deepcopy(state)


@app.post("/refresh")
async def refresh() -> dict[str, Any]:
    await refresh_state()
    async with _lock:
        return copy.deepcopy(state)
