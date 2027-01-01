# Протокол HomeHub (v0.7)

Хаб — HTTP/WebSocket-сервер ASP.NET Core 8. В контейнере слушает `http://0.0.0.0:8080`, на хосте опубликован как `http://<IP-ПК>:8787`. Все JSON-поля — `camelCase`, кодировка UTF-8.

## Роли

- **Android-приложение** — авторизуется токеном, опрашивает `/api/devices`, сохраняет метаданные устройств, отправляет команды ПК, запрашивает кадры экрана и управляет ТВ.
- **Windows-агенты** — каждый ПК сам открывает исходящее WebSocket-соединение к хабу, присылает состояние ПК (включая мониторы), результаты сканирования сети и снимки экрана. Агентов может быть несколько.
- **Хаб** — хранит сопряжённых клиентов, метаданные устройств и сканы по каждому агенту, объединяет данные (включая клиентов роутеров), принимает команды от телефона, проксирует их нужному агенту и во внутренние сервисы `tvremote`/`router`/`webostv`/`beltelecom`.
- **tvremote** (`homehub-tvremote`, Python + androidtvremote2) — держит TLS-соединения Android TV Remote v2 (порты ТВ 6466/6467), хранит сертификаты в томе `tvremote-data`, выполняет сопряжение и отправляет команды. Наружу не публикуется.
- **router** (`homehub-router`, Python + tplinkrouterc6u) — раз в 45 с логинится в локальный веб-API TP-Link Archer C80 (`TPLINK_HOST`, логин/пароль из env) и отдаёт хабу список клиентов. Наружу не публикуется.
- **webostv** (`homehub-webostv`, Python + aiowebostv) — подключается к локальному webOS API LG Smart TV (порты ТВ 3000/3001), хранит ключ сопряжения в томе `webostv-data`, сопрягается подтверждением на экране ТВ и отправляет команды. Наружу не публикуется.
- **beltelecom** (`homehub-beltelecom`, Python + FastAPI) — раз в `BELTELECOM_POLL_SECONDS` входит в веб-интерфейс TS-4224 Белтелеком (`192.168.1.1`), забирает список клиентов (`wired-clients.asp`) и сразу выходит. Пароль передаётся только через env и не логируется. Наружу не публикуется.

## Порты

| Порт | Протокол | Где слушает | Назначение |
|---|---|---|---|
| 8787 (хост) → 8080 (контейнер) | TCP HTTP/WS | хаб (Docker) | REST API, WebSocket агентов |
| 47820 | UDP | Windows-агент на основном ПК | поиск хаба из Android-приложения |
| 8000 | TCP HTTP | `tvremote`, `router`, `webostv`, `beltelecom` внутри Docker-сети (не публикуются) | внутренние API ТВ-пультов и роутеров |
| 6466, 6467 | TCP TLS | ТВ (ZALA/Android TV) | Android TV Remote v2: команды и сопряжение |
| 3000, 3001 | TCP WS/WSS | LG Smart TV (webOS, `192.168.1.28`) | локальный webOS API: сопряжение и команды (исходящие запросы из `webostv`) |
| 80 | TCP HTTP | TP-Link Archer C80 (`192.168.1.19`), TS-4224 Белтелеком (`192.168.1.1`) | локальный веб-API C80 (из `router`) и веб-интерфейс TS-4224 (из `beltelecom`) |

## Аутентификация

- **Телефон**: `POST /api/pair` с кодом сопряжения → случайный 64-символьный hex-токен. Токен передаётся в заголовке `Authorization: Bearer <token>` (или `X-Api-Token`). На хабе хранится только SHA-256 токена.
- **Агент**: ключ `HUB_AGENT_KEY` в query-параметрах WebSocket: `/ws/agent?key=<agentKey>&pcId=<pcId>`. Должен совпадать с `agentKey` в `agent.json`.
- Соединения не шифруются (HTTP/WS) и рассчитаны только на доверенную домашнюю сеть. Не публикуйте порт в интернет.

## REST API

### `GET /api/health`

Без авторизации. `{"status":"ok","service":"homehub","name":"Дом","version":"0.7.0","timeUtc":"..."}`

### `POST /api/pair`

```json
{ "code": "123456", "phoneName": "Pixel 6" }
```

Ответ `200`:

```json
{ "token": "<hex>", "clientId": "dc34c930b78a", "hubName": "Дом", "hubId": "<hex>" }
```

Ошибки: `401 {"error":"Неверный код сопряжения"}` (с задержкой 350 мс), `400`.

### `POST /api/client/presence`

`Authorization: Bearer`. Обновляет присутствие телефона и его точку доступа.

