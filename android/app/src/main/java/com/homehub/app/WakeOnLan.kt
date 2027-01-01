package com.homehub.app

import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress

object WakeOnLan {
    /**
     * Отправляет magic packet широковещательно из телефона. Работает, даже если хаб на ПК выключен.
     */
    fun send(mac: String, ip: String?): List<String> {
        val macBytes = parseMac(mac) ?: throw IllegalArgumentException("Некорректный MAC-адрес: $mac")
        val packet = ByteArray(6 + 16 * 6) { 0xFF.toByte() }
        for (i in 0 until 16) {
            System.arraycopy(macBytes, 0, packet, 6 + i * 6, 6)
        }

        val targets = LinkedHashSet<String>()
        targets.add("255.255.255.255")

        val localIp = NetworkInfoProvider.getLocalIpv4()
        if (localIp != null) {
            val parts = localIp.split(".")
            if (parts.size == 4) {
                targets.add("${parts[0]}.${parts[1]}.${parts[2]}.255")
            }
        }
        if (!ip.isNullOrBlank()) {
            targets.add(ip.trim())
        }

        val sentTo = LinkedHashSet<String>()
        var lastError: Exception? = null
        for (target in targets) {
            for (port in intArrayOf(9, 7)) {
                try {
                    DatagramSocket().use { socket ->
                        socket.broadcast = true
                        val address = InetAddress.getByName(target)
                        socket.send(DatagramPacket(packet, packet.size, address, port))
                    }
                    sentTo.add(target)
                } catch (e: Exception) {
                    lastError = e
                }
            }
        }

        if (sentTo.isEmpty()) {
            throw IllegalStateException("Не удалось отправить Wake-on-LAN: ${lastError?.message ?: "нет сети"}")
        }
        return sentTo.toList()
    }

    private fun parseMac(mac: String): ByteArray? {
        val hex = mac.filter { it.isDigit() || it.lowercaseChar() in 'a'..'f' }
        if (hex.length != 12) return null
        return ByteArray(6) { i -> hex.substring(i * 2, i * 2 + 2).toInt(16).toByte() }
    }
}
