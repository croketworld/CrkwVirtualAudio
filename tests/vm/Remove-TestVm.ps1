#requires -Version 7.0
<#
.SYNOPSIS
Quita solo lo que creó Invoke-VmTest.ps1 y deja el servicio de Hyper-V como estaba.
.DESCRIPTION
Borra la máquina virtual apuntada en estado.json y los archivos que hizo el guion. Si en la carpeta hay algo más, lo deja
y lo dice. Para vmms solo si estaba parado antes y no queda ninguna otra máquina encendida. No toca los resultados.
Con -WhatIf dice qué haría.
#>
[CmdletBinding(SupportsShouldProcess)]
param([string]$Folder = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'artifacts\vm'))

$ErrorActionPreference = 'Stop'
$Folder = [IO.Path]::GetFullPath($Folder, $PWD.ProviderPath)
$stateFile = Join-Path $Folder 'estado.json'
if (-not (Test-Path $stateFile)) { throw "En $Folder no hay ninguna máquina creada por Invoke-VmTest.ps1. No se ha borrado nada." }
$state = Get-Content $stateFile -Raw | ConvertFrom-Json
if (-not $PSCmdlet.ShouldProcess("$($state.name), en $Folder", 'Borrar la máquina virtual de pruebas')) { return }
$identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Hace falta una consola de administrador. No se ha borrado nada.' }

Start-Service vmms
$vm = if ($state.vmId) { Get-VM -Id $state.vmId -ErrorAction SilentlyContinue }
if ($vm) {
    if ($vm.State -ne 'Off') { Stop-VM -VM $vm -TurnOff -Force }
    Get-VMCheckpoint -VM $vm | Remove-VMCheckpoint -Confirm:$false
    # Al borrar un punto de control, Hyper-V une los discos por su cuenta. Hasta que acaba no se pueden borrar.
    $limit = (Get-Date).AddMinutes(10)
    while (Get-ChildItem $Folder -Recurse -Filter *.avhdx) {
        if ((Get-Date) -gt $limit) { throw 'Hyper-V no termina de unir los discos. Repite dentro de un rato.' }
        Start-Sleep -Seconds 3
    }
    Remove-VM -VM $vm -Force
}
$mine = 'disco.vhdx', 'windows.iso', 'respuestas.iso', 'respuestas.iso.tmp', 'credencial.xml', $state.name
$mine | ForEach-Object { Join-Path $Folder $_ } | Where-Object { Test-Path -LiteralPath $_ } | Remove-Item -Recurse -Force

$running = @(Get-VM | Where-Object State -NE 'Off')
if (-not $state.vmmsWasRunning -and -not $running) { Stop-Service vmms }
Remove-Item $stateFile
$left = @(Get-ChildItem $Folder -Force)
if ($left) { "Se dejan archivos que no creó el guion: $($left.FullName -join ', ')" } else { Remove-Item $Folder }
"Quitada. Servicio vmms: $((Get-Service vmms).Status)."
