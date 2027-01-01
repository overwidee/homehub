#Requires -Version 5.1
<#
.SYNOPSIS
    Добавляет Windows-агент HomeHub в автозагрузку текущего пользователя.
.DESCRIPTION
    Создаёт ярлык в папке автозагрузки. Агент запускается свёрнутым в консоль,
    потому что для управления приложениями, громкостью и мониторами он должен
    работать в сеансе вошедшего пользователя (не как служба Windows).
#>
param(
    [string]$AgentExe = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $AgentExe) { $AgentExe = Join-Path $root 'dist\agent\HomeHub.Agent.exe' }
if (-not (Test-Path $AgentExe)) {
    throw "Агент не найден: $AgentExe. Сначала соберите его: powershell -ExecutionPolicy Bypass -File scripts\build-agent.ps1"
}

$AgentExe = (Resolve-Path $AgentExe).Path
$workDir = Split-Path -Parent $AgentExe
$startup = [Environment]::GetFolderPath('Startup')
$shortcutPath = Join-Path $startup 'HomeHub Agent.lnk'

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $AgentExe
$shortcut.WorkingDirectory = $workDir
$shortcut.WindowStyle = 7
$shortcut.Description = 'HomeHub Agent — управление ПК из приложения HomeHub'
$shortcut.Save()

Write-Host "Готово: $shortcutPath" -ForegroundColor Green
Write-Host "Агент будет запускаться при входе в Windows из папки: $workDir"
Write-Host 'Конфигурация агента: agent.json в этой же папке.'
