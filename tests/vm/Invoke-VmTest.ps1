#requires -Version 7.0
<#
.SYNOPSIS
Prueba el controlador en Windows 11 de principio a fin, en una máquina virtual que crea él mismo.
.DESCRIPTION
Con una ISO de Windows 11 y una consola de administrador: pone en marcha Hyper-V, crea la máquina sin red, instala
Windows 11 Pro sin preguntar nada y guarda un punto de control. Después, SOLO dentro de la máquina, quita el arranque
seguro, activa el modo de prueba y: instala, prueba el sonido, reinicia, repite con el Comprobador de controladores
(Driver Verifier), desinstala, activa la integridad de memoria, repite con ella y mira que no queden restos.
Al final recoge los resultados, vuelve al punto de control y deja la máquina apagada.

En el equipo solo pone en marcha el servicio vmms y escribe en su carpeta y en artifacts. No instala Hyper-V.
Al arrancar, Hyper-V puede crear por su cuenta el conmutador «Default Switch»; la máquina no lo usa.
Al instalar Windows se aceptan sus condiciones de licencia. Windows queda sin activar.

La contraseña de la máquina es aleatoria y se guarda cifrada para tu usuario de Windows en la carpeta de la máquina.
Si se repite la orden, aprovecha la máquina ya instalada. Para quitarlo todo: Remove-TestVm.ps1.
.PARAMETER Iso
ISO de Windows 11 x64 que incluya Windows 11 Pro. Solo hace falta la primera vez.
.PARAMETER Folder
Carpeta nueva para la máquina virtual.
.PARAMETER Keep
Deja la máquina como quede al terminar, sin volver al punto de control ni apagarla.
.EXAMPLE
.\Invoke-VmTest.ps1 -Iso E:\iso\Windows11.iso -WhatIf
Dice qué falta y no cambia nada. No necesita administrador.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Iso,
    [string]$Folder = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'artifacts\vm'),
    [string]$Name = 'CrkwVirtualAudio-pruebas',
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VmTest.psm1') -Force
$root = Split-Path (Split-Path $PSScriptRoot)
$Folder = [IO.Path]::GetFullPath($Folder, $PWD.ProviderPath)
$app = Join-Path $root 'artifacts\vm-app'
$results = Join-Path $root "artifacts\vm-results\$(Get-Date -Format yyyyMMdd-HHmmss)"
$stateFile = Join-Path $Folder 'estado.json'
$credentialFile = Join-Path $Folder 'credencial.xml'
$checkpoint = 'windows-recien-instalado'
$turnOff = -not $Keep

$state = if (Test-Path $stateFile) { Get-Content $stateFile -Raw | ConvertFrom-Json }
$reuse = [bool]$state.ready
if ($reuse) { $Name = $state.name }
$problems = @(Get-HostProblem -Folder $Folder -Reuse:$reuse)
if (-not $reuse) {
    if (-not $Iso) { $problems += 'Falta -Iso con la ruta de una ISO de Windows 11 x64.' }
    elseif (-not (Test-Path -LiteralPath $Iso -PathType Leaf)) { $problems += "No existe la ISO $Iso." }
    else {
        try { $image = Get-WindowsImageInfo $Iso; "ISO: Windows 11 Pro, compilación $($image.build), $($image.language)." }
        catch { $problems += $_.Exception.Message }
    }
}
$problems | ForEach-Object { "FALTA: $_" }
$action = if ($reuse) { 'Repetir la prueba en la máquina virtual' } else { 'Crear la máquina virtual, instalar Windows 11 y probar' }
if (-not $PSCmdlet.ShouldProcess("$Name, en $Folder", $action)) {
    if ($problems) { exit 1 }
    'No falta nada.'
    exit 0
}
if ($problems) { throw 'No se ha cambiado nada. Resuelve lo que falta y repite.' }

function Save-State { $state | ConvertTo-Json | Set-Content $stateFile }

