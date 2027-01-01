"""HomeHub Beltelecom — опрос TS-4224 (веб-интерфейс Realtek/Boa).

Сервис раз в N секунд входит в веб-интерфейс роутера TS-4224 (192.168.1.200 →
192.168.1.1) по логину/паролю из переменных окружения, забирает список клиентов
со страницы «Проводные/Беспроводные клиенты» (wired-clients.asp / wlan-clients.asp),
сразу выходит из веб-интерфейса (чтобы не занимать единственную сессию
администратора) и отдаёт список хабу по HTTP.

Пароль читается только из BELTELECOM_PASSWORD и не логируется. Наружу сервис
не публикуется.
"""

from __future__ import annotations

import asyncio
import copy
import hashlib
import json
import logging
import os
import re
import socket
import time
import urllib.parse
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from typing import Any

from fastapi import FastAPI

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s [beltelecom] %(message)s")
logger = logging.getLogger("beltelecom")

RAW_HOST = os.environ.get("BELTELECOM_HOST", "http://192.168.1.1").strip().rstrip("/")
HOST_URL = RAW_HOST if RAW_HOST.startswith(("http://", "https://")) else f"http://{RAW_HOST}"
USERNAME = os.environ.get("BELTELECOM_USERNAME", "admin").strip() or "admin"
PASSWORD = os.environ.get("BELTELECOM_PASSWORD", "")
ROUTER_NAME = os.environ.get("BELTELECOM_NAME", "Beltelecom TS-4224").strip() or "Beltelecom TS-4224"
try:
    POLL_SECONDS = max(30, int(os.environ.get("BELTELECOM_POLL_SECONDS", "60")))
except ValueError:
    POLL_SECONDS = 60

HOST = urllib.parse.urlsplit(HOST_URL)
HTTP_HOST = HOST.hostname or "192.168.1.1"
HTTP_PORT = HOST.port or (443 if HOST.scheme == "https" else 80)
HTTP_HOST_HEADER = f"{HTTP_HOST}:{HTTP_PORT}" if HTTP_PORT not in (80, 443) else HTTP_HOST

LOGIN_PAGE = "/admin/login.asp"
LOGIN_PATH = "/boaform/admin/formLogin"
LOGOUT_PATH = "/boaform/admin/formLogout"
CLIENTS_PATH = "/wired-clients.asp"

ITO64 = "./0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"


def _to64(value: int, count: int) -> str:
    out = []
    for _ in range(count):
        out.append(ITO64[value & 0x3F])
        value >>= 6
    return "".join(out)


def php_crypt_md5(password: str, salt: str = "$1$") -> str:
    """Аналог PHP crypt($password, '$1$') (MD5-crypt с пустой солью), как в php-crypt-md5.js."""
    pw = password.encode("utf-8")
    magic = b"$1$"
    real_salt = b""
    if salt.startswith("$1$"):
        rest = salt[3:]
        end = rest.find("$")
        real_salt = (rest[:end] if end >= 0 else rest[:8]).encode("utf-8")
    else:
        real_salt = salt[:8].encode("utf-8")

    h = hashlib.md5(pw + real_salt + pw).digest()
    ctx = bytearray(pw + magic + real_salt)
    pl = len(pw)
    for i in range(0, pl, 16):
        ctx += h[: min(16, pl - i)]
    i = pl
    while i:
        if i & 1:
            ctx += b"\x00"
        else:
            ctx += pw[:1]
        i >>= 1
    h = hashlib.md5(bytes(ctx)).digest()

    for i in range(1000):
        part = bytearray()
        if i & 1:
            part += pw
        else:
            part += h
        if i % 3:
            part += real_salt
        if i % 7:
            part += pw
        if i & 1:
            part += h
        else:
            part += pw
        h = hashlib.md5(bytes(part)).digest()

    result = "$1$" + real_salt.decode("utf-8") + "$"
    result += _to64((h[0] << 16) | (h[6] << 8) | h[12], 4)
    result += _to64((h[1] << 16) | (h[7] << 8) | h[13], 4)
    result += _to64((h[2] << 16) | (h[8] << 8) | h[14], 4)
    result += _to64((h[3] << 16) | (h[9] << 8) | h[15], 4)
    result += _to64((h[4] << 16) | (h[10] << 8) | h[5], 4)
    result += _to64(h[11], 2)
    return result


def _js_encode(value: str) -> str:
    """encodeURIComponent + замены из postTableEncrypt (common.js)."""
    enc = urllib.parse.quote(value, safe="-_.!~*'()")
    return (
        enc.replace("!", "%21")
        .replace("'", "%27")
        .replace("(", "%28")
        .replace(")", "%29")
        .replace("~", "%7E")
        .replace("%20", "+")
    )


