package com.homehub.app

import com.google.gson.Gson
import com.google.gson.JsonParser
import com.google.gson.reflect.TypeToken
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketTimeoutException
import java.net.URLEncoder
import java.util.concurrent.TimeUnit

class ApiException(message: String, val statusCode: Int? = null) : Exception(message)

class ApiClient {
    private val gson = Gson()
    private val http = OkHttpClient.Builder()
        .connectTimeout(3, TimeUnit.SECONDS)
        .readTimeout(25, TimeUnit.SECONDS)
        .writeTimeout(10, TimeUnit.SECONDS)
        .build()
    private val jsonMedia = "application/json; charset=utf-8".toMediaType()

    fun normalizeBaseUrl(raw: String): String {
        var value = raw.trim().trimEnd('/')
        if (value.isEmpty()) return ""
        if (!value.startsWith("http://", ignoreCase = true) && !value.startsWith("https://", ignoreCase = true)) {
            value = "http://$value"
        }
        return value
    }

    fun isValidBaseUrl(raw: String): Boolean {
        val value = normalizeBaseUrl(raw)
        if (value.isEmpty()) return false
        return try {
            val uri = java.net.URI(value)
            !uri.host.isNullOrBlank()
        } catch (_: Exception) {
            false
        }
    }

    suspend fun pair(baseUrl: String, code: String, phoneName: String): PairResponse = withContext(Dispatchers.IO) {
        val body = executeJson(
            baseUrl = baseUrl,
            path = "/api/pair",
            method = "POST",
            token = null,
            body = mapOf("code" to code, "phoneName" to phoneName)
        )
        gson.fromJson(body, PairResponse::class.java)
    }

    suspend fun getDevices(baseUrl: String, token: String): List<DeviceDto> = withContext(Dispatchers.IO) {
        val body = executeJson(baseUrl, "/api/devices", "GET", token, null)
        val type = object : TypeToken<List<DeviceDto>>() {}.type
        gson.fromJson<List<DeviceDto>>(body, type) ?: emptyList()
    }

    suspend fun sendPresence(baseUrl: String, token: String, presence: PresenceRequest) = withContext(Dispatchers.IO) {
        executeJson(baseUrl, "/api/client/presence", "POST", token, presence)
        Unit
    }

    suspend fun triggerScan(baseUrl: String, token: String) = withContext(Dispatchers.IO) {
        executeJson(baseUrl, "/api/scan", "POST", token, emptyMap<String, Any>())
        Unit
    }

    suspend fun sendCommand(baseUrl: String, token: String, pcId: String, payload: Map<String, Any?>): CommandResultDto =
        withContext(Dispatchers.IO) {
            val encodedId = URLEncoder.encode(pcId, "UTF-8")
            val body = executeJson(baseUrl, "/api/pcs/$encodedId/command", "POST", token, payload)
            gson.fromJson(body, CommandResultDto::class.java)
        }

    suspend fun getScreenFrame(
        baseUrl: String,
        token: String,
        pcId: String,
        monitor: Int,
        width: Int,
        quality: Int
    ): ScreenFrameDto = withContext(Dispatchers.IO) {
        val encodedId = URLEncoder.encode(pcId, "UTF-8")
        val body = executeJson(
            baseUrl,
            "/api/pcs/$encodedId/screen?monitor=$monitor&width=$width&quality=$quality",
            "GET",
            token,
            null
        )
        gson.fromJson(body, ScreenFrameDto::class.java)
    }

    suspend fun saveDeviceMetadata(
        baseUrl: String,
        token: String,
        key: String,
        name: String?,
        category: String?,
        known: Boolean
    ) = withContext(Dispatchers.IO) {
        executeJson(
            baseUrl,
            "/api/devices/metadata",
            "PUT",
            token,
            mapOf("key" to key, "name" to name, "category" to category, "known" to known)
        )
        Unit
    }

    // --- Android TV Remote v2 ---

