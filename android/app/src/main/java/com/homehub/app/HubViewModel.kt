package com.homehub.app

import android.app.Application
import android.content.Context
import android.net.wifi.WifiManager
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

data class HubUiState(
    val paired: Boolean = false,
    val hubUrl: String = "",
    val hubName: String? = null,
    val phoneName: String = "",
    val setupUrl: String = "",
    val setupCode: String = "",
    val setupName: String = "",
    val setupBusy: Boolean = false,
    val setupError: String? = null,
    val setupInfo: String? = null,
    val devices: List<DeviceDto> = emptyList(),
    val offline: Boolean = false,
    val scanning: Boolean = false,
    val selectedPcId: String? = null,
    val busy: Boolean = false,
    val message: String? = null,
    val previewOpen: Boolean = false,
    val previewMonitor: Int = -1,
    val previewFrame: ScreenFrameDto? = null,
    val previewLoading: Boolean = false,
    val previewError: String? = null,
    val selectedTvKey: String? = null,
    val tvStatus: TvStatusDto? = null,
    val tvStatusError: String? = null,
    val tvActionError: String? = null,
    val tvBusy: Boolean = false,
    val tvPairing: Boolean = false,
    val selectedLgKey: String? = null,
    val lgStatus: LgStatusDto? = null,
    val lgStatusError: String? = null,
    val lgActionError: String? = null,
    val lgBusy: Boolean = false,
    val lgPairing: Boolean = false
)

class HubViewModel(application: Application) : AndroidViewModel(application) {
    private val appContext = application.applicationContext
    private val prefs = Prefs(appContext)
    private val api = ApiClient()
    private val refreshMutex = Mutex()

    private val _state = MutableStateFlow(initialState())
    val state: StateFlow<HubUiState> = _state.asStateFlow()

    private fun initialState(): HubUiState {
        val paired = prefs.isPaired
        val url = prefs.hubUrl.orEmpty()
        val phone = prefs.phoneName
        val cached = if (paired) prefs.loadDevices() else emptyList()
        return HubUiState(
            paired = paired,
            hubUrl = url,
            hubName = prefs.hubName,
            phoneName = phone,
            setupUrl = url,
            setupCode = "",
            setupName = phone,
            devices = cached,
            offline = paired
        )
    }

    /** Вызывается из UI, пока приложение на переднем плане. */
    suspend fun pollWhileActive() {
        while (currentCoroutineContext().isActive) {
            if (_state.value.paired) {
                refreshOnce()
                delay(if (_state.value.offline) 3000 else 3500)
            } else {
                delay(800)
            }
        }
    }

