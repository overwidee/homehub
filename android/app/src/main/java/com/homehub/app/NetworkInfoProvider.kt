package com.homehub.app

import android.content.Context
import android.net.wifi.WifiManager
import android.util.Log
import java.net.Inet4Address
import java.net.NetworkInterface

data class WifiConnection(
    val ssid: String?,
    val bssid: String?
)

object NetworkInfoProvider {
    /**
     * Локальный IPv4 телефона. Сначала ищем Wi-Fi интерфейс, затем любой другой
     * (мобильная сеть и VPN для домашнего сценария не подходят, но пусть будут запасным вариантом).
     */
    fun getLocalIpv4(): String? {
        return try {
            val candidates = mutableListOf<Pair<String, String>>()
            val interfaces = NetworkInterface.getNetworkInterfaces() ?: return null
            for (ni in interfaces) {
                if (!ni.isUp || ni.isLoopback) continue
                for (addr in ni.inetAddresses) {
                    if (addr is Inet4Address && !addr.isLoopbackAddress) {
                        val ip = addr.hostAddress ?: continue
                        if (ip.startsWith("169.254.")) continue
                        candidates.add(ni.name.orEmpty() to ip)
                    }
                }
            }
            candidates.firstOrNull { (name, _) -> name.startsWith("wlan", ignoreCase = true) }?.second
                ?: candidates.firstOrNull()?.second
        } catch (_: Exception) {
            null
        }
    }

    @Suppress("DEPRECATION")
    fun getWifiInfo(context: Context): WifiConnection? {
        return try {
            val wm = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager ?: return null
            val info = wm.connectionInfo ?: return null
            val rawSsid = info.ssid
            val ssid = rawSsid
                ?.trim('"')
                ?.takeIf { it.isNotBlank() && !it.contains("unknown", ignoreCase = true) }
            val bssid = info.bssid?.takeIf { it.isNotBlank() && it != "02:00:00:00:00:00" }
            if (ssid == null && bssid == null) null else WifiConnection(ssid, bssid)
        } catch (e: SecurityException) {
            Log.w("HomeHub", "WifiInfo: permission denied: ${e.message}")
            null
        } catch (e: Exception) {
            Log.w("HomeHub", "WifiInfo: error: ${e.message}")
            null
        }
    }
}
