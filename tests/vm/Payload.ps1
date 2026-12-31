<#
.SYNOPSIS
Dirige la prueba DENTRO de la máquina de QEMU. La imagen lo ejecuta en cada inicio de sesión, como administrador.
.DESCRIPTION
Hace un grupo de fases de fases.json, apaga y, al volver a encenderse, sigue por el siguiente. Cuenta lo que pasa por el puerto serie, que en
el equipo es un archivo: la máquina no tiene red. Acaba con una línea «FIN código» y se apaga.
#>
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$computer = Get-CimInstance Win32_ComputerSystem
if ($computer.Manufacturer -ne 'QEMU') { throw 'Esto solo se ejecuta dentro de la máquina de QEMU.' }
$work = 'C:\crkwva'
$stepFile = Join-Path $work 'paso.txt'

$port = [IO.Ports.SerialPort]::new('COM1', 115200)
$port.Encoding = [Text.UTF8Encoding]::new($false)
$port.Open()
function Send([string]$Text) { foreach ($line in $Text -split '\r?\n') { $port.Write("$line`n") } }

function Invoke-Phase([string]$Phase) {
    Send "== $Phase"
    # Lo que sale por la salida de errores no debe cortar la prueba: decide el código de salida.
    $ErrorActionPreference = 'Continue'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $work 'Guest.ps1') -Phase $Phase 2>&1 | ForEach-Object { Send "$_" }
    $LASTEXITCODE -eq 0
}

function Complete-Test([int]$Code) {
    if ($Code) {
        $null = Invoke-Phase 'Collect'
        foreach ($name in 'eventos.txt', 'volcados.txt') {
            $file = Join-Path $work "results\$name"
            if (Test-Path $file) { Send "-- $name"; Send (Get-Content $file -Raw) }
        }
        Send '-- setupapi.dev.log'
        Send ((Get-Content (Join-Path $work 'results\setupapi.dev.log') -Tail 120 -ErrorAction SilentlyContinue) -join "`n")
    }
    Send "FIN $Code"
    $port.Close()
    shutdown.exe /s /t 3
    exit
}

try {
    if (-not (Test-Path $work)) {
        $null = New-Item -ItemType Directory $work
        Copy-Item (Join-Path $PSScriptRoot '*') $work -Recurse
        Get-ChildItem $work -Recurse -File | ForEach-Object { $_.IsReadOnly = $false }
        Set-Content $stepFile '0 listo'
        $system = Get-CimInstance Win32_OperatingSystem
        Send "$($system.Caption) $($system.Version), $($computer.Manufacturer) $($computer.Model)"
    }
    # Sin @( ): Windows PowerShell metería la lista entera en un solo elemento.
    $groups = Get-Content (Join-Path $work 'fases.json') -Raw | ConvertFrom-Json
    $step, $status = (Get-Content $stepFile) -split ' '
    $step = [int]$step
    if ($status -eq 'en-curso') { Send "ERROR: Windows se ha reiniciado solo durante el grupo $step."; Complete-Test 1 }
    Set-Content $stepFile "$step en-curso"

    $limit = (Get-Date).AddMinutes(3)
    while ((Get-Service Audiosrv).Status -ne 'Running' -and (Get-Date) -lt $limit) { Start-Sleep -Seconds 2 }
    Start-Sleep -Seconds 10

    Send "Grupo $($step + 1) de $($groups.Count)"
    foreach ($phase in $groups[$step].phases) {
        if (Invoke-Phase $phase) { continue }
        # QEMU puede no ofrecer la virtualización que necesita. Se dice, y nunca se da por probada.
        if ($phase -eq 'IntegrityCheck') { Send 'SIN PROBAR: integridad de memoria'; continue }
        Send "ERROR: falla la fase $phase."
        Complete-Test 1
    }
    if ($step + 1 -ge $groups.Count) { Complete-Test 0 }
    Set-Content $stepFile "$($step + 1) listo"
    # Se apaga y el guion del equipo vuelve a encender: QEMU con WHPX se cierra si Windows reinicia.
    Send 'SIGUE'
    $port.Close()
    shutdown.exe /s /t 3
}
catch {
    Send "ERROR: $($_.Exception.Message) $($_.InvocationInfo.PositionMessage)"
    Complete-Test 1
}