def _post_table_csum(input_val: str) -> int:
    """Контрольная сумма postTableEncrypt из common.js (postSecurityFlag)."""
    csum = 0
    n = len(input_val)
    i = 0
    while i < n:
        if i + 4 > n:
            if i < n:
                csum += ord(input_val[i]) << 24
            if i + 1 < n:
                csum += ord(input_val[i + 1]) << 16
            if i + 2 < n:
                csum += ord(input_val[i + 2]) << 8
            break
        csum += (
            (ord(input_val[i]) << 24)
            + (ord(input_val[i + 1]) << 16)
            + (ord(input_val[i + 2]) << 8)
            + ord(input_val[i + 3])
        )
        i += 4

    def to_int32(value: int) -> int:
        value &= 0xFFFFFFFF
        return value - 0x100000000 if value >= 0x80000000 else value

    low = csum & 0xFFFF
    high = to_int32(csum) >> 16
    csum = (low + high) & 0xFFFF
    return (~csum) & 0xFFFF


def build_login_body(username: str, password: str) -> str:
    password_hash = php_crypt_md5(password, "$1$")
    fields = [
        ("challenge", ""),
        ("username", username),
        ("password", password_hash),
        ("save", "Авторизоваться"),
        ("submit-url", LOGIN_PAGE),
    ]
    input_val = ""
    for name, value in fields:
        input_val += _js_encode(name) + "=" + _js_encode(value) + "&"
    csum = _post_table_csum(input_val)
    return input_val + "postSecurityFlag=" + str(csum)


LOGOUT_BODY = _js_encode("save") + "=" + _js_encode("Выйти") + "&" + _js_encode("submit-url") + "=" + _js_encode(LOGIN_PAGE)


class BoaBusyError(Exception):
    """В веб-интерфейсе TS-4224 уже активна сессия администратора."""


class BoaAuthError(Exception):
    """Неверный логин или пароль веб-интерфейса TS-4224."""


class BoaClientError(Exception):
    """Ошибка связи/ответа веб-интерфейса TS-4224."""


def _http_request(
    method: str,
    path: str,
    body: str | None = None,
    cookie: str | None = None,
    referer: str | None = None,
    timeout: float = 20.0,
) -> tuple[int, str, str, str | None]:
    """Сырой HTTP/1.0-запрос к Boa: сервер отдаёт нестандартные заголовки, поэтому без http.client."""
    if HOST_URL.startswith("https://"):
        raise BoaClientError("TS-4224 поддерживает только HTTP")
    try:
        sock = socket.create_connection((HTTP_HOST, HTTP_PORT), timeout=timeout)
    except OSError as exc:
        raise BoaClientError(f"TS-4224 недоступен ({HTTP_HOST}:{HTTP_PORT}): {exc}") from exc
    sock.settimeout(timeout)
    try:
        lines = [
            f"{method} {path} HTTP/1.0",
            f"Host: {HTTP_HOST_HEADER}",
            "User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) HomeHub",
            "Accept: */*",
            "Connection: close",
        ]
        if cookie:
            lines.append(f"Cookie: sessionid={cookie}")
        if referer:
            lines.append(f"Referer: {referer}")
        payload = b""
        if body is not None:
            payload = body.encode("utf-8")
            lines.append("Content-Type: application/x-www-form-urlencoded")
            lines.append(f"Content-Length: {len(payload)}")
        raw = ("\r\n".join(lines) + "\r\n\r\n").encode("utf-8") + payload
        try:
            sock.sendall(raw)
            chunks: list[bytes] = []
            while True:
                chunk = sock.recv(65536)
                if not chunk:
                    break
                chunks.append(chunk)
        except socket.timeout as exc:
            raise BoaClientError("TS-4224 не ответил вовремя") from exc
        except OSError as exc:
            raise BoaClientError(f"Ошибка соединения с TS-4224: {exc}") from exc
    finally:
        try:
            sock.close()
        except OSError:
            pass

    data = b"".join(chunks)
    if b"\r\n\r\n" not in data:
        raise BoaClientError("TS-4224 вернул некорректный ответ")
    head, _, body_bytes = data.partition(b"\r\n\r\n")
    head_text = head.decode("latin-1", "replace")
    first_line = head_text.split("\r\n", 1)[0]
    match = re.match(r"HTTP/\d(?:\.\d)?\s+(\d+)", first_line)
    status = int(match.group(1)) if match else 0
    cookie_match = re.search(r"Set-Cookie:\s*sessionid=([0-9a-fA-F]+)", head_text)
    session_cookie = cookie_match.group(1) if cookie_match else None
    return status, head_text, body_bytes.decode("utf-8", "replace"), session_cookie


