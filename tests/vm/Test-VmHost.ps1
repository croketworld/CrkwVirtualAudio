#requires -Version 7.0
<#
.SYNOPSIS
Dice qué falta en este equipo para probar el controlador en una máquina virtual. No cambia nada.
#>
[CmdletBinding()]
param([string]$Iso, [string]$Folder = $env:SystemDrive)

$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
$service = Get-Service vmms -ErrorAction SilentlyContinue
$drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot([IO.Path]::GetFullPath("$Folder\")))
[ordered]@{
    administrador   = $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    hyperVInstalado = [bool]$service
    hyperVEnMarcha  = $service.Status -eq 'Running'
    moduloHyperV    = [bool](Get-Module -ListAvailable Hyper-V)
    iso             = [bool]($Iso -and (Test-Path $Iso -PathType Leaf))
    discoLibre80GB  = $drive.AvailableFreeSpace -ge 80GB
} | ConvertTo-Json -Compress
