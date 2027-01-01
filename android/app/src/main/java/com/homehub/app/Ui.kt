package com.homehub.app

import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Slider
import androidx.compose.material3.Surface
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRow
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlin.math.roundToInt
import androidx.compose.foundation.Canvas
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.automirrored.rounded.Logout
import androidx.compose.material.icons.automirrored.rounded.VolumeDown
import androidx.compose.material.icons.automirrored.rounded.VolumeOff
import androidx.compose.material.icons.automirrored.rounded.VolumeUp
import androidx.compose.material.icons.rounded.Bedtime
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.ChevronRight
import androidx.compose.material.icons.rounded.Computer
import androidx.compose.material.icons.rounded.DevicesOther
import androidx.compose.material.icons.rounded.Edit
import androidx.compose.material.icons.rounded.Home
import androidx.compose.material.icons.rounded.Info
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.KeyboardArrowUp
import androidx.compose.material.icons.rounded.Lan
import androidx.compose.material.icons.rounded.LightMode
import androidx.compose.material.icons.rounded.Lightbulb
import androidx.compose.material.icons.rounded.Menu
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.PowerSettingsNew
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Router
import androidx.compose.material.icons.rounded.Settings
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material.icons.rounded.SkipPrevious
import androidx.compose.material.icons.rounded.Smartphone
import androidx.compose.material.icons.rounded.SportsEsports
import androidx.compose.material.icons.rounded.Tv
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.material3.ExperimentalMaterial3ExpressiveApi
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.FilledTonalIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.IconButtonShapes
import androidx.compose.material3.LoadingIndicator
import androidx.compose.material3.MaterialShapes
import androidx.compose.material3.PrimaryTabRow
import androidx.compose.material3.toShape
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.Shape
import androidx.graphics.shapes.RoundedPolygon
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.unit.Dp