```json
{ "localIp": "192.168.1.20", "ssid": "OverSpeed_5G", "bssid": "40:AE:30:38:7B:70", "name": "Pixel 6" }
```

Телефон считается онлайн, если присылал presence не позже 45 секунд назад. IP из presence используется, чтобы объединить телефон с записью из сканирования сети (по IP).

### `GET /api/devices`

Возвращает массив `DeviceDto`:

```json
{
  "id": "pc:6d9422deafa94d5faac029c4fec4f18c",
  "name": "Main PC",
  "type": "computer",
  "online": true,
  "ip": "192.168.1.18",
  "mac": "9C:6B:00:58:88:E0",
  "vendor": null,
  "hostname": "OVERCOMP",
  "accessPoint": { "name": "TP-Link Archer C80", "ssid": null, "bssid": null },
  "connection": "wired",
  "connectionLabel": "Проводное",
  "tvProtocol": null,
  "parentKey": null,
  "childKey": null,
  "source": "agent",
  "pcId": "6d9422deafa94d5faac029c4fec4f18c",
  "known": true,
  "metaKey": "mac:9C:6B:00:58:88:E0",
  "autoName": "OVERCOMP",
  "autoType": "computer",
  "customName": "Main PC",
  "pc": {
    "id": "...",
    "name": "OVERCOMP",
    "ip": "...",
    "mac": "...",
    "ssid": null,
    "bssid": null,
    "os": "Microsoft Windows ...",
    "volume": 18,
    "muted": false,
    "apps": [ { "id": "notepad", "name": "Блокнот", "process": "notepad", "running": false } ],
    "capabilities": ["shutdown", "restart", "sleep", "lock", "displayOff", "displayOn", "volume", "mute", "toggleMute", "launch", "close", "wake", "screenshot"],
    "monitors": [
      { "index": 0, "name": "\\\\.\\DISPLAY1", "x": 0, "y": 0, "width": 2560, "height": 1440, "primary": true },
      { "index": 1, "name": "\\\\.\\DISPLAY2", "x": 2560, "y": 132, "width": 1920, "height": 1080, "primary": false }
    ]
  }
}
```

Поля:

- `type` — эффективная категория (`computer`, `phone`, `tv`, `router`, `console`, `iot`, `other`, `unknown`). Для известного устройства берётся пользовательская категория, иначе автоопределение.
- `name` — эффективное имя (пользовательское или автоимя).
- `autoName`, `autoType` — автоопределение до применения метаданных.
- `customName` — пользовательское имя или отсутствует.
- `known` — устройство отмечено пользователем как известное.
- `metaKey` — ключ для редактирования метаданных (`PUT /api/devices/metadata`).
- `accessPoint` — `{ name?, ssid?, bssid? }`. `name` — имя точки доступа из интеграции с роутером (например, `TP-Link Archer C80`); `ssid`/`bssid` — из телефона, ПК (WlanAPI) или роутера.
- `connection`, `connectionLabel` — тип подключения клиента по данным C80 (`wired`, `host_2g`, `host_5g`, `guest_*`, `iot_*`) и его русская подпись («Проводное», «Wi-Fi 5 ГГц» и т.п.); присутствуют только для онлайн-клиентов C80.
- `tvProtocol` — протокол управления телевизором: `webos` (LG Smart TV) или `androidtv` (Android TV/Chromecast, в том числе приставки с ID `cast:...`); отсутствует у не-ТВ. У известного офлайн-ТВ сохраняется последнее значение.
- `parentKey` — ключ телевизора, к которому привязана эта приставка (связка «один телевизор»); если задан, приложение скрывает приставку из общего списка и открывает её пульт через переключатель на экране телевизора.
- `childKey` — ключ привязанной к этому телевизору приставки (одна приставка ↔ один телевизор). Связка хранится в `state.json` (`tvLinks`: `childKey → parentKey`) и не зависит от метаданных «известное/неизвестное».
- `pc` — присутствует только у компьютеров с агентом; `pc.monitors` — список мониторов для превью.
- `ip`, `mac`, `vendor`, `accessPoint`, `connection`, `connectionLabel` могут отсутствовать.
- `source` — `agent`, `scan`, `client`, `client+scan`, `router` (онлайн-клиент C80, не найденный сканом), `beltelecom` (клиент TS-4224, не найденный сканом), `metadata` (известное офлайн-устройство).
- `parentKey` / `childKey` — связка «телевизор + приставка = один ТВ» (см. `/api/devices/link`); могут отсутствовать.

Правила объединения:

