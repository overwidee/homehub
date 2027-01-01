package com.homehub.app

data class AccessPointDto(
    val ssid: String? = null,
    val bssid: String? = null,
    val name: String? = null
)

data class AppDto(
    val id: String = "",
    val name: String = "",
    val process: String? = null,
    val running: Boolean = false
)

data class MonitorDto(
    val index: Int = 0,
    val name: String? = null,
    val x: Int = 0,
    val y: Int = 0,
    val width: Int = 0,
    val height: Int = 0,
    val primary: Boolean = false
)

data class PcDto(
    val id: String = "",
    val name: String = "",
    val ip: String? = null,
    val mac: String? = null,
    val ssid: String? = null,
    val bssid: String? = null,
    val os: String? = null,
    val volume: Double? = null,
    val muted: Boolean? = null,
    val apps: List<AppDto>? = null,
    val capabilities: List<String>? = null,
    val monitors: List<MonitorDto>? = null
)

data class DeviceDto(
    val id: String = "",
    val name: String = "Устройство",
    val type: String = "unknown",
    val online: Boolean = false,
    val ip: String? = null,
    val mac: String? = null,
    val vendor: String? = null,
    val hostname: String? = null,
    val accessPoint: AccessPointDto? = null,
    val source: String? = null,
    val lastSeenUtc: String? = null,
    val pcId: String? = null,
    val pc: PcDto? = null,
    val known: Boolean = false,
    val metaKey: String? = null,
    val autoName: String? = null,
    val autoType: String? = null,
    val customName: String? = null,
    val connection: String? = null,
    val connectionLabel: String? = null,
    val tvProtocol: String? = null,
    val parentKey: String? = null,
    val childKey: String? = null
)

data class LgInputDto(
    val id: String = "",
    val appId: String = "",
    val label: String = ""
)

data class LgAppDto(
    val id: String = "",
    val title: String = ""
)

data class LgDeviceInfoDto(
    val model: String? = null,
    val version: String? = null,
    val mac: String? = null
)

data class LgStatusDto(
    val tvId: String? = null,
    val host: String? = null,
    val mac: String? = null,
    val paired: Boolean = false,
    val connected: Boolean = false,
    val pairing: Boolean = false,
    val isOn: Boolean? = null,
    val isScreenOn: Boolean? = null,
    val currentApp: String? = null,
    val currentAppName: String? = null,
    val volumeLevel: Int? = null,
    val muted: Boolean? = null,
    val soundOutput: String? = null,
    val inputs: List<LgInputDto>? = null,
    val apps: List<LgAppDto>? = null,
    val device: LgDeviceInfoDto? = null,
    val error: String? = null
)

data class ScreenFrameDto(
    val mimeType: String = "image/jpeg",
    val imageBase64: String = "",
    val monitor: Int = -1,
    val width: Int = 0,
    val height: Int = 0,
    val sourceWidth: Int = 0,
    val sourceHeight: Int = 0,
    val capturedAtUtc: String? = null
)

data class TvVolumeDto(
    val level: Int = 0,
    val max: Int = 100,
    val muted: Boolean = false
)

data class TvDeviceInfoDto(
    val manufacturer: String? = null,
    val model: String? = null,
    val swVersion: String? = null
)

data class TvStatusDto(
    val tvId: String? = null,
    val host: String? = null,
    val paired: Boolean = false,
    val connected: Boolean = false,
    val pairing: Boolean = false,
    val isOn: Boolean? = null,
    val currentApp: String? = null,
    val volume: TvVolumeDto? = null,
    val device: TvDeviceInfoDto? = null,
    val error: String? = null
)

data class PairResponse(
    val token: String = "",
    val clientId: String = "",
    val hubName: String = "",
    val hubId: String = ""
)

data class PresenceRequest(
    val localIp: String? = null,
    val ssid: String? = null,
    val bssid: String? = null,
    val name: String? = null
)

data class CommandResultDto(
    val ok: Boolean = false,
    val error: String? = null
)

data class DiscoveredHub(
    val url: String,
    val name: String?
)
