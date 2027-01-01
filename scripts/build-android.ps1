#Requires -Version 5.1
<#
.SYNOPSIS
    Собирает debug-APK HomeHub и копирует его в dist.
.DESCRIPTION
    Требования:
      * JDK 17 или новее (JAVA_HOME; также ищутся Microsoft JDK и JetBrains Runtime);
      * Android SDK с platform android-35 и build-tools 35.0.0
        (ANDROID_HOME / ANDROID_SDK_ROOT, %LOCALAPPDATA%\Android\Sdk или параметр -AndroidHome).
    Gradle 8.9 и зависимости скачаются автоматически при первом запуске.
#>
param(
    [string]$AndroidHome = $env:ANDROID_HOME,
    [string]$JavaHome = $env:JAVA_HOME
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$androidDir = Join-Path $root 'android'
$gradlew = Join-Path $androidDir 'gradlew.bat'

if (-not $AndroidHome -and $env:ANDROID_SDK_ROOT) { $AndroidHome = $env:ANDROID_SDK_ROOT }
if (-not $AndroidHome) {
    $default = Join-Path $env:LOCALAPPDATA 'Android\Sdk'
    if (Test-Path $default) { $AndroidHome = $default }
}
if (-not $AndroidHome) {
    $tempSdk = Join-Path $env:LOCALAPPDATA 'Temp\opencode\android-build\sdk'
    if (Test-Path $tempSdk) { $AndroidHome = $tempSdk }
}
if (-not $AndroidHome -or -not (Test-Path $AndroidHome)) {
    throw 'Android SDK не найден. Установите Android SDK (platform 35, build-tools 35.0.0) и задайте ANDROID_HOME или параметр -AndroidHome.'
}

if (-not $JavaHome) {
    $java = Get-Command java.exe -ErrorAction SilentlyContinue
    if ($java) { $JavaHome = Split-Path -Parent (Split-Path -Parent $java.Source) }
}
if (-not $JavaHome -or -not (Test-Path (Join-Path $JavaHome 'bin\java.exe'))) {
    $candidates = @(
        (Get-ChildItem 'C:\Program Files\Microsoft\jdk-*' -Directory -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName),
        'C:\Program Files\Android\Android Studio\jbr',
        'C:\Program Files\JetBrains\JetBrains Rider 2026.2.4.1\jbr'
    ) | Where-Object { $_ -and (Test-Path (Join-Path $_ 'bin\java.exe')) }
    $JavaHome = $candidates | Select-Object -First 1
}
if (-not $JavaHome -or -not (Test-Path (Join-Path $JavaHome 'bin\java.exe'))) {
    throw 'JDK 17+ не найден. Установите JDK и задайте JAVA_HOME.'
}

$env:ANDROID_HOME = $AndroidHome
$env:ANDROID_SDK_ROOT = $AndroidHome
$env:JAVA_HOME = $JavaHome

Write-Host "==> ANDROID_HOME=$AndroidHome" -ForegroundColor Cyan
Write-Host "==> JAVA_HOME=$JavaHome" -ForegroundColor Cyan
Write-Host '==> Сборка HomeHub debug APK...' -ForegroundColor Cyan

Push-Location $androidDir
try {
    & $gradlew assembleDebug --no-daemon --console=plain
    if ($LASTEXITCODE -ne 0) { throw "Gradle завершился с ошибкой (код $LASTEXITCODE)" }
} finally {
    Pop-Location
}

$apk = Join-Path $androidDir 'app\build\outputs\apk\debug\app-debug.apk'
if (-not (Test-Path $apk)) { throw "APK не найден: $apk" }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$target = Join-Path $dist 'HomeHub-debug.apk'
Copy-Item $apk $target -Force

$sizeMb = [math]::Round((Get-Item $target).Length / 1MB, 2)
Write-Host ''
Write-Host "Готово! APK: $target ($sizeMb МБ)" -ForegroundColor Green
Write-Host 'Установка: скопируйте APK на телефон или выполните adb install -r dist\HomeHub-debug.apk.'