1. Сканы всех агентов объединяются. Ключ устройства из скана: `stableId` (например, `cast:<UDN>`), иначе `mac:<MAC>`, иначе `ip:<IP>`. Онлайн — устройство живо в скане, а скан свежий (≤ 120 с); сканы хранятся отдельно по каждому агенту.
2. ПК с агентом: `id = "pc:<pcId>"`; подменяет запись скана с тем же MAC/IP. Онлайн = WebSocket агента активен. Даже отключённый агент остаётся в списке офлайн с последними данными.
3. Телефоны: если IP из presence совпадает с записью скана (не компьютер и не Cast-ТВ), запись получает тип `phone`, имя и точку доступа; иначе создаётся `"phone:<clientId>"`.
4. Клиенты C80 (только `online: true`): устройство ищется по MAC/IP; для найденного заполняются `connection`, `connectionLabel`, `accessPoint.name = router.name` (SSID/BSSID из прежних данных сохраняются). Если у найденного устройства не было MAC, он берётся из C80; запись с ключом `ip:<IP>` переводится на стабильный `id = "mac:<MAC>"` (остальные ключи `pc:`, `cast:`, `phone:` не меняются). Если у клиента C80 есть `hostname`, он дополняет `hostname`/имя устройства (IP-имя заменяется). Если имя хоста похоже на LG webOS (`LGwebOSTV`, `*webos*`) и тип ещё `unknown`, ставится `type = tv`; новому онлайн-клиенту без записи в скане даётся `type = tv` для LG и `unknown` иначе. Если онлайн-клиента C80 нет в списке, создаётся устройство `id = "mac:<MAC>"`, `source = "router"`, `online = true`, `accessPoint.name = router.name`, `connection*` из данных роутера. Офлайн-записи C80 игнорируются.
5. Метаданные (`DeviceMetadata`) ищутся по любому из ключей устройства: `id`, `mac:<MAC>`, `pc:<pcId>`, `ip:<IP>` и алиасам записи. Для известного устройства применяются `customName` и `category`, а новые ключи (например, MAC) добавляются в алиасы. В снимке метаданных сохраняется последний `tvProtocol`.
6. Клиенты TS-4224 Белтелеком (только если `beltelecom.ok = true`): для беспроводных клиентов (`connection = wifi_2g` / `wifi_5g`) и для проводных на прямых портах (не на `uplinkPort`, к которому подключён C80) устройство ищется по MAC/IP. Если у устройства уже есть `accessPoint.name` от другого роутера (например, `TP-Link Archer C80`), оно не перезаписывается. Иначе заполняются `connection`, `connectionLabel`, `accessPoint.name = beltelecom.name` (SSID/BSSID из прежних данных сохраняются), а при отсутствии — создаётся устройство `id = "mac:<MAC>"`, `source = "beltelecom"`, `online = true`, `accessPoint.name = beltelecom.name`. Проводные клиенты на `uplinkPort` игнорируются (за этим портом видны и клиенты C80); при `uplinkPort = null` проводные клиенты TS-4224 не используются. Если `beltelecom.ok = false` (например, `busy = true` — веб-интерфейс занят администратором), данные TS-4224 не применяются.
7. Известные устройства, которых сейчас нет в сети, добавляются офлайн с `id = "known:<metaKey>"` по последнему сохранённому снимку (имя, IP, MAC, `tvProtocol`).
8. Связки ТВ и приставок (`tvLinks` из `state.json`): для каждого `childKey → parentKey`, если оба устройства есть в списке, у приставки выставляется `parentKey`, а у телевизора — `childKey` (одна приставка на телевизор; если у телевизора уже есть привязка, следующие игнорируются). Связь не меняет `type`/`name` и работает для известных и неизвестных устройств.
9. После объединения и применения метаданных: устройству с именем хоста/именем, содержащим `webos` (или `LGwebOSTV`), либо категории `tv` с вендором LG ставится `tvProtocol = "webos"`; остальным устройствам с `type = tv` — `tvProtocol = "androidtv"` (если он ещё не задан).

### `PUT /api/devices/metadata`

`Authorization: Bearer`. Помечает устройство известным и сохраняет имя/категорию либо возвращает в неизвестные.

```json
{ "key": "mac:9C:6B:00:58:88:E0", "name": "Main PC", "category": "computer", "known": true }
```

- `key` — `metaKey` устройства из `/api/devices`.
- `name` — до 64 символов; пустая строка/`null` → используется автоимя.
- `category` — одно из `computer`, `phone`, `tv`, `router`, `console`, `iot`, `other` (обязательно при `known: true`).
- `known: false` — удаляет запись метаданных (устройство снова в «Неизвестных»).

Ответ `200`: `{"ok":true,"known":true,"metaKey":"mac:...","name":"Main PC","category":"computer"}` или `{"ok":true,"known":false,"removed":true}`. Ошибки: `400`.

