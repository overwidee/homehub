package com.homehub.app

import android.content.Context
import android.os.Build
import com.google.gson.Gson
import com.google.gson.reflect.TypeToken

class Prefs(context: Context) {
    private val sp = context.applicationContext.getSharedPreferences("homehub", Context.MODE_PRIVATE)
    private val gson = Gson()

    var token: String?
        get() = sp.getString("token", null)?.takeIf { it.isNotBlank() }
        set(value) {
            sp.edit().apply {
                if (value.isNullOrBlank()) remove("token") else putString("token", value)
            }.apply()
        }

    var hubUrl: String?
        get() = sp.getString("hub_url", null)?.takeIf { it.isNotBlank() }
        set(value) {
            sp.edit().apply {
                if (value.isNullOrBlank()) remove("hub_url") else putString("hub_url", value)
            }.apply()
        }

    var hubName: String?
        get() = sp.getString("hub_name", null)?.takeIf { it.isNotBlank() }
        set(value) {
            sp.edit().apply {
                if (value.isNullOrBlank()) remove("hub_name") else putString("hub_name", value)
            }.apply()
        }

    var phoneName: String
        get() = sp.getString("phone_name", null)?.takeIf { it.isNotBlank() } ?: defaultPhoneName()
        set(value) {
            sp.edit().putString("phone_name", value.trim()).apply()
        }

    val isPaired: Boolean
        get() = token != null && hubUrl != null

    fun defaultPhoneName(): String {
        val manufacturer = Build.MANUFACTURER?.trim().orEmpty()
        val model = Build.MODEL?.trim().orEmpty()
        val combined = when {
            model.isBlank() -> "Телефон"
            manufacturer.isBlank() || model.startsWith(manufacturer, ignoreCase = true) -> model
            else -> "$manufacturer $model"
        }
        return combined.replaceFirstChar { it.uppercaseChar() }
    }

    fun saveDevices(devices: List<DeviceDto>) {
        try {
            sp.edit().putString("cached_devices", gson.toJson(devices)).apply()
        } catch (_: Exception) {
        }
    }

    fun loadDevices(): List<DeviceDto> {
        return try {
            val json = sp.getString("cached_devices", null) ?: return emptyList()
            val type = object : TypeToken<List<DeviceDto>>() {}.type
            gson.fromJson<List<DeviceDto>>(json, type) ?: emptyList()
        } catch (_: Exception) {
            emptyList()
        }
    }

    fun clearPairing() {
        sp.edit().remove("token").remove("hub_name").remove("cached_devices").apply()
    }
}
