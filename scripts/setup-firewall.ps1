#Requires -Version 5.1
<#
.SYNOPSIS
    Открывает порты HomeHub в брандмауэре Windows для частной сети.
.DESCRIPTION
    Требуются права администратора. Добавляет входящие правила:
      * TCP 8787  — HTTP/WebSocket хаба (проброс из Docker на хост);
      * UDP 47820 — поиск хаба из Android-приложения (отвечает Windows-агент).
    Запуск: правый клик по PowerShell -> «Запустить от имени администратора», затем:
      powershell -ExecutionPolicy Bypass -File scripts\setup-firewall.ps1
#>
param(
    [int]$HubPort = 8787,
    [int]$DiscoveryPort = 47820
)

$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Нужны права администратора. Откройте PowerShell от имени администратора и повторите запуск.'
}

function Ensure-Rule {
    param(
        [string]$Name,
        [string]$Protocol,
        [int]$Port
    )
    Get-NetFirewallRule -DisplayName $Name -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
    New-NetFirewallRule `
        -DisplayName $Name `
        -Direction Inbound `
        -Action Allow `
        -Protocol $Protocol `
        -LocalPort $Port `
        -Profile Private `
        -Description 'HomeHub: управление домашними устройствами из локальной сети' | Out-Null
    Write-Host "Добавлено правило: $Name ($Protocol $Port, частная сеть)" -ForegroundColor Green
}

Ensure-Rule -Name 'HomeHub Hub (TCP)' -Protocol TCP -Port $HubPort
Ensure-Rule -Name 'HomeHub Discovery (UDP)' -Protocol UDP -Port $DiscoveryPort

Write-Host ''
Write-Host 'Готово. Убедитесь, что сеть в Windows отмечена как «Частная».' -ForegroundColor Green