# Responde cuando Windows ha terminado de instalarse o de arrancar y tiene el sonido en marcha.
function Wait-Guest([int]$Minutes = 10, [datetime]$After = [datetime]::MinValue) {
    $limit = (Get-Date).AddMinutes($Minutes)
    do {
        Start-Sleep -Seconds 5
        $boot = try {
            Invoke-Command -VMName $Name -Credential $credential {
                $setup = Get-ItemProperty HKLM:\SYSTEM\Setup
                $image = (Get-ItemProperty HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Setup\State).ImageState
                if (-not $setup.SystemSetupInProgress -and -not $setup.OOBEInProgress -and $image -eq 'IMAGE_STATE_COMPLETE' -and (Get-Service Audiosrv).Status -eq 'Running') {
                    (Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime()
                }
            }
        }
        catch { $null } # Es lo normal mientras Windows se instala o arranca.
        if ($boot -and $boot -gt $After) { return }
        if ((Get-VM -Name $Name).State -eq 'Off') { throw 'La máquina virtual se ha apagado sola.' }
    } until ((Get-Date) -gt $limit)
    throw "La máquina virtual no responde tras $Minutes minutos. Puede ser un fallo del controlador o del instalador de Windows."
}

function Invoke-GuestRestart {
    $before = Invoke-Command -VMName $Name -Credential $credential { (Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime() }
    Invoke-Command -VMName $Name -Credential $credential { Restart-Computer -Force }
    # Windows puede ajustar el reloj y variar un poco la hora del mismo arranque.
    Wait-Guest -After $before.AddSeconds(10)
}

function Invoke-Phase([string]$Phase) {
    "== $Phase"
    Invoke-Command -VMName $Name -Credential $credential -ArgumentList $Phase {
        param($phase)
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\crkwva\Guest.ps1 -Phase $phase
        if ($LASTEXITCODE) { throw "Falla la fase $phase." }
    }
}

function Install-Guest {
    $null = New-Item -ItemType Directory -Force $Folder
    $script:state = [pscustomobject]@{ name = $Name; vmId = $null; vmmsWasRunning = (Get-Service vmms).Status -eq 'Running'; ready = $false }
    Save-State
    Start-Service vmms
    if (Get-VM -Name $Name -ErrorAction SilentlyContinue) { throw "Ya existe otra máquina virtual «$Name». Usa -Name con otro nombre." }

    $script:credential = Get-RandomCredential
    $credential | Export-Clixml $credentialFile
    'Copiando la ISO a la carpeta de la máquina, para no cambiar los permisos de la original.'
    $windows = Join-Path $Folder 'windows.iso'
    $answers = Join-Path $Folder 'respuestas.iso'
    Copy-Item -LiteralPath $Iso $windows
    Export-AnswerDisc -Path $answers -Image $image -Credential $credential

    # Con arranque seguro y TPM, porque los pide el instalador de Windows 11.
    $disk = Join-Path $Folder 'disco.vhdx'
    $vm = New-VM -Name $Name -Generation 2 -MemoryStartupBytes 6GB -NewVHDPath $disk -NewVHDSizeBytes 80GB -Path $Folder
    $state.vmId = $vm.Id.Guid
    Save-State
    Set-VM -VM $vm -StaticMemory -ProcessorCount 4 -AutomaticCheckpointsEnabled $false -CheckpointType Standard -AutomaticStartAction Nothing
    Set-VMKeyProtector -VM $vm -NewLocalKeyProtector
    Enable-VMTPM -VM $vm
    $dvd = Add-VMDvdDrive -VM $vm -Path $windows -Passthru
    Add-VMDvdDrive -VM $vm -Path $answers
    Set-VMFirmware -VM $vm -FirstBootDevice $dvd -EnableSecureBoot On

    "Instalando Windows 11 sin intervención. Para mirar: vmconnect localhost '$Name'"
    Start-VM -VM $vm
    # El disco de Windows pide pulsar una tecla para arrancar. Solo se pulsa ahora: al reiniciar debe arrancar del disco duro.
    $computer = Get-CimInstance -Namespace root\virtualization\v2 -ClassName Msvm_ComputerSystem -Filter "Name='$($vm.Id.Guid)'"
    $keyboard = Get-CimAssociatedInstance $computer -ResultClassName Msvm_Keyboard
    foreach ($second in 1..20) {
        $null = Invoke-CimMethod $keyboard -MethodName TypeKey -Arguments @{ keyCode = [uint32]0x20 } -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
    }
    $limit = (Get-Date).AddMinutes(10)
    while ((Get-Item $disk).Length -lt 1GB) {
        if ((Get-Date) -gt $limit) { throw 'El instalador de Windows no ha empezado a copiar en 10 minutos.' }
        Start-Sleep -Seconds 10
    }
    Wait-Guest -Minutes 90
    Invoke-Command -VMName $Name -Credential $credential {
        $identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
        if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'El usuario de la máquina virtual no tiene permisos de administrador.' }
        Remove-Item C:\Windows\Panther\unattend.xml, C:\Windows\Panther\Unattend\*.xml, C:\Windows\System32\Sysprep\unattend.xml -Force -ErrorAction SilentlyContinue
        "Instalado: $((Get-CimInstance Win32_OperatingSystem).Caption) $([Environment]::OSVersion.Version)"
    }
    Stop-VM -VM $vm -Force
    Get-VMDvdDrive -VM $vm | Remove-VMDvdDrive
    Remove-Item $windows, $answers
    Checkpoint-VM -VM $vm -SnapshotName $checkpoint
    $state.ready = $true
    Save-State
}

function Test-Guest {
    Set-VMFirmware -VMName $Name -EnableSecureBoot Off
    Start-VM -Name $Name
    Wait-Guest
    $session = New-PSSession -VMName $Name -Credential $credential
    try {
        Invoke-Command -Session $session { $null = New-Item -ItemType Directory -Force C:\crkwva }
        Copy-Item (Join-Path $app '*') C:\crkwva -ToSession $session -Recurse -Force
        Copy-Item (Join-Path $PSScriptRoot 'Guest.ps1') C:\crkwva -ToSession $session
    }
    finally { Remove-PSSession $session }

    # Primero sin integridad de memoria, para separar sus fallos de los demás.
    'Sign', 'TestMode', 'Microphone', 'IntegrityOff' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'Install', 'Sound' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'Sound', 'VerifierOn' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'Sound', 'VerifierCheck', 'Uninstall', 'Install', 'Uninstall', 'VerifierOff', 'IntegrityOn' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'IntegrityCheck', 'Install', 'Sound' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'IntegrityCheck', 'Sound', 'Uninstall' | ForEach-Object { Invoke-Phase $_ }
    Invoke-GuestRestart
    'Clean', 'Collect' | ForEach-Object { Invoke-Phase $_ }
}

function Copy-Result {
    $session = New-PSSession -VMName $Name -Credential $credential
    try { Copy-Item C:\crkwva\results\* $results -FromSession $session -Force }
    finally { Remove-PSSession $session }
}

$null = New-Item -ItemType Directory -Force $results
& {
    try {
        # Se compila antes de tocar Hyper-V. Con .NET incluido: la máquina virtual está recién instalada.
        if (-not (Test-Path (Join-Path $root 'driver\bin\Release\CrkwVirtualAudio\CrkwVirtualAudio.sys'))) {
            & (Join-Path $root 'scripts\Build-Driver.ps1') -Configuration Release
        }
        dotnet publish (Join-Path $root 'src\CrkwVirtualAudio.Cli') -c Release --self-contained -o $app -v quiet -nologo
        if ($LASTEXITCODE -or -not (Test-Path (Join-Path $app 'driver\CrkwVirtualAudio.sys'))) { throw 'No se ha podido preparar la consola con el controlador.' }

        if ($reuse) {
            Start-Service vmms
            if ((Get-VM -Name $Name).Id.Guid -ne $state.vmId) { throw "La máquina «$Name» no es la que creó este guion." }
            $script:credential = Import-Clixml $credentialFile
            Stop-VM -Name $Name -TurnOff -Force -WarningAction SilentlyContinue
            Restore-VMCheckpoint -VMName $Name -Name $checkpoint -Confirm:$false
        }
        else { Install-Guest }

        try { Test-Guest }
        catch {
            "ERROR: $($_.Exception.Message)"
            try { Invoke-Phase Collect } catch { "Al recoger los registros: $($_.Exception.Message)" }
            throw
        }
        finally {
            try { Copy-Result } catch { "No se han podido copiar los registros de la máquina: $($_.Exception.Message)" }
            if ($turnOff) {
                Stop-VM -Name $Name -TurnOff -Force
                Restore-VMCheckpoint -VMName $Name -Name $checkpoint -Confirm:$false
            }
        }
        "Todo correcto en Windows 11, también con Driver Verifier y con integridad de memoria. Resultados en $results"
    }
    catch { "ERROR: $($_.Exception.Message)"; throw }
    finally {
        if ($state.vmId -and $turnOff) { Get-VM -Id $state.vmId -ErrorAction SilentlyContinue | Where-Object State -NE 'Off' | Stop-VM -TurnOff -Force }
        if ($state) { "Para quitar la máquina virtual: $(Join-Path $PSScriptRoot 'Remove-TestVm.ps1') -Folder '$Folder'" }
    }
} *>&1 | Tee-Object (Join-Path $results 'registro.txt')