def _normalize_mac(value: str) -> str:
    hex_only = "".join(ch for ch in value if ch.isalnum()).upper()
    if len(hex_only) == 12:
        return ":".join(hex_only[i : i + 2] for i in range(0, 12, 2))
    return value.strip().upper().replace("-", ":")


def _parse_clients_page(html: str) -> tuple[list[dict[str, Any]], int | None]:
    match = re.search(r"let\s+clients\s*=\s*(\[.*?\])\s*;", html, re.S)
    if not match:
        raise BoaClientError("В ответе TS-4224 не найден список клиентов")
    try:
        raw = json.loads(match.group(1))
    except ValueError as exc:
        raise BoaClientError("Не удалось разобрать список клиентов TS-4224") from exc
    if not isinstance(raw, list):
        raise BoaClientError("Неожиданный формат списка клиентов TS-4224")

    clients: dict[str, dict[str, Any]] = {}
    uplink_port: int | None = None
    for item in raw:
        if not isinstance(item, dict):
            continue
        mac_raw = str(item.get("mac") or "").strip()
        if not mac_raw:
            continue
        mac = _normalize_mac(mac_raw)
        try:
            port = int(item.get("numport") or 0)
        except (TypeError, ValueError):
            port = 0
        if 1 <= port <= 4:
            connection, label = "wired", "Проводное"
        elif port == 5:
            connection, label = "wifi_2g", "Wi-Fi 2.4 ГГц"
        elif port == 6:
            connection, label = "wifi_5g", "Wi-Fi 5 ГГц"
        else:
            connection, label = "unknown", "Неизвестное подключение"

        hostname = str(item.get("name") or "").strip() or None
        if connection == "wired" and hostname and "archer" in hostname.lower():
            uplink_port = port

        signal = item.get("signal_strength")
        try:
            signal_value = int(signal) if signal is not None and str(signal).strip() != "" else None
        except (TypeError, ValueError):
            signal_value = None
        try:
            work_time = int(item.get("work_time")) if item.get("work_time") is not None else None
        except (TypeError, ValueError):
            work_time = None

        clients[mac] = {
            "mac": mac,
            "ip": str(item.get("ip") or "").strip() or None,
            "hostname": hostname,
            "connection": connection,
            "connectionLabel": label,
            "port": port,
            "online": True,
            "signal": signal_value,
            "txRate": str(item.get("txrate") or "").strip() or None,
            "workTime": work_time,
        }

    ordered = sorted(clients.values(), key=lambda c: (c["port"], c["hostname"] or c["ip"] or c["mac"]))
    return ordered, uplink_port


def _poll_once() -> tuple[list[dict[str, Any]], int | None]:
    """Вход, чтение списка клиентов, выход. Выполняется в отдельном потоке."""
    login_body = build_login_body(USERNAME, PASSWORD)
    referer_login = f"{HOST_URL}{LOGIN_PAGE}"
    session_cookie: str | None = None
    try:
        status, _head, body, cookie = _http_request(
            "POST", LOGIN_PATH, login_body, referer=referer_login, timeout=15.0
        )
        if "другой пользователь" in body:
            raise BoaBusyError()
        if "ОШИБКА" in body or "неверный пароль" in body.lower():
            raise BoaAuthError()
        if status not in (301, 302, 303) or not cookie:
            raise BoaClientError(f"Вход в TS-4224 не удался (HTTP {status})")
        session_cookie = cookie

        status, _head, html, _cookie = _http_request(
            "GET",
            CLIENTS_PATH,
            cookie=session_cookie,
            referer=f"{HOST_URL}/index_user.asp",
            timeout=25.0,
        )
        if status != 200:
            raise BoaClientError(f"TS-4224 вернул HTTP {status} на список клиентов")
        if 'window.open("/admin/login.asp"' in html:
            raise BoaClientError("Сессия TS-4224 истекла до получения списка клиентов")
        return _parse_clients_page(html)
    except (BoaBusyError, BoaAuthError, BoaClientError):
        raise
    except Exception as exc:  # noqa: BLE001
        raise BoaClientError(f"{exc.__class__.__name__}: {exc}") from exc
    finally:
        if session_cookie:
            try:
                _http_request(
                    "POST",
                    LOGOUT_PATH,
                    LOGOUT_BODY,
                    cookie=session_cookie,
                    referer=f"{HOST_URL}/index_user.asp",
                    timeout=5.0,
                )
            except Exception:  # noqa: BLE001
                pass