    private suspend fun refreshOnce() {
        val snapshot = _state.value
        if (!snapshot.paired) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return

        refreshMutex.withLock {
            val localIp = NetworkInfoProvider.getLocalIpv4()
            val wifi = NetworkInfoProvider.getWifiInfo(appContext)
            try {
                api.sendPresence(baseUrl, token, PresenceRequest(localIp, wifi?.ssid, wifi?.bssid, prefs.phoneName))
                val serverDevices = api.getDevices(baseUrl, token)
                // Если хаб перезапустился без агента, он ещё не знает о ПК. Не теряем сохранённую
                // карточку ПК, чтобы кнопка Wake-on-LAN оставалась доступной.
                val serverPcIds = serverDevices.mapNotNull { it.pcId ?: it.pc?.id }.toSet()
                val serverMacs = serverDevices.mapNotNull { it.mac?.uppercase() }.toSet()
                val serverIps = serverDevices.mapNotNull { it.ip }.toSet()
                val preservedPcs = prefs.loadDevices()
                    .filter { cached ->
                        val id = cached.pcId ?: cached.pc?.id
                        val mac = (cached.pc?.mac ?: cached.mac)?.uppercase()
                        val ip = cached.pc?.ip ?: cached.ip
                        id != null && id !in serverPcIds &&
                            (mac == null || mac !in serverMacs) &&
                            (ip == null || ip !in serverIps)
                    }
                    .map { it.copy(online = false) }
                val devices = serverDevices + preservedPcs
                prefs.saveDevices(devices)
                _state.update {
                    it.copy(
                        devices = devices,
                        offline = false,
                        hubName = prefs.hubName ?: it.hubName
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                _state.update { st -> if (!st.paired) st else st.copy(offline = true) }
            }
        }
    }

    // --- Экран сопряжения ---

    fun setSetupUrl(value: String) = _state.update {
        it.copy(setupUrl = value.take(200), setupError = null, setupInfo = null)
    }

    fun setSetupCode(value: String) = _state.update {
        it.copy(setupCode = value.trim().take(64), setupError = null)
    }

    fun setSetupName(value: String) = _state.update {
        it.copy(setupName = value.take(64), setupError = null)
    }

    fun discoverHub() {
        if (_state.value.setupBusy) return
        viewModelScope.launch {
            _state.update { it.copy(setupBusy = true, setupError = null, setupInfo = "Ищем хаб в локальной сети…") }
            val lock = acquireMulticastLock()
            try {
                val hubs = withContext(Dispatchers.IO) { api.discoverHubs(2800) }
                if (hubs.isNotEmpty()) {
                    val hub = hubs.first()
                    _state.update {
                        it.copy(
                            setupBusy = false,
                            setupUrl = hub.url,
                            setupInfo = "Найден хаб: ${hub.name ?: hub.url}",
                            setupError = null
                        )
                    }
                } else {
                    _state.update {
                        it.copy(
                            setupBusy = false,
                            setupInfo = null,
                            setupError = "Хаб не найден. Проверьте, что агент запущен на ПК, а брандмауэр разрешает UDP 47820. Адрес можно ввести вручную."
                        )
                    }
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update {
                    it.copy(setupBusy = false, setupInfo = null, setupError = e.message ?: "Не удалось выполнить поиск")
                }
            } finally {
                try {
                    lock?.release()
                } catch (_: Exception) {
                }
            }
        }
    }

    fun pair() {
        val current = _state.value
        if (current.setupBusy) return
        val url = api.normalizeBaseUrl(current.setupUrl)
        val code = current.setupCode.trim()
        val name = current.setupName.trim().ifEmpty { prefs.defaultPhoneName() }

        if (!api.isValidBaseUrl(url)) {
            _state.update { it.copy(setupError = "Введите корректный адрес хаба, например http://192.168.1.10:8787") }
            return
        }
        if (code.isEmpty()) {
            _state.update { it.copy(setupError = "Введите код сопряжения") }
            return
        }

        viewModelScope.launch {
            _state.update { it.copy(setupBusy = true, setupError = null, setupInfo = "Подключаемся к хабу…") }
            try {
                val response = api.pair(url, code, name)
                prefs.hubUrl = url
                prefs.token = response.token
                prefs.hubName = response.hubName.ifBlank { null }
                prefs.phoneName = name
                _state.update {
                    it.copy(
                        paired = true,
                        hubUrl = url,
                        hubName = prefs.hubName,
                        phoneName = name,
                        setupUrl = url,
                        setupName = name,
                        setupCode = "",
                        setupBusy = false,
                        setupError = null,
                        setupInfo = null,
                        devices = prefs.loadDevices(),
                        offline = true,
                        selectedPcId = null
                    )
                }
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update {
                    it.copy(
                        setupBusy = false,
                        setupInfo = null,
                        setupError = e.message ?: "Не удалось подключиться к хабу"
                    )
                }
            }
        }
    }

    fun unpair() {
        prefs.clearPairing()
        val phone = prefs.phoneName
        _state.update {
            HubUiState(
                paired = false,
                hubUrl = prefs.hubUrl.orEmpty(),
                phoneName = phone,
                setupUrl = prefs.hubUrl.orEmpty(),
                setupCode = "",
                setupName = phone
            )
        }
    }

    // --- Список устройств ---

    fun scan() {
        val snapshot = _state.value
        if (!snapshot.paired || snapshot.scanning) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            _state.update { it.copy(scanning = true) }
            try {
                api.triggerScan(baseUrl, token)
                _state.update { it.copy(message = "Сканирование запущено — список обновится через несколько секунд") }
                delay(6500)
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Не удалось запустить сканирование") }
            } finally {
                _state.update { it.copy(scanning = false) }
            }
        }
    }

    fun openPc(pcId: String) = _state.update {
        it.copy(
            selectedPcId = pcId,
            message = null,
            previewOpen = false,
            previewFrame = null,
            previewError = null,
            selectedTvKey = null,
            tvStatus = null,
            tvStatusError = null,
            tvActionError = null,
            tvPairing = false,
            tvBusy = false,
            selectedLgKey = null,
            lgStatus = null,
            lgStatusError = null,
            lgActionError = null,
            lgPairing = false,
            lgBusy = false
        )
    }

    fun closePc() = _state.update {
        it.copy(
            selectedPcId = null,
            busy = false,
            previewOpen = false,
            previewFrame = null,
            previewError = null,
            previewLoading = false
        )
    }

    // --- Android TV Remote v2 ---

    fun openTv(device: DeviceDto) = _state.update {
        it.copy(
            selectedTvKey = device.metaKey ?: device.id,
            selectedPcId = null,
            previewOpen = false,
            previewFrame = null,
            previewError = null,
            tvStatus = null,
            tvStatusError = null,
            tvActionError = null,
            tvPairing = false,
            tvBusy = false,
            selectedLgKey = null,
            lgStatus = null,
            lgStatusError = null,
            lgActionError = null,
            lgPairing = false,
            lgBusy = false,
            message = null
        )
    }

    fun closeTv() = _state.update {
        it.copy(
            selectedTvKey = null,
            tvStatus = null,
            tvStatusError = null,
            tvActionError = null,
            tvPairing = false,
            tvBusy = false
        )
    }

    /** Вызывается из экрана ТВ, пока он на переднем плане. */
    suspend fun pollTvWhileActive() {
        while (currentCoroutineContext().isActive) {
            val snapshot = _state.value
            val key = snapshot.selectedTvKey
            if (key == null || !snapshot.paired) {
                delay(300)
                continue
            }
            val token = prefs.token
            val baseUrl = prefs.hubUrl
            if (token == null || baseUrl == null) {
                delay(1000)
                continue
            }
            try {
                val status = api.getTvStatus(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedTvKey != key) st
                    else st.copy(
                        tvStatus = status,
                        tvStatusError = null,
                        tvPairing = status.pairing
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedTvKey != key) st
                    else st.copy(tvStatusError = e.message ?: "ТВ-пульт недоступен")
                }
            }
            delay(1500)
        }
    }

    fun startTvPairing() {
        val snapshot = _state.value
        val key = snapshot.selectedTvKey ?: return
        if (snapshot.tvBusy) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return

        viewModelScope.launch {
            _state.update { it.copy(tvBusy = true, tvActionError = null, tvStatusError = null) }
            try {
                val status = api.startTvPairing(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(
                        tvStatus = status,
                        tvPairing = status.pairing,
                        tvBusy = false,
                        tvActionError = status.error,
                        message = if (status.pairing) "На экране ТВ должен появиться код из 6 символов" else st.message
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(tvBusy = false, tvActionError = e.message ?: "Не удалось начать сопряжение")
                }
            }
        }
    }

    fun finishTvPairing(rawCode: String) {
        val snapshot = _state.value
        val key = snapshot.selectedTvKey ?: return
        if (snapshot.tvBusy) return
        val code = rawCode.trim().uppercase()
        if (code.length != 6 || code.any { it !in "0123456789ABCDEF" }) {
            _state.update { it.copy(tvActionError = "Код состоит из 6 символов: цифры 0–9 и буквы A–F") }
            return
        }
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return

        viewModelScope.launch {
            _state.update { it.copy(tvBusy = true, tvActionError = null) }
            try {
                val status = api.finishTvPairing(baseUrl, token, key, code)
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(
                        tvStatus = status,
                        tvPairing = false,
                        tvBusy = false,
                        tvActionError = status.error,
                        message = if (status.connected) "Пульт подключён" else "Сопряжение выполнено"
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(tvBusy = false, tvActionError = e.message ?: "Не удалось подтвердить код")
                }
            }
        }
    }

    fun sendTvKey(keyName: String) {
        sendTvCommand(mapOf("action" to "key", "key" to keyName))
    }

    fun sendTvLaunch(target: String) {
        sendTvCommand(mapOf("action" to "launch", "target" to target))
    }

    private fun sendTvCommand(payload: Map<String, Any?>) {
        val snapshot = _state.value
        val key = snapshot.selectedTvKey ?: return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            try {
                api.sendTvCommand(baseUrl, token, key, payload)
                _state.update { st -> if (st.selectedTvKey == key) st.copy(tvActionError = null) else st }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedTvKey == key) st.copy(tvActionError = e.message ?: "Команда не отправлена") else st
                }
            }
        }
    }

    fun unpairTv() {
        val snapshot = _state.value
        val key = snapshot.selectedTvKey ?: return
        if (snapshot.tvBusy) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            _state.update { it.copy(tvBusy = true, tvActionError = null) }
            try {
                val status = api.unpairTv(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(
                        tvStatus = status,
                        tvPairing = false,
                        tvBusy = false,
                        tvStatusError = null,
                        tvActionError = null,
                        message = "Сопряжение с ТВ сброшено"
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedTvKey != key) st.copy(tvBusy = false)
                    else st.copy(tvBusy = false, tvActionError = e.message ?: "Не удалось сбросить сопряжение")
                }
            }
        }
    }

    // --- LG webOS ---

    fun openLg(device: DeviceDto) = _state.update {
        it.copy(
            selectedLgKey = device.metaKey ?: device.id,
            selectedPcId = null,
            previewOpen = false,
            previewFrame = null,
            previewError = null,
            selectedTvKey = null,
            tvStatus = null,
            tvStatusError = null,
            tvActionError = null,
            tvPairing = false,
            tvBusy = false,
            lgStatus = null,
            lgStatusError = null,
            lgActionError = null,
            lgPairing = false,
            lgBusy = false,
            message = null
        )
    }

    fun closeLg() = _state.update {
        it.copy(
            selectedLgKey = null,
            lgStatus = null,
            lgStatusError = null,
            lgActionError = null,
            lgPairing = false,
            lgBusy = false
        )
    }

    /** Обновляет статус LG-телевизора, пока открыт экран пульта. */
    suspend fun pollLgWhileActive() {
        while (currentCoroutineContext().isActive) {
            val snapshot = _state.value
            val key = snapshot.selectedLgKey
            if (key == null || !snapshot.paired) {
                delay(300)
                continue
            }
            val token = prefs.token
            val baseUrl = prefs.hubUrl
            if (token == null || baseUrl == null) {
                delay(1000)
                continue
            }
            try {
                val status = api.getLgStatus(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedLgKey != key) st
                    else st.copy(
                        lgStatus = status,
                        lgStatusError = null,
                        lgPairing = status.pairing,
                        offline = false
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedLgKey != key) st
                    else st.copy(lgStatusError = e.message ?: "Не удалось обновить статус LG")
                }
            }
            delay(1500)
        }
    }

    fun startLgPairing() {
        val snapshot = _state.value
        val key = snapshot.selectedLgKey ?: return
        if (snapshot.lgBusy) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return

        viewModelScope.launch {
            _state.update { it.copy(lgBusy = true, lgActionError = null, lgStatusError = null) }
            try {
                val status = api.startLgPairing(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedLgKey != key) st.copy(lgBusy = false)
                    else st.copy(
                        lgStatus = status,
                        lgPairing = status.pairing,
                        lgBusy = false,
                        lgActionError = status.error,
                        message = if (status.pairing) "Подтвердите запрос «Разрешить управление?» на экране LG" else st.message
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedLgKey != key) st.copy(lgBusy = false)
                    else st.copy(lgBusy = false, lgActionError = e.message ?: "Не удалось начать сопряжение")
                }
            }
        }
    }

    fun sendLgAction(action: String) {
        sendLgCommand(mapOf("action" to action))
    }

    fun sendLgButton(keyName: String) {
        sendLgCommand(mapOf("action" to "button", "key" to keyName))
    }

    fun sendLgLaunch(appId: String) {
        sendLgCommand(mapOf("action" to "launch", "target" to appId))
    }

    fun sendLgInput(input: LgInputDto) {
        val target = input.appId.ifBlank { input.id }
        sendLgCommand(mapOf("action" to "input", "target" to target))
    }

    private fun sendLgCommand(payload: Map<String, Any?>) {
        val snapshot = _state.value
        val key = snapshot.selectedLgKey ?: return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            try {
                api.sendLgCommand(baseUrl, token, key, payload)
                _state.update { st -> if (st.selectedLgKey == key) st.copy(lgActionError = null) else st }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedLgKey == key) st.copy(lgActionError = e.message ?: "Ошибка команды LG") else st
                }
            }
        }
    }

    fun unpairLg() {
        val snapshot = _state.value
        val key = snapshot.selectedLgKey ?: return
        if (snapshot.lgBusy) return
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            _state.update { it.copy(lgBusy = true, lgActionError = null) }
            try {
                val status = api.unpairLg(baseUrl, token, key)
                _state.update { st ->
                    if (st.selectedLgKey != key) st.copy(lgBusy = false)
                    else st.copy(
                        lgStatus = status,
                        lgPairing = false,
                        lgBusy = false,
                        lgStatusError = null,
                        lgActionError = null,
                        message = "Сопряжение с LG сброшено"
                    )
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { st ->
                    if (st.selectedLgKey != key) st.copy(lgBusy = false)
                    else st.copy(lgBusy = false, lgActionError = e.message ?: "Не удалось сбросить сопряжение")
                }
            }
        }
    }

    // --- Связка «телевизор + приставка = один ТВ» ---

    fun linkDevices(parentKey: String, childKey: String) {
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            try {
                api.linkDevices(baseUrl, token, parentKey, childKey)
                _state.update { it.copy(message = "Телевизор и приставка объединены") }
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Не удалось объединить телевизор и приставку") }
            }
        }
    }

    fun unlinkDevice(childKey: String) {
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        viewModelScope.launch {
            try {
                api.unlinkDevice(baseUrl, token, childKey)
                _state.update { it.copy(message = "Приставка отвязана от телевизора") }
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Не удалось отвязать приставку") }
            }
        }
    }

    // --- Известные/неизвестные устройства ---

    fun saveDeviceMetadata(device: DeviceDto, name: String, category: String?, known: Boolean) {
        val key = device.metaKey ?: device.id
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return
        if (known && category.isNullOrBlank()) {
            _state.update { it.copy(message = "Выберите категорию устройства") }
            return
        }
        viewModelScope.launch {
            try {
                api.saveDeviceMetadata(baseUrl, token, key, name.trim().ifEmpty { null }, category, known)
                _state.update {
                    it.copy(
                        message = if (known) "Устройство сохранено в «Известные»" else "Устройство перенесено в «Неизвестные»"
                    )
                }
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Не удалось сохранить устройство") }
            }
        }
    }

    // --- Превью экрана ПК ---

    fun openPreview() {
        if (_state.value.selectedPcId == null) return
        _state.update {
            it.copy(previewOpen = true, previewMonitor = -1, previewFrame = null, previewError = null, previewLoading = false)
        }
    }

    fun closePreview() = _state.update {
        it.copy(previewOpen = false, previewFrame = null, previewError = null, previewLoading = false)
    }

    fun setPreviewMonitor(index: Int) {
        if (_state.value.previewMonitor == index) return
        _state.update {
            it.copy(previewMonitor = index, previewFrame = null, previewError = null)
        }
    }

    /** Вызывается из экрана превью, пока он на переднем плане. */
    suspend fun pollPreviewWhileActive() {
        while (currentCoroutineContext().isActive) {
            val snapshot = _state.value
            val pcId = snapshot.selectedPcId
            if (!snapshot.previewOpen || pcId == null || !snapshot.paired) {
                delay(250)
                continue
            }
            val token = prefs.token
            val baseUrl = prefs.hubUrl
            if (token == null || baseUrl == null) {
                delay(800)
                continue
            }

            val device = snapshot.devices.firstOrNull { it.pcId == pcId || it.pc?.id == pcId }
            val online = device?.online == true && !snapshot.offline
            if (!online) {
                _state.update { st ->
                    if (!st.previewOpen) st
                    else st.copy(previewLoading = false, previewError = "Компьютер не в сети или хаб недоступен")
                }
                delay(1000)
                continue
            }

            val monitor = snapshot.previewMonitor
            _state.update { st ->
                if (st.previewOpen && st.previewMonitor == monitor) st.copy(previewLoading = true) else st
            }
            var failed = false
            try {
                val frame = api.getScreenFrame(baseUrl, token, pcId, monitor, PREVIEW_WIDTH, PREVIEW_QUALITY)
                _state.update { st ->
                    if (st.previewOpen && st.selectedPcId == pcId && st.previewMonitor == monitor) {
                        st.copy(previewFrame = frame, previewError = null, previewLoading = false, offline = false)
                    } else {
                        st
                    }
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                failed = true
                _state.update { st ->
                    if (!st.previewOpen || st.selectedPcId != pcId) st
                    else st.copy(previewLoading = false, previewError = e.message ?: "Не удалось получить кадр экрана")
                }
            }

            delay(if (failed) 1000 else 500)
        }
    }

    // --- Управление ПК ---

    fun sendCommand(action: String, payload: Map<String, Any?> = emptyMap()) {
        val snapshot = _state.value
        val pcId = snapshot.selectedPcId ?: return
        if (snapshot.busy) return
        if (snapshot.offline) {
            _state.update { it.copy(message = "Хаб недоступен — команда не отправлена") }
            return
        }
        val token = prefs.token ?: return
        val baseUrl = prefs.hubUrl ?: return

        viewModelScope.launch {
            _state.update { it.copy(busy = true) }
            try {
                val body = mapOf<String, Any?>("action" to action) + payload
                api.sendCommand(baseUrl, token, pcId, body)
                _state.update { it.copy(message = successMessage(action)) }
                refreshOnce()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Команда не выполнена") }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }

    fun wakeSelected() {
        val snapshot = _state.value
        if (snapshot.busy) return
        val pcId = snapshot.selectedPcId ?: return
        val device = snapshot.devices.firstOrNull { it.pcId == pcId || it.pc?.id == pcId }
        if (device == null) {
            _state.update { it.copy(message = "ПК не найден в сохранённом списке") }
            return
        }
        val mac = device.pc?.mac ?: device.mac
        val ip = device.pc?.ip ?: device.ip
        if (mac.isNullOrBlank()) {
            _state.update { it.copy(message = "Неизвестен MAC-адрес ПК. Включите ПК и дождитесь подключения агента, чтобы сохранить MAC.") }
            return
        }

        viewModelScope.launch {
            _state.update { it.copy(busy = true) }
            try {
                val targets = withContext(Dispatchers.IO) { WakeOnLan.send(mac, ip) }
                _state.update {
                    it.copy(message = "Пакет Wake-on-LAN отправлен (${targets.joinToString()}). ПК может включиться через 10–30 секунд.")
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                _state.update { it.copy(message = e.message ?: "Не удалось отправить Wake-on-LAN") }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }

    fun consumeMessage() = _state.update { it.copy(message = null) }

    private fun successMessage(action: String): String = when (action) {
        "shutdown" -> "Команда выключения отправлена"
        "restart" -> "Перезагрузка запущена"
        "sleep" -> "ПК переводится в сон"
        "lock" -> "Сеанс Windows заблокирован"
        "displayOff" -> "Экран выключен"
        "displayOn" -> "Экран включён"
        "volume" -> "Громкость изменена"
        "mute", "toggleMute" -> "Звук обновлён"
        "launch" -> "Приложение запускается"
        "close" -> "Приложение закрывается"
        else -> "Готово"
    }

    private fun acquireMulticastLock(): WifiManager.MulticastLock? {
        return try {
            val wm = appContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager
            wm?.createMulticastLock("homehub-discovery")?.apply {
                setReferenceCounted(false)
                acquire()
            }
        } catch (_: Exception) {
            null
        }
    }

    companion object {
        private const val PREVIEW_WIDTH = 1280
        private const val PREVIEW_QUALITY = 65
    }
}