### `POST /api/devices/link`

`Authorization: Bearer`. Привязывает приставку к телевизору («один телевизор»):

```json
{ "parentKey": "mac:C4:36:6C:D3:3D:1A", "childKey": "cast:5027e389-6807-0884-56a6-f19d574c67cc" }
```

- `parentKey` — ключ телевизора (`metaKey` или `id` из `/api/devices`), не компьютер;
- `childKey` — ключ приставки/ТВ (`tvProtocol = androidtv/webos` или категория `tv`/`console`), не компьютер;
- одна приставка ↔ один телевизор: прежние связи этой приставки или этого телевизора заменяются; связи хранятся в `state.json` (`tvLinks`).
- Ответ `200`: `{"ok":true,"parentKey":"...","childKey":"..."}`. Ошибки: `400` (неверные/недопустимые ключи, попытка связать с самим собой или компьютер), `404` (устройство не найдено в текущем списке).

### `POST /api/devices/unlink`

`Authorization: Bearer`. Снимает привязку приставки:

```json
{ "childKey": "cast:5027e389-6807-0884-56a6-f19d574c67cc" }
```

Ответ `200`: `{"ok":true,"removed":true|false}`. Ошибки: `400`.

### `POST /api/scan`

`Authorization: Bearer`, тело `{}`. Просит всех подключённых агентов запустить сканирование. `200 {"ok":true,"requested":1}` или `409` если агент не подключён.

### `POST /api/pcs/{pcId}/command`

`Authorization: Bearer`. Тело — объект с полем `action` и параметрами:

| Действие | Параметры | Результат |
|---|---|---|
| `shutdown` | — | `{ "scheduled": true, "delaySeconds": 2 }` |
| `restart` | — | `{ "scheduled": true, "delaySeconds": 2 }` |
| `sleep` | — | `{ "scheduled": true }` |
| `lock` | — | `{ "locked": true }` |
| `displayOff` | — | `{ "monitors": N, "ddcOk": M }` |
| `displayOn` | — | `{ "monitors": N, "ddcOk": M }`; ошибка, если DDC/CI не поддержан |
| `volume` | `level`: 0–100 | `{ "volume": 50 }` |
| `mute` | `muted`: bool | `{ "muted": true }` |
| `toggleMute` | — | `{ "muted": false }` |
| `launch` | `appId` | `{ "appId": "...", "pid": 123 }` |
| `close` | `appId` | `{ "appId": "...", "closed": 1, "killed": 0 }` |
| `wake` | `mac`, `ip?` | `{ "sent": 3, "targets": [...] }` |
| `scan` | — | `{ "started": true }` |
| `screenshot` | `monitor?`, `width?`, `quality?` | кадр JPEG в base64 (см. `/screen`) |

Успех: `200 {"ok":true,"data":{...}}`. Ошибка агента: `502 {"error":"текст"}`. Агент не в сети: `409`. Таймаут 15 с: `504`. Неизвестное действие: `400`.

### `GET /api/pcs/{pcId}/screen`

`Authorization: Bearer`. Снимок экрана ПК по требованию. Query-параметры:

- `monitor` — `-1` (все мониторы, виртуальный рабочий стол) или индекс монитора из `pc.monitors`; по умолчанию `-1`;
- `width` — целеная ширина JPEG, 320–1600, по умолчанию `1280`; высота подбирается по пропорциям;
- `quality` — качество JPEG, 30–80, по умолчанию `65`.

Ответ `200`:

```json
{
  "mimeType": "image/jpeg",
  "imageBase64": "/9j/4AAQ...",
  "monitor": -1,
  "width": 1280,
  "height": 411,
  "sourceWidth": 4480,
  "sourceHeight": 1440,
  "capturedAtUtc": "2027-01-01T16:20:00Z"
}
```

Ошибки: `409` (агент не в сети), `502` (ошибка захвата), `504` (таймаут). Агент делает снимок через GDI (`CopyFromScreen`) в Bitmap 24bpp, масштабирует и кодирует в JPEG; экран блокировки/UAC могут быть чёрными.

## Интеграция с TP-Link Archer C80 (router)

`GET /api/router/status` (`Authorization: Bearer`) возвращает последний снимок, который хаб получил от сервиса `router` (обновляется каждые 10 с; сам `router` опрашивает C80 раз в `TPLINK_POLL_SECONDS`, по умолчанию 45 с):

