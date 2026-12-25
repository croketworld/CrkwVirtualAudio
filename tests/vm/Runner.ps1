#requires -Version 7.0
<#
.SYNOPSIS
Instala el controlador, prueba el sonido y lo quita en una máquina desechable de GitHub Actions.
.DESCRIPTION
Se niega a ejecutarse en cualquier otro sitio. No cambia el modo de prueba: exige que ya esté activo, porque estas
máquinas no se pueden reiniciar. El certificado de prueba se crea en la máquina y desaparece con ella.
.PARAMETER App
Carpeta que deja scripts\Publish-App.ps1.
.PARAMETER Results
Carpeta para las grabaciones y los registros.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$Results)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or (Get-CimInstance Win32_ComputerSystem).Model -ne 'Virtual Machine') {
    throw 'Esto solo se ejecuta en una máquina de GitHub Actions alojada por GitHub.'
}
if ((bcdedit.exe | Out-String) -notmatch 'testsigning\s+Yes') { throw 'El modo de prueba no está activo y esta máquina no se puede reiniciar.' }

$work = Join-Path $env:RUNNER_TEMP 'crkwva'
$start = Get-Date
$null = New-Item -ItemType Directory -Force $work, $Results
Copy-Item (Join-Path $App '*') $work -Recurse
Copy-Item (Join-Path $PSScriptRoot 'Guest.ps1') $work

function Invoke-Phase([string]$Phase) {
    "::group::$Phase"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $work 'Guest.ps1') -Phase $Phase
    $code = $LASTEXITCODE
    '::endgroup::'
    if ($code) { throw "Falla la fase $Phase." }
}

# Windows Server trae el sonido parado.
Set-Service AudioEndpointBuilder -StartupType Automatic
Set-Service Audiosrv -StartupType Automatic
Start-Service AudioEndpointBuilder, Audiosrv
Get-Service AudioEndpointBuilder, Audiosrv | Format-Table Name, Status

# Windows Server no deja usar el micrófono hasta que alguien lo permite en Configuración. Se mira antes que se explique bien.
function Test-MicrophoneConsent {
    $consent = 'SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
    foreach ($key in "HKLM:\$consent", "HKCU:\$consent", "HKCU:\$consent\NonPackaged") { "${key}: $((Get-ItemProperty $key -ErrorAction SilentlyContinue).Value)" }
    $text = & (Join-Path $work 'crkwaudio.exe') grabar (Join-Path $work 'denegado.wav') --microfono --segundos 1 --idioma es 2>&1 | Out-String
    $code = $LASTEXITCODE
    "Micrófono antes de permitirlo: código $code. $text"
    if ($code -and $text -notmatch 'Privacidad y seguridad') { throw 'La consola no explica por qué no puede usar el micrófono.' }
    if ($code -and (Test-Path (Join-Path $work 'denegado.wav'))) { throw 'Queda un archivo vacío de la grabación denegada.' }
    foreach ($key in "HKLM:\$consent", "HKCU:\$consent", "HKCU:\$consent\NonPackaged") {
        if (-not (Test-Path $key)) { $null = New-Item $key -Force }
        Set-ItemProperty $key -Name Value -Value Allow
    }
}

try {
    Invoke-Phase Sign
    foreach ($round in 1, 2) {
        Invoke-Phase Install
        if ($round -eq 1) { Test-MicrophoneConsent }
        Invoke-Phase Sound
        Invoke-Phase Uninstall
    }
    Invoke-Phase Clean
}
finally {
    Copy-Item (Join-Path $work 'results\*') $Results -ErrorAction SilentlyContinue
    Copy-Item "$env:windir\INF\setupapi.dev.log" $Results -ErrorAction SilentlyContinue
    Copy-Item "$env:ProgramData\CrkwVirtualAudio\journal.json" $Results -ErrorAction SilentlyContinue
    Get-PnpDevice -Class MEDIA, AudioEndpoint -ErrorAction SilentlyContinue | Format-Table Status, Class, FriendlyName, InstanceId -AutoSize |
        Out-String -Width 220 | Tee-Object (Join-Path $Results 'dispositivos.txt')
    foreach ($log in 'System', 'Microsoft-Windows-CodeIntegrity/Operational') {
        Get-WinEvent -FilterHashtable @{ LogName = $log; StartTime = $start; Level = 1, 2, 3 } -ErrorAction SilentlyContinue |
            Format-List TimeCreated, ProviderName, Id, Message | Out-String -Width 220 | Add-Content (Join-Path $Results 'eventos.txt')
    }
    $dumps = Get-ChildItem "$env:windir\Minidump", "$env:windir\LiveKernelReports", "$env:windir\MEMORY.DMP" -Recurse -Filter *.dmp -ErrorAction SilentlyContinue |
        Where-Object LastWriteTime -GT $start
    if ($dumps) { $dumps | Format-Table FullName, Length, LastWriteTime | Out-String -Width 220 | Tee-Object (Join-Path $Results 'volcados.txt') }
}
if ($dumps) { throw 'Windows ha creado volcados de memoria durante la prueba.' }
'Sonido comprobado dos veces y sin restos.'