    suspend fun getTvStatus(baseUrl: String, token: String, tvKey: String): TvStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/tvs/$encoded/status", "GET", token, null)
        gson.fromJson(body, TvStatusDto::class.java)
    }

    suspend fun startTvPairing(baseUrl: String, token: String, tvKey: String): TvStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/tvs/$encoded/pair/start", "POST", token, emptyMap<String, Any>())
        gson.fromJson(body, TvStatusDto::class.java)
    }

    suspend fun finishTvPairing(baseUrl: String, token: String, tvKey: String, code: String): TvStatusDto =
        withContext(Dispatchers.IO) {
            val encoded = URLEncoder.encode(tvKey, "UTF-8")
            val body = executeJson(
                baseUrl,
                "/api/tvs/$encoded/pair/finish",
                "POST",
                token,
                mapOf("code" to code)
            )
            gson.fromJson(body, TvStatusDto::class.java)
        }

    suspend fun sendTvCommand(
        baseUrl: String,
        token: String,
        tvKey: String,
        payload: Map<String, Any?>
    ) = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        executeJson(baseUrl, "/api/tvs/$encoded/command", "POST", token, payload)
        Unit
    }

    suspend fun unpairTv(baseUrl: String, token: String, tvKey: String): TvStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/tvs/$encoded/unpair", "POST", token, emptyMap<String, Any>())
        gson.fromJson(body, TvStatusDto::class.java)
    }

    // --- Связка «телевизор + приставка = один ТВ» ---

    suspend fun linkDevices(baseUrl: String, token: String, parentKey: String, childKey: String) =
        withContext(Dispatchers.IO) {
            executeJson(
                baseUrl,
                "/api/devices/link",
                "POST",
                token,
                mapOf("parentKey" to parentKey, "childKey" to childKey)
            )
            Unit
        }

    suspend fun unlinkDevice(baseUrl: String, token: String, childKey: String) = withContext(Dispatchers.IO) {
        executeJson(
            baseUrl,
            "/api/devices/unlink",
            "POST",
            token,
            mapOf("childKey" to childKey)
        )
        Unit
    }

    // --- LG webOS ---

    suspend fun getLgStatus(baseUrl: String, token: String, tvKey: String): LgStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/lgtv/$encoded/status", "GET", token, null)
        gson.fromJson(body, LgStatusDto::class.java)
    }

    suspend fun startLgPairing(baseUrl: String, token: String, tvKey: String): LgStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/lgtv/$encoded/pair/start", "POST", token, emptyMap<String, Any>())
        gson.fromJson(body, LgStatusDto::class.java)
    }

    suspend fun sendLgCommand(
        baseUrl: String,
        token: String,
        tvKey: String,
        payload: Map<String, Any?>
    ) = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        executeJson(baseUrl, "/api/lgtv/$encoded/command", "POST", token, payload)
        Unit
    }

    suspend fun unpairLg(baseUrl: String, token: String, tvKey: String): LgStatusDto = withContext(Dispatchers.IO) {
        val encoded = URLEncoder.encode(tvKey, "UTF-8")
        val body = executeJson(baseUrl, "/api/lgtv/$encoded/unpair", "POST", token, emptyMap<String, Any>())
        gson.fromJson(body, LgStatusDto::class.java)
    }

    /**
     * Широковещательный UDP-поиск агента HomeHub в локальной сети.
     * Агент отвечает адресом хаба, доступным с телефона по Wi-Fi.
     */
    suspend fun discoverHubs(timeoutMs: Long = 2800): List<DiscoveredHub> = withContext(Dispatchers.IO) {
        val found = LinkedHashMap<String, DiscoveredHub>()
        val socket = DatagramSocket()
        try {
            socket.broadcast = true
            socket.soTimeout = 300
            val request = "HOMEHUB_DISCOVER_V1".toByteArray(Charsets.UTF_8)

            val targets = LinkedHashSet<InetAddress>()
            try {
                targets.add(InetAddress.getByName("255.255.255.255"))
            } catch (_: Exception) {
            }
            val localIp = NetworkInfoProvider.getLocalIpv4()
            if (localIp != null) {
                val parts = localIp.split(".")
                if (parts.size == 4) {
                    try {
                        targets.add(InetAddress.getByName("${parts[0]}.${parts[1]}.${parts[2]}.255"))
                    } catch (_: Exception) {
                    }
                }
            }

            for (target in targets) {
                try {
                    socket.send(DatagramPacket(request, request.size, target, DISCOVERY_PORT))
                } catch (_: Exception) {
                }
            }

            val deadline = System.currentTimeMillis() + timeoutMs
            val buffer = ByteArray(2048)
            while (System.currentTimeMillis() < deadline) {
                val packet = DatagramPacket(buffer, buffer.size)
                try {
                    socket.receive(packet)
                    val text = String(packet.data, packet.offset, packet.length, Charsets.UTF_8)
                    val obj = JsonParser.parseString(text).asJsonObject
                    if (obj.get("type")?.asString == "homehub") {
                        val url = obj.get("url")?.asString?.trimEnd('/').orEmpty()
                        if (url.isNotEmpty()) {
                            val name = obj.get("name")?.asString?.takeIf { it.isNotBlank() }
                            found[url] = DiscoveredHub(url, name)
                        }
                    }
                } catch (_: SocketTimeoutException) {
                } catch (_: Exception) {
                }
            }
        } finally {
            try {
                socket.close()
            } catch (_: Exception) {
            }
        }
        found.values.toList()
    }

    private fun executeJson(
        baseUrl: String,
        path: String,
        method: String,
        token: String?,
        body: Any?
    ): String {
        val base = normalizeBaseUrl(baseUrl)
        if (base.isEmpty()) throw ApiException("Не указан адрес хаба")

        val builder = Request.Builder().url(base + path)
        if (!token.isNullOrBlank()) {
            builder.header("Authorization", "Bearer $token")
        }
        when (method.uppercase()) {
            "GET" -> builder.get()
            else -> {
                val json = if (body == null) "{}" else gson.toJson(body)
                builder.method(method.uppercase(), json.toRequestBody(jsonMedia))
            }
        }

        val callResponse = try {
            http.newCall(builder.build()).execute()
        } catch (_: java.net.SocketTimeoutException) {
            throw ApiException("Хаб не ответил вовремя")
        } catch (_: java.io.IOException) {
            throw ApiException("Не удалось связаться с хабом. Проверьте адрес, Wi-Fi и что хаб запущен.")
        }

        callResponse.use { response ->
            val text = response.body?.string().orEmpty()
            if (!response.isSuccessful) {
                val message = try {
                    val obj = JsonParser.parseString(text).asJsonObject
                    obj.get("error")?.asString
                } catch (_: Exception) {
                    null
                }
                throw ApiException(
                    message?.takeIf { it.isNotBlank() } ?: "Ошибка хаба (HTTP ${response.code})",
                    response.code
                )
            }
            return text
        }
    }

    companion object {
        const val DISCOVERY_PORT = 47820
        const val DEFAULT_HUB_PORT = 8787
    }
}
