#requires -Version 7.0
#requires -RunAsAdministrator
<#
.SYNOPSIS
Prueba el controlador de principio a fin dentro de la máquina virtual.
.DESCRIPTION
Crea un punto de control, quita el arranque seguro y activa el modo de prueba SOLO en la máquina virtual,
y allí: instala, prueba el sonido, reinicia, repite con el Comprobador de controladores (Driver Verifier),
desinstala y mira que no queden restos. Al final vuelve al punto de control, salvo con -Keep.
El certificado de prueba se crea dentro de la máquina virtual y desaparece con ella.
.EXAMPLE
.\Invoke-VmTest.ps1 -Credential (Get-Credential)
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory)][pscredential]$Credential,
    [string]$Name = 'CrkwVirtualAudio-pruebas',
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$app = Join-Path $root 'artifacts\vm'
$results = Join-Path $root 'artifacts\vm-results'
$checkpoint = "antes-de-probar-$(Get-Date -Format yyyyMMdd-HHmmss)"

function Wait-Guest {
    $limit = (Get-Date).AddMinutes(10)
    do {
        Start-Sleep -Seconds 5
        $ready = Invoke-Command -VMName $Name -Credential $Credential { $true } -ErrorAction SilentlyContinue
    } until ($ready -or (Get-Date) -gt $limit)
    if (-not $ready) { throw 'La máquina virtual no responde tras 10 minutos. Si no arranca, puede ser un fallo del controlador.' }
}

function Invoke-Phase([string]$Phase) {
    Write-Verbose "Fase: $Phase"
    Invoke-Command -VMName $Name -Credential $Credential -ArgumentList $Phase {
        param($phase)
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\crkwva\Guest.ps1 -Phase $phase
        if ($LASTEXITCODE) { throw "Falla la fase $phase." }
    }
}

function Restart-Guest {
    Invoke-Command -VMName $Name -Credential $Credential { Restart-Computer -Force }
    Start-Sleep -Seconds 20
    Wait-Guest
}

if (-not $PSCmdlet.ShouldProcess($Name, 'Probar el controlador')) { return }

# Con .NET incluido: la máquina virtual está recién instalada.
dotnet publish (Join-Path $root 'src\CrkwVirtualAudio.Cli') -c Release --self-contained -o $app -v quiet -nologo
if ($LASTEXITCODE) { throw 'No se ha podido publicar la consola.' }
if (-not (Test-Path (Join-Path $app 'driver\CrkwVirtualAudio.sys'))) { throw 'Compila antes el controlador con scripts\Build-Driver.ps1.' }

Stop-VM -Name $Name -Force
Checkpoint-VM -Name $Name -SnapshotName $checkpoint
try {
    Set-VMFirmware -VMName $Name -EnableSecureBoot Off
    Start-VM -Name $Name
    Wait-Guest
    $session = New-PSSession -VMName $Name -Credential $Credential
    Invoke-Command -Session $session { $null = New-Item -ItemType Directory -Force C:\crkwva }
    Copy-Item (Join-Path $app '*') C:\crkwva -ToSession $session -Recurse -Force
    Copy-Item (Join-Path $PSScriptRoot 'Guest.ps1') C:\crkwva -ToSession $session
    Remove-PSSession $session

    Invoke-Phase Sign
    Invoke-Phase TestMode
    Invoke-Phase Microphone
    Restart-Guest
    Invoke-Phase Install
    Invoke-Phase Sound
    Restart-Guest
    Invoke-Phase Sound
    Invoke-Phase VerifierOn
    Restart-Guest
    Invoke-Phase Sound
    Invoke-Phase Uninstall
    Invoke-Phase Install
    Invoke-Phase Uninstall
    Invoke-Phase VerifierOff
    Restart-Guest
    Invoke-Phase Clean

    $null = New-Item -ItemType Directory -Force $results
    $session = New-PSSession -VMName $Name -Credential $Credential
    Copy-Item C:\crkwva\results\* $results -FromSession $session -Force
    Remove-PSSession $session
    "Todo correcto. Grabaciones en $results"
}
finally {
    if ($Keep) {
        "La máquina virtual se queda como está. Para volver atrás: Restore-VMCheckpoint -VMName '$Name' -Name '$checkpoint'"
    }
    else {
        Stop-VM -Name $Name -TurnOff -Force
        Restore-VMCheckpoint -VMName $Name -Name $checkpoint -Confirm:$false
    }
}