state: dict[str, Any] = {
    "ok": False,
    "configured": bool(PASSWORD),
    "busy": False,
    "name": ROUTER_NAME,
    "host": HOST_URL,
    "model": None,
    "firmware": None,
    "uplinkPort": None,
    "error": None if PASSWORD else "Пароль TS-4224 не задан (BELTELECOM_PASSWORD)",
    "lastPollUtc": None,
    "lastSuccessUtc": None,
    "clients": [],
}

_lock = asyncio.Lock()
_stop = asyncio.Event()
_last_busy_logged = False


def _iso(ts: float | None) -> str | None:
    if ts is None:
        return None
    return datetime.fromtimestamp(ts, tz=timezone.utc).isoformat(timespec="seconds").replace("+00:00", "Z")


async def refresh_state() -> str:
    """Один цикл опроса. Возвращает 'ok', 'busy' или 'error'."""
    global _last_busy_logged
    async with _lock:
        now = time.time()
        if not PASSWORD:
            state.update(ok=False, busy=False, error="Пароль TS-4224 не задан (BELTELECOM_PASSWORD)", lastPollUtc=_iso(now))
            return "error"
        try:
            clients, uplink_port = await asyncio.to_thread(_poll_once)
        except BoaBusyError:
            if not _last_busy_logged:
                logger.info("TS-4224: веб-интерфейс занят другим администратором — опрос пропущен")
                _last_busy_logged = True
            state.update(ok=False, busy=True, error=None, lastPollUtc=_iso(now))
            return "busy"
        except BoaAuthError:
            logger.warning("TS-4224: неверный логин или пароль веб-интерфейса")
            state.update(ok=False, busy=False, error="Неверный логин или пароль TS-4224", lastPollUtc=_iso(now))
            return "error"
        except BoaClientError as exc:
            message = str(exc).strip() or "Ошибка связи с TS-4224"
            if _last_busy_logged:
                logger.info("TS-4224: опрос возобновлён")
                _last_busy_logged = False
            logger.warning("TS-4224: ошибка опроса: %s", message)
            state.update(ok=False, busy=False, error=message, lastPollUtc=_iso(now))
            return "error"
        except Exception as exc:  # noqa: BLE001
            logger.exception("TS-4224: неожиданная ошибка опроса")
            state.update(ok=False, busy=False, error=f"{exc.__class__.__name__}: {exc}", lastPollUtc=_iso(now))
            return "error"

        if _last_busy_logged:
            logger.info("TS-4224: веб-интерфейс освободился, опрос возобновлён")
            _last_busy_logged = False
        success_at = _iso(time.time())
        if uplink_port is None:
            uplink_port = state.get("uplinkPort")
        state.update(
            ok=True,
            busy=False,
            error=None,
            uplinkPort=uplink_port,
            clients=clients,
            lastPollUtc=success_at,
            lastSuccessUtc=success_at,
        )
        logger.info(
            "TS-4224: получено клиентов %d (Wi-Fi 2.4G: %d, Wi-Fi 5G: %d, проводных: %d), порт C80: %s",
            len(clients),
            sum(1 for c in clients if c["connection"] == "wifi_2g"),
            sum(1 for c in clients if c["connection"] == "wifi_5g"),
            sum(1 for c in clients if c["connection"] == "wired"),
            uplink_port if uplink_port is not None else "?",
        )
        return "ok"


async def _poll_loop() -> None:
    failures = 0
    if not PASSWORD:
        logger.warning("TS-4224: BELTELECOM_PASSWORD не задан — опрос отключён")
    while not _stop.is_set():
        if PASSWORD:
            result = await refresh_state()
            if result == "ok":
                failures = 0
                delay = POLL_SECONDS
            elif result == "busy":
                failures = 0
                # Веб-интерфейс занят пользователем — не долбим вход слишком часто.
                delay = max(POLL_SECONDS, 60)
            else:
                failures += 1
                delay = min(300, max(30, POLL_SECONDS) * (2 ** min(failures - 1, 2)))
        else:
            await refresh_state()
            delay = 60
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


app = FastAPI(title="HomeHub Beltelecom", version="0.1.0", lifespan=lifespan)


@app.get("/health")
async def health() -> dict[str, Any]:
    return {"status": "ok", "service": "beltelecom", "configured": bool(PASSWORD)}


@app.get("/clients")
async def clients() -> dict[str, Any]:
    async with _lock:
        return copy.deepcopy(state)


@app.post("/refresh")
async def refresh() -> dict[str, Any]:
    await refresh_state()
    async with _lock:
        return copy.deepcopy(state)
