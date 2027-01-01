#Requires -Version 5.1
<#
.SYNOPSIS
    Собирает Windows-агент HomeHub в dist\agent (self-contained single-file exe).
.DESCRIPTION
    Требуется .NET 8 SDK. Готовый агент работает без установленного .NET.
    Существующий agent.json в dist\agent сохраняется.
#>
param(
    [switch]$FrameworkDependent
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'agent\HomeHub.Agent\HomeHub.Agent.csproj'
$outDir = Join-Path $root 'dist\agent'

Write-Host '==> Сборка HomeHub Agent...' -ForegroundColor Cyan

if (Test-Path $outDir) {
    Get-ChildItem $outDir -Force | Where-Object { $_.Name -ne 'agent.json' } | Remove-Item -Recurse -Force
}

$publishArgs = @($project, '-c', 'Release', '-r', 'win-x64', '-o', $outDir, '--nologo')
if ($FrameworkDependent) {
    $publishArgs += @('--self-contained', 'false')
} else {
    $publishArgs += @(
        '--self-contained', 'true',
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:DebugType=none'
    )
}

& dotnet publish @publishArgs
if ($LASTEXITCODE -ne 0) { throw "Сборка агента завершилась с ошибкой (код $LASTEXITCODE)" }

$exe = Join-Path $outDir 'HomeHub.Agent.exe'
if (-not (Test-Path $exe)) { throw "Не найден результат сборки: $exe" }

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 2)
Write-Host ''
Write-Host "Готово! Агент: $exe ($sizeMb МБ)" -ForegroundColor Green
Write-Host 'Запуск: запустите HomeHub.Agent.exe (при первом запуске создастся agent.json).'