private val OnlineGreen = Color(0xFF16A34A)
private val OfflineGray = Color(0xFF9CA3AF)

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun SetupScreen(state: HubUiState, vm: HubViewModel) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background)
            .statusBarsPadding()
            .navigationBarsPadding()
            .imePadding()
            .verticalScroll(rememberScrollState())
            .padding(24.dp)
    ) {
        Spacer(Modifier.height(20.dp))
        Text(
            text = "HomeHub",
            style = MaterialTheme.typography.displaySmallEmphasized,
            color = MaterialTheme.colorScheme.primary
        )
        Spacer(Modifier.height(4.dp))
        Text(
            text = "Пульт для устройств дома",
            style = MaterialTheme.typography.titleMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
        Spacer(Modifier.height(24.dp))

        Card(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(16.dp)) {
                Text("Подключение к хабу", style = MaterialTheme.typography.titleMediumEmphasized)
                Spacer(Modifier.height(6.dp))
                Text(
                    "Хаб работает на основном ПК. Нажмите «Найти хаб» или введите адрес вручную.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                Spacer(Modifier.height(14.dp))

                OutlinedTextField(
                    value = state.setupUrl,
                    onValueChange = vm::setSetupUrl,
                    label = { Text("Адрес хаба") },
                    placeholder = { Text("http://192.168.1.10:8787") },
                    singleLine = true,
                    enabled = !state.setupBusy,
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(
                    value = state.setupCode,
                    onValueChange = vm::setSetupCode,
                    label = { Text("Код сопряжения") },
                    singleLine = true,
                    enabled = !state.setupBusy,
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(
                    value = state.setupName,
                    onValueChange = vm::setSetupName,
                    label = { Text("Имя телефона") },
                    singleLine = true,
                    enabled = !state.setupBusy,
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(Modifier.height(14.dp))

                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(
                        onClick = vm::discoverHub,
                        enabled = !state.setupBusy,
                        modifier = Modifier.weight(1f)
                    ) {
                        Text(if (state.setupBusy) "Поиск…" else "Найти хаб")
                    }
                    Button(
                        onClick = vm::pair,
                        enabled = !state.setupBusy,
                        modifier = Modifier.weight(1f)
                    ) {
                        Text(if (state.setupBusy) "Ждите…" else "Подключиться")
                    }
                }

                state.setupInfo?.let {
                    Spacer(Modifier.height(12.dp))
                    Text(it, color = MaterialTheme.colorScheme.primary, style = MaterialTheme.typography.bodySmall)
                }
                state.setupError?.let {
                    Spacer(Modifier.height(12.dp))
                    Text(it, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
                }
            }
        }

        Spacer(Modifier.height(16.dp))
        Text(
            text = "Код сопряжения по умолчанию — 123456. Он задаётся в файле .env рядом с docker-compose.yml. " +
                "Поиск хаба работает, если на ПК запущен агент и брандмауэр разрешает UDP 47820.",
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class, ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun DevicesScreen(state: HubUiState, vm: HubViewModel) {
    var confirmUnpair by remember { mutableStateOf(false) }
    var editingDevice by remember { mutableStateOf<DeviceDto?>(null) }
    // -1 — вкладка выбирается автоматически: известные, если они уже есть, иначе неизвестные.
    var selectedTab by rememberSaveable { mutableStateOf(-1) }

    val devices = state.devices
    val knownDevices = devices.filter { it.known }
    val unknownDevices = devices.filter { !it.known }
    val activeTab = if (selectedTab == -1) {
        if (knownDevices.isNotEmpty()) 0 else 1
    } else {
        selectedTab
    }
    val visibleDevices = if (activeTab == 0) knownDevices else unknownDevices
    val listedDevices = visibleDevices.filter { it.parentKey == null }
    val onlineCount = devices.count { it.online && !state.offline }
    val controllableCount = devices.count { canControlDevice(it) }
    val sections = groupDevices(listedDevices)

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Column {
                        Text("Устройства", style = MaterialTheme.typography.titleLargeEmphasized)
                        Text(
                            text = state.hubName ?: "HomeHub",
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }
                },
                actions = {
                    IconButton(onClick = vm::scan, enabled = state.paired && !state.scanning) {
                        if (state.scanning) {
                            LoadingIndicator(Modifier.size(24.dp), color = MaterialTheme.colorScheme.primary)
                        } else {
                            Icon(Icons.Rounded.Refresh, contentDescription = "Сканировать сеть")
                        }
                    }
                    IconButton(onClick = { confirmUnpair = true }) {
                        Icon(Icons.AutoMirrored.Rounded.Logout, contentDescription = "Отвязать телефон от хаба")
                    }
                }
            )
        }
    ) { padding ->
        Column(Modifier.padding(padding).fillMaxSize()) {
            if (state.offline) {
                OfflineBanner("Хаб недоступен. Показан последний сохранённый список; статусы могут быть устаревшими. ПК можно разбудить через Wake-on-LAN.")
            }

            Surface(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp),
                shape = MaterialTheme.shapes.extraLarge,
                color = MaterialTheme.colorScheme.surfaceContainerLow
            ) {
                Row(
                    modifier = Modifier.padding(horizontal = 18.dp, vertical = 14.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(Modifier.weight(1f)) {
                        Text(
                            text = "В сети сейчас",
                            style = MaterialTheme.typography.labelMedium,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                        Row(verticalAlignment = Alignment.Bottom) {
                            Text(
                                text = "$onlineCount",
                                style = MaterialTheme.typography.headlineMedium,
                                fontWeight = FontWeight.Bold
                            )
                            Text(
                                text = " из ${devices.size}",
                                style = MaterialTheme.typography.titleMedium,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                modifier = Modifier.padding(start = 4.dp, bottom = 3.dp)
                            )
                        }
                    }
                    Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        Surface(
                            shape = CircleShape,
                            color = MaterialTheme.colorScheme.primaryContainer,
                            contentColor = MaterialTheme.colorScheme.onPrimaryContainer
                        ) {
                            Text(
                                text = "Управляемых: $controllableCount",
                                style = MaterialTheme.typography.labelMedium,
                                modifier = Modifier.padding(horizontal = 12.dp, vertical = 6.dp)
                            )
                        }
                        Text(
                            text = if (state.offline) "хаб недоступен" else "обновляется автоматически",
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }
            }

            if (devices.isEmpty()) {
                EmptyDevicesMessage(state.offline)
            } else {
                SingleChoiceSegmentedButtonRow(
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 4.dp)
                ) {
                    SegmentedButton(
                        selected = activeTab == 0,
                        onClick = { selectedTab = 0 },
                        shape = SegmentedButtonDefaults.itemShape(index = 0, count = 2),
                        label = { Text("Известные (${knownDevices.size})", maxLines = 1) }
                    )
                    SegmentedButton(
                        selected = activeTab == 1,
                        onClick = { selectedTab = 1 },
                        shape = SegmentedButtonDefaults.itemShape(index = 1, count = 2),
                        label = { Text("Неизвестные (${unknownDevices.size})", maxLines = 1) }
                    )
                }

                if (listedDevices.isEmpty()) {
                    Box(
                        modifier = Modifier.fillMaxSize().padding(24.dp),
                        contentAlignment = Alignment.Center
                    ) {
                        Column(horizontalAlignment = Alignment.CenterHorizontally) {
                            Text(
                                text = when {
                                    visibleDevices.isNotEmpty() -> "Все приставки объединены с телевизорами"
                                    activeTab == 0 -> "Нет известных устройств"
                                    else -> "Нет неизвестных устройств"
                                },
                                style = MaterialTheme.typography.titleMedium,
                                textAlign = TextAlign.Center
                            )
                            Spacer(Modifier.height(8.dp))
                            Text(
                                text = when {
                                    visibleDevices.isNotEmpty() -> "Откройте карточку телевизора или измените привязку в окне редактирования."
                                    activeTab == 0 -> "На вкладке «Неизвестные» нажмите ✎ у устройства, задайте название и категорию — оно появится здесь и будет узнаваться даже после смены IP."
                                    else -> "Все найденные устройства уже добавлены в известные."
                                },
                                textAlign = TextAlign.Center,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                style = MaterialTheme.typography.bodyMedium
                            )
                        }
                    }
                } else {
                    LazyColumn(
                        modifier = Modifier.fillMaxSize(),
                        contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 28.dp),
                        verticalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
                        sections.forEach { section ->
                            item(key = "section:${section.kind.name}") {
                                DeviceGroupHeader(section)
                            }
                            items(section.devices, key = { "device:${it.id}" }) { device ->
                                val linkedChild = device.childKey?.let { key ->
                                    state.devices.firstOrNull { it.metaKey == key || it.id == key }
                                }
                                DeviceCard(
                                    device = device,
                                    linkedChild = linkedChild,
                                    hubOffline = state.offline,
                                    onClick = {
                                        val id = device.pcId ?: device.pc?.id
                                        when {
                                            id != null -> vm.openPc(id)
                                            device.tvProtocol == "webos" -> vm.openLg(device)
                                            canOpenTv(device) -> vm.openTv(device)
                                            else -> editingDevice = device
                                        }
                                    },
                                    onEdit = { editingDevice = device }
                                )
                            }
                        }
                    }
                }
            }
        }
    }

    editingDevice?.let { device ->
        val linkOptions = deviceLinkOptions(device, state.devices)
        EditDeviceDialog(
            device = device,
            linkOptions = linkOptions,
            onDismiss = { editingDevice = null },
            onSave = { name, category, known, linkKey ->
                editingDevice = null
                selectedTab = if (known) 0 else 1
                vm.saveDeviceMetadata(device, name, category, known)
                if (known && linkOptions != null) {
                    val deviceKey = device.metaKey ?: device.id
                    val previous = linkOptions.selectedKey
                    if (linkKey == null) {
                        if (previous != null) {
                            if (linkOptions.linkAsParent) vm.unlinkDevice(previous) else vm.unlinkDevice(deviceKey)
                        }
                    } else if (linkKey != previous) {
                        if (linkOptions.linkAsParent) vm.linkDevices(deviceKey, linkKey)
                        else vm.linkDevices(linkKey, deviceKey)
                    }
                }
            }
        )
    }

    if (confirmUnpair) {
        AlertDialog(
            onDismissRequest = { confirmUnpair = false },
            title = { Text("Отключиться от хаба?") },
            text = { Text("Токен сопряжения и сохранённый список устройств будут удалены с телефона.") },
            confirmButton = {
                TextButton(onClick = {
                    confirmUnpair = false
                    vm.unpair()
                }) { Text("Отключиться") }
            },
            dismissButton = {
                TextButton(onClick = { confirmUnpair = false }) { Text("Отмена") }
            }
        )
    }
}

@Composable
private fun EmptyDevicesMessage(offline: Boolean) {
    Box(
        modifier = Modifier.fillMaxSize().padding(24.dp),
        contentAlignment = Alignment.Center
    ) {
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Text(
                text = if (offline) "Хаб недоступен" else "Устройства не найдены",
                style = MaterialTheme.typography.titleMedium
            )
            Spacer(Modifier.height(8.dp))
            Text(
                text = if (offline) {
                    "Проверьте, что основной ПК включён, Docker Desktop запущен и контейнер homehub-hub работает. " +
                        "Если ПК выключен, включите его кнопкой Wake-on-LAN из карточки ПК — она появится после первого успешного подключения."
                } else {
                    "Проверьте, что Windows-агент запущен на ПК. Нажмите «Сканировать» или подождите: список обновляется автоматически."
                },
                textAlign = TextAlign.Center,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodyMedium
            )
        }
    }
}

private enum class DeviceSectionKind { COMPUTERS, TV, ROUTERS, PHONES, OTHER }

private data class DeviceSection(
    val kind: DeviceSectionKind,
    val title: String,
    val subtitle: String,
    val icon: ImageVector,
    val devices: List<DeviceDto>
)

private data class SectionColors(val accent: Color, val container: Color, val onContainer: Color)

private fun canOpenTv(device: DeviceDto): Boolean =
    device.tvProtocol == "androidtv" ||
        device.type == "tv" ||
        (device.type == "console" && device.id.startsWith("cast:", ignoreCase = true))

private fun canControlDevice(device: DeviceDto): Boolean {
    val pcId = device.pcId ?: device.pc?.id
    return pcId != null || device.tvProtocol == "webos" || canOpenTv(device)
}

private fun sectionKindOf(device: DeviceDto): DeviceSectionKind {
    val pcId = device.pcId ?: device.pc?.id
    return when {
        pcId != null || device.type == "computer" -> DeviceSectionKind.COMPUTERS
        device.tvProtocol != null || device.type == "tv" || device.type == "console" -> DeviceSectionKind.TV
        device.type == "router" -> DeviceSectionKind.ROUTERS
        device.type == "phone" -> DeviceSectionKind.PHONES
        else -> DeviceSectionKind.OTHER
    }
}

private fun groupDevices(devices: List<DeviceDto>): List<DeviceSection> {
    val grouped = devices.groupBy(::sectionKindOf)
    fun sorted(kind: DeviceSectionKind): List<DeviceDto> =
        grouped[kind].orEmpty().sortedWith(
            compareByDescending<DeviceDto> { it.online }.thenBy { it.name.lowercase() }
        )

    return listOf(
        DeviceSection(
            DeviceSectionKind.COMPUTERS, "Компьютеры", "Управление ПК и превью экрана",
            Icons.Rounded.Computer, sorted(DeviceSectionKind.COMPUTERS)
        ),
        DeviceSection(
            DeviceSectionKind.TV, "ТВ и приставки", "Пульт, приложения и входы",
            Icons.Rounded.Tv, sorted(DeviceSectionKind.TV)
        ),
        DeviceSection(
            DeviceSectionKind.ROUTERS, "Роутеры", "Сеть и точки доступа",
            Icons.Rounded.Router, sorted(DeviceSectionKind.ROUTERS)
        ),
        DeviceSection(
            DeviceSectionKind.PHONES, "Телефоны", "Мобильные устройства",
            Icons.Rounded.Smartphone, sorted(DeviceSectionKind.PHONES)
        ),
        DeviceSection(
            DeviceSectionKind.OTHER, "Другие устройства", "IoT и прочие устройства",
            Icons.Rounded.DevicesOther, sorted(DeviceSectionKind.OTHER)
        )
    ).filter { it.devices.isNotEmpty() }
}

private data class DeviceLinkOptions(
    val title: String,
    val hint: String,
    val noneLabel: String,
    val candidates: List<DeviceDto>,
    val selectedKey: String?,
    val linkAsParent: Boolean
)

private fun deviceLinkOptions(device: DeviceDto, allDevices: List<DeviceDto>): DeviceLinkOptions? {
    val key = device.metaKey ?: device.id
    if (device.pcId != null || device.pc != null || device.type == "computer") return null
    val isParentCandidate = device.tvProtocol == "webos"
    if (isParentCandidate) {
        val candidates = allDevices.filter { other ->
            (other.tvProtocol == "androidtv" || other.type == "console") &&
                other.id != device.id &&
                other.pcId == null &&
                (other.parentKey == null || other.parentKey == key)
        }
        return DeviceLinkOptions(
            title = "Приставка к телевизору",
            hint = "К телевизору можно привязать одну приставку. Привязанная приставка не показывается отдельной карточкой, а в пульте появляется переключатель «Телевизор / Приставка».",
            noneLabel = "Без приставки",
            candidates = candidates,
            selectedKey = device.childKey,
            linkAsParent = true
        )
    }
    val isChildCandidate = device.tvProtocol == "androidtv" || device.type == "console"
    if (isChildCandidate) {
        val parents = allDevices.filter { other ->
            other.tvProtocol == "webos" && other.id != device.id
        }
        if (parents.isEmpty()) return null
        return DeviceLinkOptions(
            title = "Единый телевизор",
            hint = "Привяжите приставку к телевизору (например, LG): в списке останется одна карточка телевизора, а пульт сможет переключаться между ТВ и приставкой. Если у телевизора уже была приставка, она заменится.",
            noneLabel = "Отдельно",
            candidates = parents,
            selectedKey = device.parentKey,
            linkAsParent = false
        )
    }
    return null
}

private fun applyDeviceLinkChange(
    device: DeviceDto,
    linkOptions: DeviceLinkOptions?,
    linkKey: String?,
    vm: HubViewModel
) {
    if (linkOptions == null) return
    val deviceKey = device.metaKey ?: device.id
    val previous = linkOptions.selectedKey
    if (linkKey == null) {
        if (previous != null) {
            if (linkOptions.linkAsParent) vm.unlinkDevice(previous) else vm.unlinkDevice(deviceKey)
        }
    } else if (linkKey != previous) {
        if (linkOptions.linkAsParent) vm.linkDevices(deviceKey, linkKey)
        else vm.linkDevices(linkKey, deviceKey)
    }
}

private fun deviceIcon(type: String): ImageVector = when (type) {
    "computer" -> Icons.Rounded.Computer
    "phone" -> Icons.Rounded.Smartphone
    "tv" -> Icons.Rounded.Tv
    "router" -> Icons.Rounded.Router
    "console" -> Icons.Rounded.SportsEsports
    "iot" -> Icons.Rounded.Lightbulb
    else -> Icons.Rounded.DevicesOther
}

@Composable
private fun sectionColors(kind: DeviceSectionKind): SectionColors = when (kind) {
    DeviceSectionKind.COMPUTERS -> SectionColors(
        MaterialTheme.colorScheme.primary,
        MaterialTheme.colorScheme.primaryContainer,
        MaterialTheme.colorScheme.onPrimaryContainer
    )
    DeviceSectionKind.TV -> SectionColors(
        MaterialTheme.colorScheme.tertiary,
        MaterialTheme.colorScheme.tertiaryContainer,
        MaterialTheme.colorScheme.onTertiaryContainer
    )
    DeviceSectionKind.ROUTERS -> SectionColors(
        MaterialTheme.colorScheme.secondary,
        MaterialTheme.colorScheme.secondaryContainer,
        MaterialTheme.colorScheme.onSecondaryContainer
    )
    DeviceSectionKind.PHONES -> SectionColors(
        MaterialTheme.colorScheme.primary,
        MaterialTheme.colorScheme.primaryContainer,
        MaterialTheme.colorScheme.onPrimaryContainer
    )
    DeviceSectionKind.OTHER -> SectionColors(
        MaterialTheme.colorScheme.onSurfaceVariant,
        MaterialTheme.colorScheme.surfaceContainerHighest,
        MaterialTheme.colorScheme.onSurfaceVariant
    )
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
private fun DeviceGroupHeader(section: DeviceSection) {
    val colors = sectionColors(section.kind)
    Row(
        modifier = Modifier.fillMaxWidth().padding(start = 4.dp, end = 4.dp, top = 10.dp, bottom = 2.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Box(
            modifier = Modifier
                .size(36.dp)
                .clip(MaterialShapes.Cookie9Sided.toShape())
                .background(colors.container),
            contentAlignment = Alignment.Center
        ) {
            Icon(
                imageVector = section.icon,
                contentDescription = null,
                tint = colors.onContainer,
                modifier = Modifier.size(19.dp)
            )
        }
        Spacer(Modifier.width(10.dp))
        Column(Modifier.weight(1f)) {
            Text(section.title, style = MaterialTheme.typography.titleMediumEmphasized)
            Text(
                text = section.subtitle,
                style = MaterialTheme.typography.labelSmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
        Surface(shape = CircleShape, color = MaterialTheme.colorScheme.surfaceContainerHighest) {
            Text(
                text = section.devices.size.toString(),
                style = MaterialTheme.typography.labelMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.padding(horizontal = 10.dp, vertical = 4.dp)
            )
        }
    }
}

@Composable
private fun OnlineBadge(online: Boolean) {
    val color = if (online) OnlineGreen else OfflineGray
    Surface(
        shape = CircleShape,
        color = color.copy(alpha = 0.14f),
        contentColor = color
    ) {
        Row(
            modifier = Modifier.padding(horizontal = 8.dp, vertical = 3.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(Modifier.size(6.dp).clip(CircleShape).background(color))
            Spacer(Modifier.width(5.dp))
            Text(if (online) "в сети" else "офлайн", style = MaterialTheme.typography.labelSmall)
        }
    }
}

@Composable
private fun InfoPill(icon: ImageVector?, text: String) {
    Surface(
        shape = CircleShape,
        color = MaterialTheme.colorScheme.surfaceContainerHighest,
        contentColor = MaterialTheme.colorScheme.onSurfaceVariant
    ) {
        Row(
            modifier = Modifier.padding(horizontal = 9.dp, vertical = 5.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            if (icon != null) {
                Icon(icon, contentDescription = null, modifier = Modifier.size(14.dp))
                Spacer(Modifier.width(5.dp))
            }
            Text(
                text = text,
                style = MaterialTheme.typography.labelSmall,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.widthIn(max = 210.dp)
            )
        }
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class, ExperimentalLayoutApi::class)
@Composable
private fun LinkedTvSwitcher(
    parentName: String,
    childName: String,
    childActive: Boolean,
    onSelectParent: () -> Unit,
    onSelectChild: () -> Unit
) {
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = MaterialTheme.shapes.extraLarge,
        color = MaterialTheme.colorScheme.surfaceContainerLow
    ) {
        Column(Modifier.padding(12.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(
                    imageVector = Icons.Rounded.Tv,
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.tertiary,
                    modifier = Modifier.size(18.dp)
                )
                Spacer(Modifier.width(6.dp))
                Text(
                    text = "Один телевизор",
                    style = MaterialTheme.typography.labelLarge,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                Spacer(Modifier.weight(1f))
                Text(
                    text = if (childActive) childName else parentName,
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.widthIn(max = 190.dp)
                )
            }
            Spacer(Modifier.height(8.dp))
            SingleChoiceSegmentedButtonRow(Modifier.fillMaxWidth()) {
                SegmentedButton(
                    selected = !childActive,
                    onClick = onSelectParent,
                    shape = SegmentedButtonDefaults.itemShape(index = 0, count = 2),
                    label = { Text("Телевизор") }
                )
                SegmentedButton(
                    selected = childActive,
                    onClick = onSelectChild,
                    shape = SegmentedButtonDefaults.itemShape(index = 1, count = 2),
                    label = { Text("Приставка") }
                )
            }
        }
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class, ExperimentalLayoutApi::class)
@Composable
private fun DeviceCard(
    device: DeviceDto,
    linkedChild: DeviceDto? = null,
    hubOffline: Boolean,
    onClick: () -> Unit,
    onEdit: () -> Unit
) {
    val pc = device.pc
    val online = device.online && !hubOffline
    val isPc = pc != null || device.pcId != null
    val canOpen = isPc || device.tvProtocol == "webos" || canOpenTv(device)
    val colors = sectionColors(sectionKindOf(device))
    val accessPoint = formatAccessPoint(device) ?: pc?.ssid?.takeIf { it.isNotBlank() }

    Card(
        modifier = Modifier.fillMaxWidth().clickable(onClick = onClick),
        shape = MaterialTheme.shapes.extraLarge,
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLow)
    ) {
        Row(
            modifier = Modifier.padding(start = 14.dp, top = 14.dp, bottom = 14.dp, end = 4.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(
                modifier = Modifier
                    .size(54.dp)
                    .clip(deviceIconShape(device.type))
                    .background(colors.container),
                contentAlignment = Alignment.Center
            ) {
                Icon(
                    imageVector = deviceIcon(device.type),
                    contentDescription = null,
                    tint = colors.onContainer,
                    modifier = Modifier.size(26.dp)
                )
            }
            Spacer(Modifier.width(12.dp))
            Column(Modifier.weight(1f)) {
                Text(
                    text = device.name,
                    style = MaterialTheme.typography.titleMediumEmphasized,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis
                )
                Spacer(Modifier.height(2.dp))
                val subtitle = buildList {
                    add(typeLabel(device.type))
                    device.vendor?.takeIf { it.isNotBlank() }?.let { vendor ->
                        add(if (vendor.length > 26) vendor.take(24) + "…" else vendor)
                    }
                }.joinToString(" · ")
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        text = subtitle,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                        modifier = Modifier.weight(1f)
                    )
                    Spacer(Modifier.width(6.dp))
                    OnlineBadge(online)
                }
                Spacer(Modifier.height(8.dp))
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    device.ip?.takeIf { it.isNotBlank() }?.let { ip ->
                        InfoPill(icon = null, text = ip)
                    }
                    if (!accessPoint.isNullOrBlank()) {
                        InfoPill(icon = Icons.Rounded.Wifi, text = accessPoint)
                    } else {
                        InfoPill(icon = Icons.Rounded.Wifi, text = "Точка доступа: —")
                    }
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { label ->
                        InfoPill(
                            icon = if (device.connection == "wired") Icons.Rounded.Lan else Icons.Rounded.Wifi,
                            text = label
                        )
                    }
                    linkedChild?.let { child ->
                        InfoPill(
                            icon = Icons.Rounded.SportsEsports,
                            text = "Приставка: ${child.name}"
                        )
                    }
                }
            }
            IconButton(onClick = onEdit, modifier = Modifier.size(40.dp)) {
                Icon(
                    imageVector = Icons.Rounded.Edit,
                    contentDescription = "Изменить устройство",
                    tint = colors.accent,
                    modifier = Modifier.size(20.dp)
                )
            }
            if (canOpen) {
                Icon(
                    imageVector = Icons.Rounded.ChevronRight,
                    contentDescription = if (isPc) "Открыть управление ПК" else "Открыть пульт",
                    tint = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
private fun deviceIconShape(type: String) = when (type) {
    "computer" -> MaterialShapes.Cookie9Sided.toShape()
    "phone" -> MaterialShapes.Circle.toShape()
    "tv" -> MaterialShapes.Cookie4Sided.toShape()
    "router" -> MaterialShapes.Gem.toShape()
    "console" -> MaterialShapes.Cookie6Sided.toShape()
    "iot" -> MaterialShapes.Sunny.toShape()
    else -> MaterialShapes.Cookie7Sided.toShape()
}

private val CATEGORY_OPTIONS = listOf(
    "computer" to "Компьютер",
    "phone" to "Телефон",
    "tv" to "Телевизор",
    "router" to "Роутер/сеть",
    "console" to "Приставка",
    "iot" to "IoT",
    "other" to "Другое"
)

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun EditDeviceDialog(
    device: DeviceDto,
    linkOptions: DeviceLinkOptions? = null,
    onDismiss: () -> Unit,
    onSave: (name: String, category: String?, known: Boolean, linkKey: String?) -> Unit
) {
    var name by remember(device.metaKey, device.id) { mutableStateOf(device.customName.orEmpty()) }
    var category by remember(device.metaKey, device.id) {
        mutableStateOf(CATEGORY_OPTIONS.firstOrNull { it.first == device.type }?.first)
    }
    var linkKey by remember(device.metaKey, device.id, linkOptions?.selectedKey) {
        mutableStateOf(linkOptions?.selectedKey)
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(if (device.known) "Изменить устройство" else "Сделать устройство известным") },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                Text(
                    text = "Автоопределение: ${device.autoName ?: device.name} · ${typeLabel(device.autoType ?: device.type)}",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                Spacer(Modifier.height(10.dp))

                OutlinedTextField(
                    value = name,
                    onValueChange = { name = it.take(64) },
                    label = { Text("Название") },
                    placeholder = { Text(device.autoName ?: device.name) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(Modifier.height(12.dp))
                Text("Категория", style = MaterialTheme.typography.titleSmall)
                Spacer(Modifier.height(6.dp))

                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalArrangement = Arrangement.spacedBy(0.dp)
                ) {
                    CATEGORY_OPTIONS.forEach { (value, label) ->
                        FilterChip(
                            selected = category == value,
                            onClick = { category = value },
                            label = { Text(label) }
                        )
                    }
                }

                if (linkOptions != null && linkOptions.candidates.isNotEmpty()) {
                    Spacer(Modifier.height(12.dp))
                    Text(linkOptions.title, style = MaterialTheme.typography.titleSmall)
                    Spacer(Modifier.height(4.dp))
                    Text(
                        text = linkOptions.hint,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(6.dp))
                    FlowRow(
                        horizontalArrangement = Arrangement.spacedBy(6.dp),
                        verticalArrangement = Arrangement.spacedBy(0.dp)
                    ) {
                        FilterChip(
                            selected = linkKey == null,
                            onClick = { linkKey = null },
                            label = { Text(linkOptions.noneLabel) }
                        )
                        linkOptions.candidates.forEach { candidate ->
                            val candidateKey = candidate.metaKey ?: candidate.id
                            val label = buildString {
                                append(candidate.name)
                                candidate.ip?.takeIf { it.isNotBlank() }?.let { ip ->
                                    append(" · ")
                                    append(ip)
                                }
                            }
                            FilterChip(
                                selected = linkKey == candidateKey,
                                onClick = { linkKey = candidateKey },
                                modifier = Modifier.widthIn(max = 280.dp),
                                label = {
                                    Text(label, maxLines = 1, overflow = TextOverflow.Ellipsis)
                                }
                            )
                        }
                    }
                }

                val details = listOfNotNull(
                    device.ip?.takeIf { it.isNotBlank() },
                    device.mac?.takeIf { it.isNotBlank() }
                ).joinToString(" · ")
                if (details.isNotBlank()) {
                    Spacer(Modifier.height(8.dp))
                    Text(
                        text = details,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
                if (device.known) {
                    Spacer(Modifier.height(8.dp))
                    TextButton(
                        onClick = { onSave("", null, false, linkKey) },
                        contentPadding = PaddingValues(0.dp)
                    ) {
                        Text("Сделать неизвестным", color = MaterialTheme.colorScheme.error)
                    }
                }
            }
        },
        confirmButton = {
            TextButton(
                onClick = { onSave(name.trim(), category, true, linkKey) },
                enabled = category != null
            ) {
                Text(if (device.known) "Сохранить" else "Сделать известным")
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) { Text("Отмена") }
        }
    )
}

@OptIn(ExperimentalMaterial3Api::class, ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun PcScreen(state: HubUiState, device: DeviceDto, vm: HubViewModel) {
    val pc = device.pc
    val online = device.online && !state.offline
    val busy = state.busy
    val canControl = online && !busy
    val mac = pc?.mac ?: device.mac
    val accessPoint = formatAccessPoint(device) ?: pc?.ssid?.takeIf { it.isNotBlank() }
    val audioAvailable = pc?.volume != null
    var confirmAction by remember { mutableStateOf<String?>(null) }
    var editDevice by remember { mutableStateOf(false) }
    var sliderVolume by remember(pc?.volume) {
        mutableStateOf(((pc?.volume ?: 0.0).toFloat()).coerceIn(0f, 100f))
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Text(
                        text = device.name.ifBlank { pc?.name ?: "Компьютер" },
                        style = MaterialTheme.typography.titleLargeEmphasized,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                },
                navigationIcon = {
                    IconButton(onClick = vm::closePc) {
                        Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Назад")
                    }
                },
                actions = {
                    IconButton(onClick = { editDevice = true }) {
                        Icon(Icons.Rounded.Edit, contentDescription = "Изменить устройство")
                    }
                }
            )
        }
    ) { padding ->
        LazyColumn(
            modifier = Modifier.padding(padding).fillMaxSize(),
            contentPadding = PaddingValues(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            if (state.offline) {
                item {
                    OfflineBanner("Хаб недоступен. Доступно только включение ПК через Wake-on-LAN: пакет отправляется с телефона напрямую.")
                }
            }

            item {
                SectionCard("Компьютер") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(
                            Modifier
                                .size(10.dp)
                                .clip(CircleShape)
                                .background(if (online) OnlineGreen else OfflineGray)
                        )
                        Spacer(Modifier.width(8.dp))
                        Text(
                            text = if (online) "В сети, агент подключён" else "Не в сети или агент не запущен",
                            style = MaterialTheme.typography.bodyMedium,
                            fontWeight = FontWeight.Medium
                        )
                    }
                    Spacer(Modifier.height(10.dp))
                    InfoRow("IP-адрес", pc?.ip ?: device.ip ?: "—")
                    InfoRow("MAC-адрес", mac ?: "—")
                    InfoRow("Точка доступа", accessPoint?.takeIf { it.isNotBlank() } ?: "—")
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { InfoRow("Подключение", it) }
                    val windowsName = pc?.name
                    if (!windowsName.isNullOrBlank() && windowsName != device.name) {
                        InfoRow("Имя Windows", windowsName)
                    }
                    InfoRow("Система", pc?.os ?: "—")
                }
            }

            item {
                SectionCard("Экран") {
                    val monitors = pc?.monitors.orEmpty()
                    val monitorsText = if (monitors.isEmpty()) {
                        if (online) "Мониторы не определены" else "ПК не в сети — список мониторов недоступен"
                    } else {
                        "Мониторов: ${monitors.size} · " + monitors.joinToString(", ") { "${it.width}×${it.height}" }
                    }
                    Text(
                        text = monitorsText,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(8.dp))
                    Button(
                        onClick = vm::openPreview,
                        enabled = canControl,
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text("Открыть превью экрана")
                    }
                    Spacer(Modifier.height(4.dp))
                    Text(
                        text = "Живое превью (около 1 кадра в секунду) без записи. Для нескольких мониторов можно выбрать отдельный экран или показать все сразу.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }

            item {
                SectionCard("Питание") {
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = vm::wakeSelected,
                            enabled = !busy && !mac.isNullOrBlank(),
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Включить (WoL)")
                        }
                        OutlinedButton(
                            onClick = { vm.sendCommand("sleep") },
                            enabled = canControl,
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Сон")
                        }
                    }
                    Spacer(Modifier.height(8.dp))
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedButton(
                            onClick = { confirmAction = "restart" },
                            enabled = canControl,
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Перезагрузка")
                        }
                        OutlinedButton(
                            onClick = { confirmAction = "shutdown" },
                            enabled = canControl,
                            colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error),
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Выключить")
                        }
                    }
                    Spacer(Modifier.height(8.dp))
                    OutlinedButton(
                        onClick = { vm.sendCommand("lock") },
                        enabled = canControl,
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text("Заблокировать Windows")
                    }
                    if (!online) {
                        Spacer(Modifier.height(8.dp))
                        Text(
                            text = "ПК не в сети: управление громкостью, мониторами и приложениями недоступно. " +
                                "Кнопка Wake-on-LAN работает, если известен MAC-адрес.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }
            }

            item {
                SectionCard("Звук") {
                    val muted = pc?.muted == true
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(
                            text = "${sliderVolume.roundToInt()}%",
                            style = MaterialTheme.typography.titleMedium,
                            modifier = Modifier.width(52.dp)
                        )
                        Slider(
                            value = sliderVolume,
                            onValueChange = { sliderVolume = it },
                            onValueChangeFinished = {
                                vm.sendCommand("volume", mapOf("level" to sliderVolume.roundToInt()))
                            },
                            valueRange = 0f..100f,
                            enabled = canControl && audioAvailable,
                            modifier = Modifier.weight(1f)
                        )
                    }
                    OutlinedButton(
                        onClick = { vm.sendCommand("mute", mapOf("muted" to !muted)) },
                        enabled = canControl && audioAvailable,
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text(if (muted) "Включить звук" else "Выключить звук")
                    }
                    if (!audioAvailable) {
                        Spacer(Modifier.height(6.dp))
                        Text(
                            text = "Звуковое устройство не найдено или ПК не в сети.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }
            }

            item {
                SectionCard("Мониторы") {
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedButton(
                            onClick = { vm.sendCommand("displayOff") },
                            enabled = canControl,
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Выключить экран")
                        }
                        OutlinedButton(
                            onClick = { vm.sendCommand("displayOn") },
                            enabled = canControl,
                            modifier = Modifier.weight(1f)
                        ) {
                            Text("Включить экран")
                        }
                    }
                    Spacer(Modifier.height(6.dp))
                    Text(
                        text = "Выключение экрана работает на всех ПК. Включение и управление мониторами зависит от поддержки DDC/CI.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }

            item {
                SectionCard("Приложения") {
                    val apps = pc?.apps.orEmpty()
                    if (apps.isEmpty()) {
                        Text(
                            text = if (online) {
                                "Приложения не настроены. Добавьте их в agent.json на ПК и перезапустите агента."
                            } else {
                                "Список приложений появится, когда ПК будет в сети."
                            },
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    } else {
                        apps.forEach { app ->
                            Row(
                                modifier = Modifier.fillMaxWidth().padding(vertical = 2.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Column(Modifier.weight(1f)) {
                                    Text(app.name, style = MaterialTheme.typography.bodyLarge)
                                    Text(
                                        text = if (app.running) "запущено" else "не запущено",
                                        style = MaterialTheme.typography.bodySmall,
                                        color = if (app.running) OnlineGreen else MaterialTheme.colorScheme.onSurfaceVariant
                                    )
                                }
                                TextButton(
                                    onClick = { vm.sendCommand("launch", mapOf("appId" to app.id)) },
                                    enabled = canControl
                                ) {
                                    Text("Открыть")
                                }
                                TextButton(
                                    onClick = { vm.sendCommand("close", mapOf("appId" to app.id)) },
                                    enabled = canControl && app.running
                                ) {
                                    Text("Закрыть")
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    confirmAction?.let { action ->
        val isShutdown = action == "shutdown"
        AlertDialog(
            onDismissRequest = { confirmAction = null },
            title = { Text(if (isShutdown) "Выключить компьютер?" else "Перезагрузить компьютер?") },
            text = {
                Text(
                    if (isShutdown) {
                        "Все приложения будут закрыты, несохранённые данные могут быть потеряны. Хаб на этом ПК тоже остановится; " +
                            "включить ПК можно будет кнопкой Wake-on-LAN из приложения."
                    } else {
                        "Все приложения будут закрыты, несохранённые данные могут быть потеряны."
                    }
                )
            },
            confirmButton = {
                TextButton(onClick = {
                    confirmAction = null
                    vm.sendCommand(action)
                }) {
                    Text(if (isShutdown) "Выключить" else "Перезагрузить")
                }
            },
            dismissButton = {
                TextButton(onClick = { confirmAction = null }) { Text("Отмена") }
            }
        )
    }

    if (editDevice) {
        val linkOptions = deviceLinkOptions(device, state.devices)
        EditDeviceDialog(
            device = device,
            linkOptions = linkOptions,
            onDismiss = { editDevice = false },
            onSave = { name, category, known, linkKey ->
                editDevice = false
                vm.saveDeviceMetadata(device, name, category, known)
                if (known) applyDeviceLinkChange(device, linkOptions, linkKey, vm)
            }
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class, ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun ScreenPreviewScreen(state: HubUiState, device: DeviceDto, vm: HubViewModel) {
    val pc = device.pc
    val lifecycleOwner = LocalLifecycleOwner.current
    val monitors = pc?.monitors.orEmpty()

    LaunchedEffect(lifecycleOwner, device.pcId) {
        lifecycleOwner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            vm.pollPreviewWhileActive()
        }
    }

    val frame = state.previewFrame
    val bitmap by produceState<ImageBitmap?>(initialValue = null, key1 = frame?.imageBase64) {
        value = if (frame == null) null else withContext(Dispatchers.Default) {
            try {
                val bytes = Base64.decode(frame.imageBase64, Base64.DEFAULT)
                BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
            } catch (_: Exception) {
                null
            }
        }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Column {
                        Text("Экран", style = MaterialTheme.typography.titleLargeEmphasized)
                        Text(
                            text = device.name,
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }
                },
                navigationIcon = {
                    IconButton(onClick = vm::closePreview) {
                        Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Назад")
                    }
                }
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            if (state.offline) {
                OfflineBanner("Хаб недоступен — превью временно недоступно.")
            }

            Row(
                modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                FilterChip(
                    selected = state.previewMonitor == -1,
                    onClick = { vm.setPreviewMonitor(-1) },
                    label = { Text(if (monitors.size > 1) "Все экраны" else "Экран") }
                )
                monitors.sortedBy { it.index }.forEach { monitor ->
                    FilterChip(
                        selected = state.previewMonitor == monitor.index,
                        onClick = { vm.setPreviewMonitor(monitor.index) },
                        label = {
                            Text(
                                "Экран ${monitor.index + 1}${if (monitor.primary) " (осн.)" else ""} · ${monitor.width}×${monitor.height}"
                            )
                        }
                    )
                }
            }

            Card(Modifier.fillMaxWidth()) {
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .heightIn(min = 220.dp, max = 560.dp)
                        .background(Color.Black),
                    contentAlignment = Alignment.Center
                ) {
                    val image = bitmap
                    if (image != null) {
                        Image(
                            bitmap = image,
                            contentDescription = "Экран ${device.name}",
                            modifier = Modifier.fillMaxWidth().heightIn(max = 560.dp),
                            contentScale = ContentScale.Fit
                        )
                    } else {
                        Column(
                            modifier = Modifier.padding(32.dp),
                            horizontalAlignment = Alignment.CenterHorizontally
                        ) {
                            if (state.previewLoading) {
                                LoadingIndicator(
                                    color = Color.White,
                                    modifier = Modifier.size(32.dp)
                                )
                            } else {
                                Text("🖥", fontSize = 36.sp)
                            }
                            Spacer(Modifier.height(8.dp))
                            Text(
                                text = state.previewError ?: "Получаем кадр экрана…",
                                color = Color.White.copy(alpha = 0.85f),
                                style = MaterialTheme.typography.bodySmall,
                                textAlign = TextAlign.Center
                            )
                        }
                    }
                }
            }

            val info = buildString {
                frame?.let { append("Кадр ${it.width}×${it.height} из ${it.sourceWidth}×${it.sourceHeight}") }
                if (state.previewLoading) {
                    if (isNotEmpty()) append(" · ")
                    append("обновление…")
                } else if (frame != null) {
                    if (isNotEmpty()) append(" · ")
                    append("автообновление ~1 кадр/с")
                }
            }
            if (info.isNotEmpty()) {
                Text(info, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
            if (bitmap != null) {
                state.previewError?.let { error ->
                    Text(error, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
            }

            Text(
                text = "Превью обновляется, пока открыт этот экран; кадры не записываются. " +
                    "Экран блокировки Windows и запросы UAC могут отображаться чёрными.",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class, ExperimentalMaterial3ExpressiveApi::class)
@Composable
fun TvScreen(state: HubUiState, device: DeviceDto, vm: HubViewModel) {
    val lifecycleOwner = LocalLifecycleOwner.current
    val status = state.tvStatus
    val connected = status?.connected == true
    val deviceKey = device.metaKey ?: device.id
    val linkedParent = state.devices.firstOrNull { it.childKey == deviceKey || it.childKey == device.id }
    var editDevice by remember { mutableStateOf(false) }
    var confirmUnpair by remember { mutableStateOf(false) }

    LaunchedEffect(lifecycleOwner, state.selectedTvKey) {
        lifecycleOwner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            vm.pollTvWhileActive()
        }
    }

    Scaffold(
        topBar = {
            Column {
                TopAppBar(
                    title = {
                        Column {
                            Text("Телевизор", style = MaterialTheme.typography.titleLargeEmphasized)
                            Text(
                                text = device.name,
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis
                            )
                        }
                    },
                    navigationIcon = {
                        IconButton(onClick = vm::closeTv) {
                            Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Назад")
                        }
                    },
                    actions = {
                        IconButton(onClick = { editDevice = true }) {
                            Icon(Icons.Rounded.Edit, contentDescription = "Изменить устройство")
                        }
                    }
                )
                if (linkedParent != null) {
                    Box(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 2.dp)) {
                        LinkedTvSwitcher(
                            parentName = linkedParent.name,
                            childName = device.name,
                            childActive = true,
                            onSelectParent = { vm.openLg(linkedParent) },
                            onSelectChild = {}
                        )
                    }
                }
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            state.tvStatusError?.let { error ->
                OfflineBanner(error)
            }
            state.tvActionError?.takeIf { it.isNotBlank() }?.let { error ->
                Surface(
                    color = MaterialTheme.colorScheme.errorContainer,
                    contentColor = MaterialTheme.colorScheme.onErrorContainer,
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text(
                        text = error,
                        modifier = Modifier.padding(horizontal = 14.dp, vertical = 10.dp),
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            }

            if (status == null) {
                SectionCard("Пульт Android TV") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        LoadingIndicator(Modifier.size(26.dp), color = MaterialTheme.colorScheme.primary)
                        Spacer(Modifier.width(10.dp))
                        Text("Подключаемся к ТВ…", style = MaterialTheme.typography.bodyMedium)
                    }
                    Spacer(Modifier.height(6.dp))
                    Text(
                        text = "Если ТВ выключен или недоступен, проверьте питание и сеть.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            } else if (!status.paired) {
                var code by rememberSaveable(state.selectedTvKey) { mutableStateOf("") }
                SectionCard("Сопряжение с ТВ") {
                    Text(
                        text = "Нажмите «Сопрячь с ТВ» — на телевизоре появится окно с 6-символьным кодом (цифры 0–9 и буквы A–F). Телевизор может включиться. Введите код ниже.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(10.dp))
                    if (!state.tvPairing) {
                        Button(
                            onClick = vm::startTvPairing,
                            enabled = !state.tvBusy,
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            Text(if (state.tvBusy) "Запуск…" else "Сопрячь с ТВ")
                        }
                    } else {
                        OutlinedTextField(
                            value = code,
                            onValueChange = { value ->
                                code = value.uppercase().filter { it in "0123456789ABCDEF" }.take(6)
                            },
                            label = { Text("Код с экрана ТВ") },
                            placeholder = { Text("Например, A1B2C3") },
                            singleLine = true,
                            enabled = !state.tvBusy,
                            modifier = Modifier.fillMaxWidth()
                        )
                        Spacer(Modifier.height(10.dp))
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            Button(
                                onClick = { vm.finishTvPairing(code) },
                                enabled = code.length == 6 && !state.tvBusy,
                                modifier = Modifier.weight(1f)
                            ) {
                                Text(if (state.tvBusy) "Проверка…" else "Подтвердить")
                            }
                            OutlinedButton(
                                onClick = vm::startTvPairing,
                                enabled = !state.tvBusy,
                                modifier = Modifier.weight(1f)
                            ) {
                                Text("Новый код")
                            }
                        }
                    }
                    status.error?.takeIf { it.isNotBlank() }?.let { error ->
                        Spacer(Modifier.height(8.dp))
                        Text(error, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                    }
                }
                SectionCard("Устройство") {
                    InfoRow("IP-адрес", status.host ?: device.ip ?: "—")
                    InfoRow("MAC-адрес", device.mac ?: "—")
                    InfoRow("Точка доступа", formatAccessPoint(device) ?: "—")
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { InfoRow("Подключение", it) }
                    InfoRow("Автоопределение", device.autoName ?: device.name)
                }
            } else {
                SectionCard("Состояние") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(
                            Modifier
                                .size(10.dp)
                                .clip(CircleShape)
                                .background(if (connected) OnlineGreen else OfflineGray)
                        )
                        Spacer(Modifier.width(8.dp))
                        Text(
                            text = if (connected) "Пульт подключён" else "Нет связи с ТВ",
                            style = MaterialTheme.typography.bodyMedium,
                            fontWeight = FontWeight.Medium
                        )
                    }
                    Spacer(Modifier.height(8.dp))
                    val onText = when (status.isOn) {
                        true -> "включён"
                        false -> "выключен или в ожидании"
                        null -> "—"
                    }
                    InfoRow("Питание", onText)
                    val volume = status.volume
                    val volumeText = if (volume == null || volume.max <= 0) {
                        // Некоторые приставки (в т.ч. ZALA) не сообщают уровень громкости.
                        "—"
                    } else {
                        "${volume.level} из ${volume.max}" + if (volume.muted) " (без звука)" else ""
                    }
                    InfoRow("Громкость", volumeText)
                    InfoRow("Приложение", tvAppLabel(status.currentApp))
                    val info = status.device
                    if (info != null) {
                        val model = listOfNotNull(info.manufacturer, info.model)
                            .filter { it.isNotBlank() }
                            .joinToString(" ")
                        if (model.isNotBlank()) InfoRow("Модель", model)
                    }
                    InfoRow("Адрес", status.host ?: device.ip ?: "—")
                    formatAccessPoint(device)?.let { InfoRow("Точка доступа", it) }
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { InfoRow("Подключение", it) }
                    if (!connected) {
                        Spacer(Modifier.height(6.dp))
                        Text(
                            text = "Команды недоступны, пока нет связи. Проверьте, что ТВ включён и в той же сети; при необходимости сбросьте сопряжение ниже.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }

                SectionCard("Пульт") {
                    Column(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(4.dp)
                    ) {
                        Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                            RemoteIconButton(
                                icon = Icons.Rounded.KeyboardArrowUp,
                                contentDescription = "Вверх",
                                enabled = connected,
                                onClick = { vm.sendTvKey("DPAD_UP") },
                                size = 64.dp,
                                iconSize = 36.dp
                            )
                        }
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.AutoMirrored.Rounded.KeyboardArrowLeft,
                                    contentDescription = "Влево",
                                    enabled = connected,
                                    onClick = { vm.sendTvKey("DPAD_LEFT") },
                                    size = 64.dp,
                                    iconSize = 36.dp
                                )
                            }
                            Box(Modifier.size(88.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.Rounded.Check,
                                    contentDescription = "OK",
                                    enabled = connected,
                                    onClick = { vm.sendTvKey("DPAD_CENTER") },
                                    size = 84.dp,
                                    iconSize = 38.dp,
                                    style = RemoteButtonStyle.Primary
                                )
                            }
                            Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                                    contentDescription = "Вправо",
                                    enabled = connected,
                                    onClick = { vm.sendTvKey("DPAD_RIGHT") },
                                    size = 64.dp,
                                    iconSize = 36.dp
                                )
                            }
                        }
                        Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                            RemoteIconButton(
                                icon = Icons.Rounded.KeyboardArrowDown,
                                contentDescription = "Вниз",
                                enabled = connected,
                                onClick = { vm.sendTvKey("DPAD_DOWN") },
                                size = 64.dp,
                                iconSize = 36.dp
                            )
                        }

                        Spacer(Modifier.height(6.dp))
                        Row(
                            horizontalArrangement = Arrangement.spacedBy(14.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            RemoteIconButton(
                                icon = Icons.AutoMirrored.Rounded.ArrowBack,
                                contentDescription = "Назад",
                                enabled = connected,
                                onClick = { vm.sendTvKey("BACK") },
                                size = 60.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.Home,
                                contentDescription = "Домой",
                                enabled = connected,
                                onClick = { vm.sendTvKey("HOME") },
                                size = 60.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.PowerSettingsNew,
                                contentDescription = "Питание",
                                enabled = connected,
                                onClick = { vm.sendTvKey("POWER") },
                                size = 60.dp,
                                style = RemoteButtonStyle.Danger
                            )
                        }
                        Spacer(Modifier.height(2.dp))
                        Row(
                            horizontalArrangement = Arrangement.spacedBy(14.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            RemoteIconButton(
                                icon = Icons.Rounded.Menu,
                                contentDescription = "Меню",
                                enabled = connected,
                                onClick = { vm.sendTvKey("MENU") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.Info,
                                contentDescription = "Инфо",
                                enabled = connected,
                                onClick = { vm.sendTvKey("INFO") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.Settings,
                                contentDescription = "Настройки",
                                enabled = connected,
                                onClick = { vm.sendTvKey("SETTINGS") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                        }
                    }
                }

                SectionCard("Громкость") {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(18.dp, Alignment.CenterHorizontally),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeDown,
                            contentDescription = "Тише",
                            enabled = connected,
                            onClick = { vm.sendTvKey("VOLUME_DOWN") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeOff,
                            contentDescription = "Без звука",
                            enabled = connected,
                            onClick = { vm.sendTvKey("MUTE") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeUp,
                            contentDescription = "Громче",
                            enabled = connected,
                            onClick = { vm.sendTvKey("VOLUME_UP") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                    }
                }

                SectionCard("Медиа и приложения") {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(18.dp, Alignment.CenterHorizontally),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        RemoteIconButton(
                            icon = Icons.Rounded.SkipPrevious,
                            contentDescription = "Предыдущий трек",
                            enabled = connected,
                            onClick = { vm.sendTvKey("MEDIA_PREVIOUS") },
                            size = 60.dp,
                            iconSize = 30.dp
                        )
                        RemoteIconButton(
                            icon = Icons.Rounded.PlayArrow,
                            contentDescription = "Воспроизведение или пауза",
                            enabled = connected,
                            onClick = { vm.sendTvKey("MEDIA_PLAY_PAUSE") },
                            size = 68.dp,
                            iconSize = 36.dp,
                            style = RemoteButtonStyle.Primary
                        )
                        RemoteIconButton(
                            icon = Icons.Rounded.SkipNext,
                            contentDescription = "Следующий трек",
                            enabled = connected,
                            onClick = { vm.sendTvKey("MEDIA_NEXT") },
                            size = 60.dp,
                            iconSize = 30.dp
                        )
                    }
                    Spacer(Modifier.height(10.dp))
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(18.dp, Alignment.CenterHorizontally),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        BrandIconButton(
                            contentDescription = "Запустить YouTube",
                            enabled = connected,
                            onClick = { vm.sendTvLaunch("https://www.youtube.com") }
                        ) { YouTubeGlyph(Modifier.size(32.dp)) }
                        BrandIconButton(
                            contentDescription = "Запустить Netflix",
                            enabled = connected,
                            onClick = { vm.sendTvLaunch("netflix://") }
                        ) { NetflixGlyph(Modifier.size(30.dp)) }
                    }
                    Spacer(Modifier.height(4.dp))
                    Text(
                        text = "Значки приложений запускают YouTube и Netflix по deep-link; конкретные приложения зависят от установленных на приставке.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }

                SectionCard("Сопряжение") {
                    Text(
                        text = "Если пульт перестал работать после сброса ТВ, сбросьте пару и сопрягитесь заново.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(8.dp))
                    OutlinedButton(
                        onClick = { confirmUnpair = true },
                        enabled = !state.tvBusy,
                        colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error),
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text("Сбросить сопряжение")
                    }
                }
            }
        }
    }

    if (confirmUnpair) {
        AlertDialog(
            onDismissRequest = { confirmUnpair = false },
            title = { Text("Сбросить сопряжение с ТВ?") },
            text = { Text("Сертификат пульта будет удалён. Для управления ТВ потребуется заново ввести код с экрана телевизора.") },
            confirmButton = {
                TextButton(onClick = {
                    confirmUnpair = false
                    vm.unpairTv()
                }) { Text("Сбросить") }
            },
            dismissButton = {
                TextButton(onClick = { confirmUnpair = false }) { Text("Отмена") }
            }
        )
    }

    if (editDevice) {
        val linkOptions = deviceLinkOptions(device, state.devices)
        EditDeviceDialog(
            device = device,
            linkOptions = linkOptions,
            onDismiss = { editDevice = false },
            onSave = { name, category, known, linkKey ->
                editDevice = false
                vm.saveDeviceMetadata(device, name, category, known)
                if (known) applyDeviceLinkChange(device, linkOptions, linkKey, vm)
            }
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class, ExperimentalMaterial3ExpressiveApi::class, ExperimentalLayoutApi::class)
@Composable
fun LgTvScreen(state: HubUiState, device: DeviceDto, vm: HubViewModel) {
    val lifecycleOwner = LocalLifecycleOwner.current
    val status = state.lgStatus
    val paired = status?.paired == true
    val connected = status?.connected == true
    val pairing = state.lgPairing || status?.pairing == true
    val deviceKey = device.metaKey ?: device.id
    val linkedChild = device.childKey?.let { key ->
        state.devices.firstOrNull { it.metaKey == key || it.id == key }
    }
    var editDevice by remember { mutableStateOf(false) }
    var confirmUnpair by remember { mutableStateOf(false) }

    LaunchedEffect(lifecycleOwner, state.selectedLgKey) {
        lifecycleOwner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            vm.pollLgWhileActive()
        }
    }

    Scaffold(
        topBar = {
            Column {
                TopAppBar(
                    title = {
                        Column {
                            Text("LG webOS", style = MaterialTheme.typography.titleLargeEmphasized)
                            Text(
                                text = device.name,
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis
                            )
                        }
                    },
                    navigationIcon = {
                        IconButton(onClick = vm::closeLg) {
                            Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Назад")
                        }
                    },
                    actions = {
                        IconButton(onClick = { editDevice = true }) {
                            Icon(Icons.Rounded.Edit, contentDescription = "Изменить устройство")
                        }
                    }
                )
                if (linkedChild != null) {
                    Box(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 2.dp)) {
                        LinkedTvSwitcher(
                            parentName = device.name,
                            childName = linkedChild.name,
                            childActive = false,
                            onSelectParent = {},
                            onSelectChild = { vm.openTv(linkedChild) }
                        )
                    }
                }
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            state.lgStatusError?.let { error ->
                OfflineBanner(error)
            }
            state.lgActionError?.takeIf { it.isNotBlank() }?.let { error ->
                Surface(
                    color = MaterialTheme.colorScheme.errorContainer,
                    contentColor = MaterialTheme.colorScheme.onErrorContainer,
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text(
                        text = error,
                        modifier = Modifier.padding(horizontal = 14.dp, vertical = 10.dp),
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            }

            if (status == null) {
                SectionCard("Пульт LG webOS") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        LoadingIndicator(Modifier.size(26.dp), color = MaterialTheme.colorScheme.primary)
                        Spacer(Modifier.width(10.dp))
                        Text("Подключаемся к телевизору…", style = MaterialTheme.typography.bodyMedium)
                    }
                    Spacer(Modifier.height(6.dp))
                    Text(
                        text = "Если телевизор выключен, его можно включить кнопкой питания после сопряжения (Wake-on-LAN).",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            } else if (!paired) {
                SectionCard("Сопряжение с LG") {
                    Text(
                        text = "Нажмите «Сопрячь с LG» — на телевизоре появится запрос «Разрешить управление?». Подтвердите его пультом LG. Код не нужен: ключ сохранится на хабе.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(10.dp))
                    if (pairing) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            LoadingIndicator(Modifier.size(24.dp), color = MaterialTheme.colorScheme.primary)
                            Spacer(Modifier.width(10.dp))
                            Text("Ожидаем подтверждения на ТВ…", style = MaterialTheme.typography.bodyMedium)
                        }
                        Spacer(Modifier.height(8.dp))
                        Text(
                            text = "Подтвердите запрос на экране LG в течение примерно двух минут. Если окно закрылось — нажмите «Сопрячь с LG» ещё раз.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    } else {
                        Button(
                            onClick = vm::startLgPairing,
                            enabled = !state.lgBusy,
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            Text(if (state.lgBusy) "Запуск…" else "Сопрячь с LG")
                        }
                    }
                    status.error?.takeIf { it.isNotBlank() }?.let { error ->
                        Spacer(Modifier.height(8.dp))
                        Text(error, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                    }
                }
                SectionCard("Устройство") {
                    InfoRow("IP-адрес", status.host ?: device.ip ?: "—")
                    InfoRow("MAC-адрес", device.mac ?: "—")
                    InfoRow("Точка доступа", formatAccessPoint(device) ?: "—")
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { InfoRow("Подключение", it) }
                    InfoRow("Автоопределение", device.autoName ?: device.name)
                }
            } else {
                SectionCard("Состояние") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(
                            Modifier
                                .size(10.dp)
                                .clip(CircleShape)
                                .background(if (connected) OnlineGreen else OfflineGray)
                        )
                        Spacer(Modifier.width(8.dp))
                        Text(
                            text = if (connected) "Пульт подключён" else "Нет связи с ТВ",
                            style = MaterialTheme.typography.bodyMedium,
                            fontWeight = FontWeight.Medium
                        )
                    }
                    Spacer(Modifier.height(8.dp))
                    val powerText = when {
                        status.isOn == false -> "выключен или в ожидании"
                        status.isOn == true && status.isScreenOn == false -> "включён, экран выключен"
                        status.isOn == true -> "включён"
                        else -> "—"
                    }
                    InfoRow("Питание", powerText)
                    val volumeText = when {
                        status.volumeLevel == null -> "—"
                        status.muted == true -> "${status.volumeLevel} (без звука)"
                        else -> "${status.volumeLevel}"
                    }
                    InfoRow("Громкость", volumeText)
                    InfoRow("Приложение / вход", status.currentAppName ?: status.currentApp ?: "—")
                    val info = status.device
                    if (info != null) {
                        info.model?.takeIf { it.isNotBlank() }?.let { InfoRow("Модель", it) }
                        info.version?.takeIf { it.isNotBlank() }?.let { InfoRow("webOS", it) }
                    }
                    InfoRow("Адрес", status.host ?: device.ip ?: "—")
                    formatAccessPoint(device)?.let { InfoRow("Точка доступа", it) }
                    device.connectionLabel?.takeIf { it.isNotBlank() }?.let { InfoRow("Подключение", it) }
                    if (!connected) {
                        Spacer(Modifier.height(6.dp))
                        Text(
                            text = "Команды недоступны, пока нет связи. Если LG выключен, кнопка питания ниже отправит Wake-on-LAN (нужны «Быстрый запуск»/«Mobile TV On» в настройках ТВ).",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }

                SectionCard("Пульт") {
                    Column(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(4.dp)
                    ) {
                        Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                            RemoteIconButton(
                                icon = Icons.Rounded.KeyboardArrowUp,
                                contentDescription = "Вверх",
                                enabled = connected,
                                onClick = { vm.sendLgButton("UP") },
                                size = 64.dp,
                                iconSize = 36.dp
                            )
                        }
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.AutoMirrored.Rounded.KeyboardArrowLeft,
                                    contentDescription = "Влево",
                                    enabled = connected,
                                    onClick = { vm.sendLgButton("LEFT") },
                                    size = 64.dp,
                                    iconSize = 36.dp
                                )
                            }
                            Box(Modifier.size(88.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.Rounded.Check,
                                    contentDescription = "OK",
                                    enabled = connected,
                                    onClick = { vm.sendLgButton("ENTER") },
                                    size = 84.dp,
                                    iconSize = 38.dp,
                                    style = RemoteButtonStyle.Primary
                                )
                            }
                            Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                                RemoteIconButton(
                                    icon = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                                    contentDescription = "Вправо",
                                    enabled = connected,
                                    onClick = { vm.sendLgButton("RIGHT") },
                                    size = 64.dp,
                                    iconSize = 36.dp
                                )
                            }
                        }
                        Box(Modifier.size(84.dp), contentAlignment = Alignment.Center) {
                            RemoteIconButton(
                                icon = Icons.Rounded.KeyboardArrowDown,
                                contentDescription = "Вниз",
                                enabled = connected,
                                onClick = { vm.sendLgButton("DOWN") },
                                size = 64.dp,
                                iconSize = 36.dp
                            )
                        }

                        Spacer(Modifier.height(6.dp))
                        Row(
                            horizontalArrangement = Arrangement.spacedBy(14.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            RemoteIconButton(
                                icon = Icons.AutoMirrored.Rounded.ArrowBack,
                                contentDescription = "Назад",
                                enabled = connected,
                                onClick = { vm.sendLgButton("BACK") },
                                size = 60.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.Home,
                                contentDescription = "Домой",
                                enabled = connected,
                                onClick = { vm.sendLgButton("HOME") },
                                size = 60.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.PowerSettingsNew,
                                contentDescription = "Питание",
                                enabled = !state.lgBusy,
                                onClick = { vm.sendLgAction("power") },
                                size = 60.dp,
                                style = RemoteButtonStyle.Danger
                            )
                        }
                        Spacer(Modifier.height(2.dp))
                        Row(
                            horizontalArrangement = Arrangement.spacedBy(14.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            RemoteIconButton(
                                icon = Icons.Rounded.Menu,
                                contentDescription = "Меню",
                                enabled = connected,
                                onClick = { vm.sendLgButton("MENU") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                            RemoteIconButton(
                                icon = Icons.Rounded.Info,
                                contentDescription = "Инфо",
                                enabled = connected,
                                onClick = { vm.sendLgButton("INFO") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                            val screenOn = status.isScreenOn == true
                            RemoteIconButton(
                                icon = if (screenOn) Icons.Rounded.Bedtime else Icons.Rounded.LightMode,
                                contentDescription = if (screenOn) "Выключить экран" else "Включить экран",
                                enabled = connected,
                                onClick = { vm.sendLgAction(if (screenOn) "screenOff" else "screenOn") },
                                size = 56.dp,
                                iconSize = 26.dp
                            )
                        }
                    }
                }

                SectionCard("Громкость") {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(18.dp, Alignment.CenterHorizontally),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeDown,
                            contentDescription = "Тише",
                            enabled = connected,
                            onClick = { vm.sendLgAction("volumeDown") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeOff,
                            contentDescription = "Без звука",
                            enabled = connected,
                            onClick = { vm.sendLgAction("mute") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                        RemoteIconButton(
                            icon = Icons.AutoMirrored.Rounded.VolumeUp,
                            contentDescription = "Громче",
                            enabled = connected,
                            onClick = { vm.sendLgAction("volumeUp") },
                            size = 64.dp,
                            iconSize = 32.dp
                        )
                    }
                }

                SectionCard("Входы") {
                    val inputs = status.inputs.orEmpty()
                    if (inputs.isEmpty()) {
                        Text(
                            text = "Телевизор не сообщил список входов.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    } else {
                        FlowRow(
                            horizontalArrangement = Arrangement.spacedBy(8.dp),
                            verticalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            inputs.forEach { input ->
                                FilterChip(
                                    selected = status.currentApp == input.appId,
                                    onClick = { vm.sendLgInput(input) },
                                    enabled = connected,
                                    label = { Text(input.label) }
                                )
                            }
                        }
                    }
                }

                SectionCard("Приложения") {
                    val preferred = listOf(
                        "netflix", "youtube.leanback.v4", "com.webos.app.browser",
                        "com.webos.app.settings"
                    )
                    val apps = status.apps.orEmpty()
                        .filter { it.id.isNotBlank() && it.title.isNotBlank() && it.title != it.id }
                        .sortedBy { app -> preferred.indexOf(app.id).let { if (it == -1) preferred.size else it } }
                        .take(24)
                    if (apps.isEmpty()) {
                        Text(
                            text = "Телевизор не сообщил список приложений.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    } else {
                        FlowRow(
                            horizontalArrangement = Arrangement.spacedBy(8.dp),
                            verticalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            apps.forEach { app ->
                                FilterChip(
                                    selected = status.currentApp == app.id,
                                    onClick = { vm.sendLgLaunch(app.id) },
                                    enabled = connected,
                                    label = { Text(app.title) }
                                )
                            }
                        }
                        Spacer(Modifier.height(6.dp))
                        Text(
                            text = "Показаны первые 24 приложения, установленные на LG.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }

                SectionCard("Сопряжение") {
                    Text(
                        text = "Если телевизор перестал принимать пульт (например, после сброса настроек LG), сбросьте пару и сопрягитесь заново.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Spacer(Modifier.height(8.dp))
                    OutlinedButton(
                        onClick = { confirmUnpair = true },
                        enabled = !state.lgBusy,
                        colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error),
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text("Сбросить сопряжение")
                    }
                }
            }
        }
    }

    if (confirmUnpair) {
        AlertDialog(
            onDismissRequest = { confirmUnpair = false },
            title = { Text("Сбросить сопряжение с LG?") },
            text = { Text("Сохранённый ключ webOS будет удалён. Для управления телевизором потребуется заново подтвердить запрос на экране LG.") },
            confirmButton = {
                TextButton(onClick = {
                    confirmUnpair = false
                    vm.unpairLg()
                }) { Text("Сбросить") }
            },
            dismissButton = {
                TextButton(onClick = { confirmUnpair = false }) { Text("Отмена") }
            }
        )
    }

    if (editDevice) {
        val linkOptions = deviceLinkOptions(device, state.devices)
        EditDeviceDialog(
            device = device,
            linkOptions = linkOptions,
            onDismiss = { editDevice = false },
            onSave = { name, category, known, linkKey ->
                editDevice = false
                vm.saveDeviceMetadata(device, name, category, known)
                if (known) applyDeviceLinkChange(device, linkOptions, linkKey, vm)
            }
        )
    }
}

private enum class RemoteButtonStyle { Tonal, Primary, Danger }

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
private fun RemoteIconButton(
    icon: ImageVector,
    contentDescription: String,
    enabled: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    size: Dp = 60.dp,
    iconSize: Dp = 28.dp,
    style: RemoteButtonStyle = RemoteButtonStyle.Tonal,
    pressedShape: RoundedPolygon = MaterialShapes.Cookie9Sided
) {
    val haptics = LocalHapticFeedback.current
    val shapes = IconButtonDefaults.shapes(shape = CircleShape, pressedShape = pressedShape.toShape())
    val handleClick = {
        haptics.performHapticFeedback(HapticFeedbackType.TextHandleMove)
        onClick()
    }

    when (style) {
        RemoteButtonStyle.Tonal -> FilledTonalIconButton(
            onClick = handleClick,
            shapes = shapes,
            modifier = modifier.size(size),
            enabled = enabled
        ) {
            Icon(icon, contentDescription = contentDescription, modifier = Modifier.size(iconSize))
        }
        RemoteButtonStyle.Primary -> FilledIconButton(
            onClick = handleClick,
            shapes = shapes,
            modifier = modifier.size(size),
            enabled = enabled
        ) {
            Icon(icon, contentDescription = contentDescription, modifier = Modifier.size(iconSize))
        }
        RemoteButtonStyle.Danger -> FilledIconButton(
            onClick = handleClick,
            shapes = shapes,
            modifier = modifier.size(size),
            enabled = enabled,
            colors = IconButtonDefaults.filledIconButtonColors(
                containerColor = MaterialTheme.colorScheme.errorContainer,
                contentColor = MaterialTheme.colorScheme.onErrorContainer
            )
        ) {
            Icon(icon, contentDescription = contentDescription, modifier = Modifier.size(iconSize))
        }
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
private fun BrandIconButton(
    contentDescription: String,
    enabled: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    size: Dp = 64.dp,
    content: @Composable () -> Unit
) {
    val haptics = LocalHapticFeedback.current
    val shapes = IconButtonDefaults.shapes(shape = CircleShape, pressedShape = MaterialShapes.Cookie4Sided.toShape())
    val handleClick = {
        haptics.performHapticFeedback(HapticFeedbackType.TextHandleMove)
        onClick()
    }
    FilledTonalIconButton(
        onClick = handleClick,
        shapes = shapes,
        modifier = modifier.size(size),
        enabled = enabled
    ) { content() }
}

@Composable
private fun YouTubeGlyph(modifier: Modifier = Modifier) {
    Canvas(modifier) {
        val w = size.width
        val h = size.height
        drawRoundRect(
            color = Color(0xFFFF0033),
            topLeft = Offset(w * 0.02f, h * 0.22f),
            size = Size(w * 0.96f, h * 0.56f),
            cornerRadius = CornerRadius(w * 0.16f, w * 0.16f)
        )
        val triangle = Path().apply {
            moveTo(w * 0.42f, h * 0.36f)
            lineTo(w * 0.42f, h * 0.64f)
            lineTo(w * 0.67f, h * 0.50f)
            close()
        }
        drawPath(triangle, Color.White)
    }
}

@Composable
private fun NetflixGlyph(modifier: Modifier = Modifier) {
    Canvas(modifier) {
        val w = size.width
        val h = size.height
        val red = Color(0xFFE50914)
        drawRect(color = red, topLeft = Offset(w * 0.12f, h * 0.06f), size = Size(w * 0.22f, h * 0.88f))
        drawRect(color = red, topLeft = Offset(w * 0.66f, h * 0.06f), size = Size(w * 0.22f, h * 0.88f))
        val diagonal = Path().apply {
            moveTo(w * 0.14f, h * 0.06f)
            lineTo(w * 0.36f, h * 0.06f)
            lineTo(w * 0.86f, h * 0.94f)
            lineTo(w * 0.64f, h * 0.94f)
            close()
        }
        drawPath(diagonal, red)
    }
}

private fun tvAppLabel(packageName: String?): String {
    val value = packageName?.trim().orEmpty()
    if (value.isEmpty()) return "—"
    val lower = value.lowercase()
    return when {
        lower == "com.google.android.tvlauncher" || lower.contains("launcher") -> "Главный экран"
        lower.contains("backdrop") || lower.contains("dream") -> "Заставка / экран ожидания"
        lower.contains("youtube") -> "YouTube"
        lower.contains("netflix") -> "Netflix"
        lower.contains("spotify") -> "Spotify"
        lower.contains("primevideo") || lower.contains("amazonvideo") -> "Prime Video"
        else -> value
    }
}

@Composable
private fun OfflineBanner(text: String) {
    Surface(
        color = MaterialTheme.colorScheme.errorContainer,
        contentColor = MaterialTheme.colorScheme.onErrorContainer,
        modifier = Modifier.fillMaxWidth()
    ) {
        Text(
            text = text,
            modifier = Modifier.padding(horizontal = 16.dp, vertical = 10.dp),
            style = MaterialTheme.typography.bodySmall
        )
    }
}

@OptIn(ExperimentalMaterial3ExpressiveApi::class)
@Composable
private fun SectionCard(title: String, content: @Composable ColumnScope.() -> Unit) {
    Card(Modifier.fillMaxWidth(), shape = MaterialTheme.shapes.large) {
        Column(Modifier.padding(18.dp)) {
            Text(title, style = MaterialTheme.typography.titleMediumEmphasized)
            Spacer(Modifier.height(12.dp))
            content()
        }
    }
}

@Composable
private fun InfoRow(label: String, value: String) {
    Row(Modifier.padding(vertical = 2.dp)) {
        Text(
            text = label,
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            modifier = Modifier.width(112.dp)
        )
        Text(
            text = value,
            style = MaterialTheme.typography.bodySmall,
            modifier = Modifier.weight(1f)
        )
    }
}

private fun formatAccessPoint(device: DeviceDto): String? {
    val ap = device.accessPoint
    val name = ap?.name?.takeIf { it.isNotBlank() }
    val ssid = ap?.ssid?.takeIf { it.isNotBlank() }
    return when {
        name != null && ssid != null -> "$name · $ssid"
        name != null -> name
        ssid != null -> ssid
        else -> null
    }
}

private fun typeLabel(type: String): String = when (type) {
    "computer" -> "Компьютер"
    "phone" -> "Телефон"
    "tv" -> "Телевизор"
    "router" -> "Роутер / точка доступа"
    "console" -> "Приставка"
    "iot" -> "IoT / умное устройство"
    "other" -> "Другое устройство"
    else -> "Устройство"
}
