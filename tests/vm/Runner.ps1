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
    Invoke-Phase Microphone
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
    try { Invoke-Phase Collect }
    finally { Copy-Item (Join-Path $work 'results\*') $Results -ErrorAction SilentlyContinue }
}
'Sonido comprobado dos veces y sin restos.'
