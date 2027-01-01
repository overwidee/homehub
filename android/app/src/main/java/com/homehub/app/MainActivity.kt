package com.homehub.app

import android.Manifest
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.ExperimentalMaterial3ExpressiveApi
import androidx.compose.material3.MaterialExpressiveTheme
import androidx.compose.material3.MotionScheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.dynamicDarkColorScheme
import androidx.compose.material3.dynamicLightColorScheme
import androidx.compose.material3.expressiveLightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.core.content.ContextCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.repeatOnLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            HomeHubTheme {
                HomeHubRoot()
            }
        }
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun HomeHubTheme(darkTheme: Boolean = isSystemInDarkTheme(), content: @Composable () -> Unit) {
    val context = LocalContext.current
    // Material 3 Expressive: выразительная цветовая схема (или динамические цвета обоев),
    // пружинные motion-схемы и крупная шкала форм по умолчанию.
    val colorScheme = when {
        Build.VERSION.SDK_INT >= Build.VERSION_CODES.S ->
            if (darkTheme) dynamicDarkColorScheme(context) else dynamicLightColorScheme(context)
        darkTheme -> darkColorScheme()
        else -> expressiveLightColorScheme()
    }
    MaterialExpressiveTheme(
        colorScheme = colorScheme,
        motionScheme = MotionScheme.expressive(),
        content = content
    )
}

@Composable
fun HomeHubRoot(vm: HubViewModel = viewModel()) {
    val state by vm.state.collectAsStateWithLifecycle()
    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current

    LaunchedEffect(lifecycleOwner) {
        lifecycleOwner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            vm.pollWhileActive()
        }
    }

    val snackbarHostState = remember { SnackbarHostState() }
    LaunchedEffect(state.message) {
        val message = state.message ?: return@LaunchedEffect
        snackbarHostState.showSnackbar(message, withDismissAction = true)
        vm.consumeMessage()
    }

    // Разрешения на Wi-Fi и геолокацию нужны только для чтения SSID/BSSID точки доступа телефона.
    var permissionAsked by rememberSaveable { mutableStateOf(false) }
    val wifiPermissions = if (Build.VERSION.SDK_INT >= 33) {
        arrayOf(Manifest.permission.NEARBY_WIFI_DEVICES, Manifest.permission.ACCESS_FINE_LOCATION)
    } else {
        arrayOf(Manifest.permission.ACCESS_FINE_LOCATION)
    }
    val permissionLauncher = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { }
    LaunchedEffect(state.paired) {
        if (state.paired && !permissionAsked) {
            permissionAsked = true
            val missing = wifiPermissions.filter {
                ContextCompat.checkSelfPermission(context, it) != PackageManager.PERMISSION_GRANTED
            }
            if (missing.isNotEmpty()) {
                try {
                    permissionLauncher.launch(missing.toTypedArray())
                } catch (_: Exception) {
                }
            }
        }
    }

    Scaffold(
        modifier = Modifier.fillMaxSize(),
        contentWindowInsets = WindowInsets(0, 0, 0, 0),
        snackbarHost = { SnackbarHost(snackbarHostState) }
    ) { innerPadding ->
        Box(Modifier.fillMaxSize().padding(innerPadding)) {
            val selectedId = state.selectedPcId
            val selectedDevice = selectedId?.let { id ->
                state.devices.firstOrNull { it.pcId == id || it.pc?.id == id }
            }
            val selectedTvKey = state.selectedTvKey
            val selectedTvDevice = selectedTvKey?.let { key ->
                state.devices.firstOrNull { it.metaKey == key || it.id == key }
            }
            val selectedLgKey = state.selectedLgKey
            val selectedLgDevice = selectedLgKey?.let { key ->
                state.devices.firstOrNull { it.metaKey == key || it.id == key }
            }

            // Системный «Назад» (кнопка или свайп от края): сначала закрываем превью/экран,
            // из приставки возвращаемся к её телевизору, а не выходим из приложения.
            BackHandler(
                enabled = state.paired && (selectedId != null || selectedTvKey != null || selectedLgKey != null)
            ) {
                when {
                    selectedId != null -> {
                        if (state.previewOpen) vm.closePreview() else vm.closePc()
                    }
                    selectedTvKey != null -> {
                        val linkedParent = selectedTvDevice?.parentKey?.let { parentKey ->
                            state.devices.firstOrNull { it.metaKey == parentKey || it.id == parentKey }
                        }
                        if (linkedParent != null) vm.openLg(linkedParent) else vm.closeTv()
                    }
                    selectedLgKey != null -> vm.closeLg()
                }
            }

            when {
                !state.paired -> SetupScreen(state, vm)
                selectedId != null && selectedDevice != null ->
                    if (state.previewOpen) ScreenPreviewScreen(state, selectedDevice, vm)
                    else PcScreen(state, selectedDevice, vm)
                selectedLgKey != null && selectedLgDevice != null ->
                    LgTvScreen(state, selectedLgDevice, vm)
                selectedTvKey != null && selectedTvDevice != null ->
                    TvScreen(state, selectedTvDevice, vm)
                else -> {
                    if (selectedId != null) {
                        LaunchedEffect(selectedId) { vm.closePc() }
                    }
                    if (selectedTvKey != null) {
                        LaunchedEffect(selectedTvKey) { vm.closeTv() }
                    }
                    if (selectedLgKey != null) {
                        LaunchedEffect(selectedLgKey) { vm.closeLg() }
                    }
                    DevicesScreen(state, vm)
                }
            }
        }
    }
}
