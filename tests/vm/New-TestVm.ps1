#requires -Version 7.0
#requires -RunAsAdministrator
<#
.SYNOPSIS
Crea la máquina virtual de pruebas a partir de una ISO de Windows 11 x64. No cambia nada más del equipo.
.DESCRIPTION
Necesita Hyper-V ya en marcha: no lo activa. Al terminar, instala Windows a mano en la máquina virtual.
Se crea con arranque seguro y TPM porque los pide el instalador de Windows. Invoke-VmTest.ps1 quita
después el arranque seguro, solo en la máquina virtual.
.EXAMPLE
.\New-TestVm.ps1 -Iso E:\iso\Windows11.iso -Folder E:\vm
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory)][ValidateScript({ Test-Path $_ -PathType Leaf })][string]$Iso,
    [Parameter(Mandatory)][string]$Folder,
    [string]$Name = 'CrkwVirtualAudio-pruebas'
)

$ErrorActionPreference = 'Stop'
if ((Get-Service vmms -ErrorAction SilentlyContinue).Status -ne 'Running') { throw 'Hyper-V no está en marcha.' }
if (Get-VM -Name $Name -ErrorAction SilentlyContinue) { throw "Ya existe la máquina virtual «$Name»." }
$disk = Join-Path $Folder "$Name.vhdx"
if (Test-Path $disk) { throw "Ya existe el disco «$disk»." }
if (-not $PSCmdlet.ShouldProcess($Name, 'Crear máquina virtual')) { return }

$null = New-Item -ItemType Directory -Force $Folder
$vm = New-VM -Name $Name -Generation 2 -MemoryStartupBytes 6GB -NewVHDPath $disk -NewVHDSizeBytes 80GB -Path $Folder
Set-VM -VM $vm -ProcessorCount 4 -AutomaticCheckpointsEnabled $false -CheckpointType Standard
Set-VMKeyProtector -VM $vm -NewLocalKeyProtector
Enable-VMTPM -VM $vm
$dvd = Add-VMDvdDrive -VM $vm -Path $Iso -Passthru
Set-VMFirmware -VM $vm -FirstBootDevice $dvd -EnableSecureBoot On
"Creada «$Name». Enciéndela, instala Windows y crea un usuario administrador con contraseña."