```json
{
  "ok": true,
  "configured": true,
  "name": "TP-Link Archer C80",
  "host": "http://192.168.1.19",
  "model": null,
  "firmware": "Archer C80 1.14.30 Build 250729 Rel.74228n(5255)",
  "error": null,
  "lastPollUtc": "2027-01-01T17:40:15Z",
  "lastSuccessUtc": "2027-01-01T17:40:15Z",
  "clients": [
    {
      "mac": "9C:6B:00:58:88:E0",
      "ip": "192.168.1.18",
      "hostname": "overwidee",
      "connection": "wired",
      "connectionLabel": "Проводное",
      "online": true,
      "signal": null,
      "upSpeed": 0,
      "downSpeed": 0,
      "txRate": null,
      "rxRate": null,
      "ssid": null
    }
  ]
}
```

- `clients` содержит все записи C80 (включая исторические офлайн); хаб использует только `online: true`.
- При ошибке `ok=false`, `error` содержит текст ошибки, `clients` сохраняет последний успешный список; при неверном пароле сервис делает паузы до 5 минут.
- Внутренний API `router` (порт 8000, только Docker-сеть): `GET /health`, `GET /clients`, `POST /refresh`. Конфигурация через env: `TPLINK_HOST`, `TPLINK_USERNAME` (по умолчанию `admin`), `TPLINK_PASSWORD` (локальный пароль C80, не TP-Link ID; не логируется), `TPLINK_POLL_SECONDS`, `ROUTER_NAME`.
- Сервис использует `TplinkC80Router` из `tplinkrouterc6u`: авторизация по локальному паролю, `get_status()` (MAC, IP, имя, тип подключения, онлайн), `get_firmware()`, `logout()`.

## Интеграция с Beltelecom TS-4224 (beltelecom)

`GET /api/beltelecom/status` (`Authorization: Bearer`) возвращает последний снимок, который хаб получил от сервиса `beltelecom` (обновляется каждые 10 с; сам сервис опрашивает TS-4224 раз в `BELTELECOM_POLL_SECONDS`, по умолчанию 60 с):

```json
{
  "ok": true,
  "configured": true,
  "busy": false,
  "name": "Beltelecom TS-4224",
  "host": "http://192.168.1.1",
  "model": null,
  "firmware": null,
  "uplinkPort": 1,
  "error": null,
  "lastPollUtc": "2027-01-01T18:34:18Z",
  "lastSuccessUtc": "2027-01-01T18:34:18Z",
  "clients": [
    {
      "mac": "A4:05:FD:33:8A:B3",
      "ip": "192.168.1.10",
      "hostname": "Bouffalolab_BL602-338ab3",
      "connection": "wifi_2g",
      "connectionLabel": "Wi-Fi 2.4 ГГц",
      "port": 5,
      "online": true,
      "signal": 29,
      "txRate": "65",
      "workTime": 25510
    }
  ]
}
```

- `connection`: `wifi_2g` (`port = 5`), `wifi_5g` (`port = 6`), `wired` (`port = 1..4`), `unknown`; `port` — номер LAN-порта или 5/6 для Wi-Fi.
- `uplinkPort` — LAN-порт, на котором TS-4224 видит `ArcherC80`; проводные клиенты на этом порту хабом не используются для определения AP (за портом C80 могут быть его клиенты). Если на очередном опросе `ArcherC80` не оказался в списке, сервис сохраняет последний известный `uplinkPort`.
- `ok=false, busy=true, error=null` — веб-интерфейс TS-4224 занят другим администратором (одновременно разрешён только один вход); сервис пропускает цикл, `clients` сохраняет прошлый снимок, хаб временно не применяет данные TS-4224.
- `ok=false, error=...` — ошибка входа/связи; при ошибках пауза увеличивается до 5 минут.
- Внутренний API `beltelecom` (порт 8000, только Docker-сеть): `GET /health`, `GET /clients`, `POST /refresh`. Конфигурация через env: `BELTELECOM_HOST` (по умолчанию `http://192.168.1.1`), `BELTELECOM_USERNAME` (`admin`), `BELTELECOM_PASSWORD` (пароль веб-интерфейса, не логируется), `BELTELECOM_POLL_SECONDS` (60), `BELTELECOM_NAME` (`Beltelecom TS-4224`).
- Сервис работает с веб-интерфейсом Realtek/Boa: `GET /admin/login.asp` → `POST /boaform/admin/formLogin` (пароль в виде PHP MD5-crypt `$1$...`, `postSecurityFlag` — контрольная сумма из `common.js`) → `GET /wired-clients.asp` (JS-массив `let clients = [...]`, общий для страниц беспроводных и проводных клиентов) → `POST /boaform/admin/formLogout`. Сессия администратора (`sessionid`, Max-age 300 с) освобождается сразу после опроса.

## Android TV Remote v2 (прокси хаба)

Хаб сам разрешает `key` в устройство из `/api/devices` (по `metaKey` или `id`), берёт его текущий `ip` и проксирует запрос в `tvremote`. Все endpoint требуют Bearer-токен телефона. `{key}` — URL-encoded `metaKey` (например, `cast%3A5027e389-...`). Тело ответа и HTTP-статус возвращаются от `tvremote` как есть; ошибки — `{"error":"текст"}`.

Объект `TvStatus`:

```json
{
  "tvId": "cast:5027e389-6807-0884-56a6-f19d574c67cc",
  "host": "192.168.1.16",
  "paired": true,
  "connected": true,
  "pairing": false,
  "isOn": true,
  "currentApp": "com.google.android.tvlauncher",
  "volume": { "level": 0, "max": 0, "muted": false },
  "device": { "manufacturer": "HiMedia", "model": "ZALA SmartBox DV9135", "swVersion": "7.1.1035172387" },
  "error": null
}
```

`volume.level/max = 0/0` означает, что приставка не сообщает громкость. `paired` — есть сохранённый сертификат и пара; `connected` — активно соединение с ТВ; `pairing` — идёт ожидание кода с экрана ТВ.

### `GET /api/tvs/{key}/status`

Опрашивается приложением каждые ~1.5 с, пока открыт экран ТВ. Если `paired=true` и связи нет, `tvremote` запускает переподключение в фоне. Ответ — `TvStatus`.

### `POST /api/tvs/{key}/pair/start`

Тело не требуется. `tvremote` подключается к ТВ по порту 6467 и запускает показ 6-символьного hex-кода на экране ТВ. Ответ — `TvStatus` с `pairing=true` (или уже подключённый `TvStatus`, если пара активна). Ошибки: `502` (ТВ недоступен), `409` (у ТВ нет IP).

### `POST /api/tvs/{key}/pair/finish`

```json
{ "code": "A1B2C3" }
```

Код состоит ровно из 6 символов `0–9`, `A–F` (регистр не важен). При успехе `tvremote` сохраняет пару, подключается к порту 6466 и возвращает `TvStatus` с `paired=true`; `connected` может быть `false`, если ТВ не ответил за 6 с (тогда ошибка в `error`, повторные попытки идут при `/status`). Ошибки: `400` (неверный код, отмена/таймаут на ТВ, неверный формат), `409` (сопряжение не начато).

### `POST /api/tvs/{key}/command`

```json
{ "action": "key", "key": "DPAD_UP" }
```
```json
{ "action": "launch", "target": "https://www.youtube.com" }
```
```json
{ "action": "text", "text": "привет" }
```

- `key`: `key` — имя из `RemoteKeyCode` (например, `DPAD_UP`, `DPAD_DOWN`, `DPAD_LEFT`, `DPAD_RIGHT`, `DPAD_CENTER`, `BACK`, `HOME`, `POWER`, `VOLUME_UP`, `VOLUME_DOWN`, `MUTE`, `MEDIA_PLAY_PAUSE`, `MEDIA_NEXT`, `MEDIA_PREVIOUS`, `MENU`, `INFO`, `SETTINGS`); `direction` — `SHORT` (по умолчанию), `START_LONG`, `END_LONG`.
- `launch`: `target` — URL deep-link или ID приложения (библиотека сама добавляет `market://launch?id=` для ID).
- `text`: `text` — строка для ввода.

Успех: `{"ok":true,"tvId":"..."}`. Ошибки: `400` (неизвестное действие/кнопка), `409` (не сопряжён, идёт сопряжение, нет связи), `502`.

### `POST /api/tvs/{key}/unpair`

Сбрасывает пару: удаляет сертификаты и отметку в томе `tvremote-data`, закрывает соединение. Ответ — `TvStatus` с `paired=false`.

### Внутренний API `tvremote` (порт 8000, только Docker-сеть)

`GET /health`; `GET /status?tvId=&host=&clientName=`; `POST /pair/start {tvId,host,clientName}`; `POST /pair/finish {tvId,host,code}`; `POST /command {tvId,host,action,key?,direction?,target?,text?}`; `POST /unpair {tvId,host}`. Данные: `/data/<sha256(tvId)[:24]>/cert.pem`, `key.pem`, `paired.json`.

## LG webOS (прокси хаба)

Хаб разрешает `key` в устройство из `/api/devices` (по `metaKey` или `id`), берёт его текущий `ip` и `mac` и проксирует запрос в `webostv`. Все endpoint требуют Bearer-токен телефона. `{key}` — URL-encoded `metaKey` (например, `mac%3AC4%3A36%3A6C%3AD3%3A3D%3A1A`). Тело ответа и HTTP-статус возвращаются от `webostv` как есть; ошибки — `{"error":"текст"}`.

Объект `LgStatus`:

```json
{
  "tvId": "mac:C4:36:6C:D3:3D:1A",
  "host": "192.168.1.28",
  "mac": "C4:36:6C:D3:3D:1A",
  "paired": true,
  "connected": true,
  "pairing": false,
  "isOn": true,
  "isScreenOn": true,
  "currentApp": "com.webos.app.hdmi1",
  "currentAppName": "Другая приставка",
  "volumeLevel": 13,
  "muted": false,
  "soundOutput": "tv_external_speaker",
  "inputs": [
    { "id": "HDMI_1", "appId": "com.webos.app.hdmi1", "label": "Другая приставка" }
  ],
  "apps": [
    { "id": "youtube.leanback.v4", "title": "YouTube" }
  ],
  "device": { "model": "42LF652V-ZA", "version": "2.2.3", "mac": "C4:36:6C:D3:3D:1A" },
  "error": null
}
```

- `paired` — есть сохранённый ключ клиента (том `webostv-data`); `connected` — активно webOS-соединение; `pairing` — ожидается подтверждение запроса на экране ТВ (до ~130 с).
- `isOn` / `isScreenOn` — питание и состояние экрана из подписки `tvpower`/`tv.power`; `volumeLevel`, `muted` — из подписки `audio`; `currentApp` — ID приложения/входа, `currentAppName` — человекочитаемое имя.
- `inputs` — входы ТВ (`id`, `appId`, `label`), `apps` — до 80 приложений из `launchPoints` (`id`, `title`).
- Если `paired=true` и связи нет, `webostv` пытается переподключиться в фоне (не чаще раза в 8 с) при каждом `/status`.

### `GET /api/lgtv/{key}/status`

Тело не требуется. Ответ — `LgStatus`. Ошибки: `404` (ТВ не найден в `/api/devices`), `409` (у ТВ нет IP), `502`/`504` (сервис недоступен/не ответил).

### `POST /api/lgtv/{key}/pair/start`

Тело не требуется. Сервис подключается к webOS ТВ (порты 3000/3001) и инициирует показ запроса «Разрешить управление?» на экране ТВ. Ответ — `LgStatus` с `pairing=true`. Подтверждение выполняется пультом LG; код не вводится. После подтверждения `webostv` сохраняет ключ и возвращает `paired=true, connected=true`. Ошибки: `404`, `409`, `502`/`504`; при отказе или таймауте в `error` будет текст ошибки.

### `POST /api/lgtv/{key}/command`

```json
{ "action": "button", "key": "UP" }
```
```json
{ "action": "power" }
```
```json
{ "action": "launch", "target": "youtube.leanback.v4" }
```
```json
{ "action": "input", "target": "com.webos.app.hdmi1" }
```

| Действие | Параметры | Результат |
|---|---|---|
| `button` | `key` — имя кнопки webOS: `UP`, `DOWN`, `LEFT`, `RIGHT`, `ENTER`, `BACK`, `HOME`, `MENU`, `INFO`, `EXIT`, `MUTE`, `VOLUMEUP`, `VOLUMEDOWN`, `CHANNELUP`, `CHANNELDOWN`, `PLAY`, `PAUSE`, `STOP`, `REWIND`, `FASTFORWARD`, `0`–`9`, `RED`/`GREEN`/`YELLOW`/`BLUE` и др. | нажатие через input socket |
| `power` | — | если ТВ включён и есть связь — выключение; иначе Wake-on-LAN на MAC ТВ |
| `powerOn` / `wake` / `turnOn` | — | только Wake-on-LAN |
| `powerOff` | — | выключение (нужна связь) |
| `screenOff` / `screenOn` | — | выключить/включить экран ТВ (нужна связь) |
| `volumeUp` / `volumeDown` | — | шаг громкости |
| `setVolume` | `level`: 0–100 | установка громкости |
| `mute` | `muted`?: bool | без параметра — переключить mute |
| `launch` | `target` — ID приложения (например, `netflix`, `youtube.leanback.v4`) | запуск приложения |
| `input` | `target` — `appId` входа (`com.webos.app.hdmi1`) или `id` входа (`HDMI_1`) | переключение входа |
| `channelUp` / `channelDown` | — | канал |
| `play` / `pause` / `stop` / `rewind` / `fastForward` | — | управление медиа |

Успех: `{"ok":true,"tvId":"..."}`. Ошибки: `400` (неизвестное действие/кнопка, громкость вне 0–100), `409` (не сопряжён, идёт сопряжение, нет связи, не известен MAC для WoL), `502` (ошибка команды/сервиса).

### `POST /api/lgtv/{key}/unpair`

Сбрасывает пару: удаляет ключ в томе `webostv-data`, закрывает соединение. Ответ — `LgStatus` с `paired=false`.

### Внутренний API `webostv` (порт 8000, только Docker-сеть)

`GET /health`; `GET /status?tvId=&host=&mac=`; `POST /pair/start {tvId,host,mac?}`; `POST /command {tvId,host,mac?,action,key?,target?,level?,muted?}`; `POST /unpair {tvId,host?,mac?}`. Данные: `/data/<sha256(tvId)[:24]>/key.json` (`clientKey`, `mac`). Конфигурация через env: `WEBOSTV_DATA_DIR`, `WEBOSTV_HOST` (необязательный адрес по умолчанию). Сервис использует `WebOsClient` из `aiowebostv`: подключение wss/ws к портам 3001/3000, подписки на состояние, `button`/`move`/`click` через input socket, `launch_app`, `set_input`, `set_volume`, `set_mute`, `set_screen_state`, `power_off`, `turn_on` (Wake-on-LAN).

## WebSocket агента

`GET /ws/agent?key=<agentKey>&pcId=<pcId>` (WebSocket, текст JSON).

Сообщения **агент → хаб**:

```json
{ "type": "state", "pc": { /* PcState, включая monitors и capabilities */ } }
```

```json
{ "type": "scan", "scannedAt": "2027-01-01T16:20:00Z", "devices": [
  { "ip": "192.168.1.16", "mac": "2C:C6:82:C8:33:E0", "hostname": "ZALA_SmartBox_DV9135",
    "vendor": "Quectel Wireless Solutions Co.,Ltd.", "deviceType": "tv", "alive": true,
    "source": "ping+arp", "stableId": "cast:5027e389-6807-0884-56a6-f19d574c67cc" }
] }
```

```json
{ "type": "result", "id": "<id команды>", "ok": true, "data": { } }
```

При ошибке: `{ "type": "result", "id": "...", "ok": false, "error": "текст" }`.

Сообщения **хаб → агент**:

```json
{ "type": "command", "id": "<uuid>", "action": "volume", "payload": { "action": "volume", "level": 50 } }
```

Агент периодически (каждые 3 с) шлёт `state`; состояние ПК, мониторы и приложения обновляются на лету. При переподключении нового WebSocket с тем же `pcId` старое соединение закрывается. Хаб принимает сообщения до 4 МБ — кадр превью должен укладываться в этот лимит (ширина ≤ 1600, качество ≤ 80).

## Поиск хаба (UDP)

Android шлёт широковещательно на `255.255.255.255:47820` (и направленно на `x.y.z.255:47820`) текст `HOMEHUB_DISCOVER_V1`. Агент на основном ПК отвечает на адрес отправителя:

```json
{ "type": "homehub", "url": "http://192.168.1.18:8787", "name": "OVERCOMP", "version": 1 }
```

`url` строится из `publicHubUrl` (если задан) или из IP основного сетевого интерфейса и порта `hubUrl` из `agent.json`. Отвечает только агент, для которого `hubUrl` указывает на этот же ПК (loopback или собственный IP); агенты на других ПК ответчик не запускают.

## Сканирование сети (на стороне агента)

1. Определяется основной интерфейс с IPv4 и шлюзом (проводной Ethernet приоритетнее Wi-Fi, виртуальные/VPN-адаптеры штрафуются). Для масок шире `/24` сканируется локальный `/24`.
2. Для каждого адреса: ICMP ping (250 мс), при неудаче — TCP-проба портов 80, 443, 445, 3389, 22, 8060, 5000 (120 мс).
3. Для найденных хостов MAC берётся через `SendARP`, вендор — из встроенной базы OUI (Wireshark manuf).
4. Параллельно для каждого найденного хоста: запрос Cast `http://<ip>:8008/setup/eureka_info` (таймаут 700 мс). Если ответ содержит `name` и `ssdp_udn` — устройство получает `hostname = name`, `stableId = "cast:<UDN>"`, `deviceType = "tv"`.
5. Если Cast не ответил — reverse DNS с таймаутом 1000 мс; тип угадывается по шлюзу, имени хоста и вендору (`router`, `tv`, `phone`, `computer`, `unknown`).

Ограничение: агент не может определить, к какой точке доступа подключён чужой телефон/ТВ. Это знает только роутер/контроллер Wi-Fi. Сейчас точка доступа известна для ПК (через `wlanapi.dll`, если ПК на Wi-Fi), для телефона с приложением (через presence), для онлайн-клиентов TP-Link Archer C80 (сервис `router`) и для Wi-Fi/прямых LAN-клиентов TS-4224 Белтелеком (сервис `beltelecom`).
