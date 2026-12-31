#requires -Version 7.0
<#
.SYNOPSIS
Prueba el controlador en una imagen de Windows 11 para QEMU, sin administrador, sin ventana y sin red.
.DESCRIPTION
Nunca escribe en la imagen: trabaja sobre un disco temporal que la usa solo de respaldo, y al terminar comprueba que
sigue igual. Necesita QEMU y la plataforma del hipervisor de Windows (WHPX), y no los instala. Al acabar borra el disco
temporal y cierra su QEMU. Los registros quedan en artifacts\vm-results.

La imagen debe arrancar con UEFI, sin arranque seguro, desde un disco SATA, iniciar sesión sola y ejecutar como
administrador, en cada inicio de sesión, el crkw-carga.ps1 del disco que se llame CRKWCARGA.
.PARAMETER Image
Disco qcow2 con Windows 11 ya instalado.
.PARAMETER Firmware
Variables UEFI de esa imagen. Si faltan, se usan las de QEMU.
.PARAMETER Setup
Carpeta del instalador completo, si también se quiere probar.
.PARAMETER SetupOnly
Prueba solo el instalador completo.
.PARAMETER QuietMinutes
Minutos sin noticias de la máquina tras los que se da por colgada.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateScript({ Test-Path $_ -PathType Leaf })][string]$Image,
    [string]$Firmware,
    [string]$Setup,
    [switch]$SetupOnly,
    [int]$Memory = 6144,
    [int]$QuietMinutes = 10
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VmTest.psm1') -Force
$root = Split-Path (Split-Path $PSScriptRoot)
$Image = (Resolve-Path $Image).ProviderPath
$results = Join-Path $root "artifacts\vm-results\$(Get-Date -Format yyyyMMdd-HHmmss)"
$qemu = (Get-Command qemu-system-x86_64 -ErrorAction SilentlyContinue).Source
if (-not $qemu) { $qemu = Join-Path $env:ProgramFiles 'qemu\qemu-system-x86_64.exe' }
if (-not (Test-Path $qemu)) { throw 'Falta QEMU. Este guion no lo instala.' }
$share = Join-Path (Split-Path $qemu) 'share'
if (-not $Firmware) { $Firmware = Join-Path $share 'edk2-i386-vars.fd' }
if ((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1KB -lt $Memory + 2048) { throw 'No hay memoria libre suficiente.' }

function Get-Mark { $file = Get-Item $Image; "$($file.Length) $($file.LastWriteTimeUtc.Ticks) $((Get-FileHash $Image).Hash)" }

# Una orden al monitor de QEMU, que solo escucha en este equipo.
function Invoke-Monitor([int]$Port, [string]$Command) {
    $client = [Net.Sockets.TcpClient]::new('127.0.0.1', $Port)
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes("$Command`n")
        $client.GetStream().Write($bytes, 0, $bytes.Length)
        Start-Sleep -Seconds 2
    }
    finally { $client.Dispose() }
}

$app = Join-Path $root 'artifacts\vm-app'
if (-not (Test-Path (Join-Path $root 'driver\bin\Release\CrkwVirtualAudio\CrkwVirtualAudio.sys'))) { & (Join-Path $root 'scripts\Build-Driver.ps1') -Configuration Release }
dotnet publish (Join-Path $root 'src\CrkwVirtualAudio.Cli') -c Release --self-contained -o $app -v quiet -nologo
if ($LASTEXITCODE -or -not (Test-Path (Join-Path $app 'driver\CrkwVirtualAudio.sys'))) { throw 'No se ha podido preparar la consola con el controlador.' }

$work = Join-Path ([IO.Path]::GetTempPath()) "crkwva-qemu-$([guid]::NewGuid().ToString('N'))"
$payload = Join-Path $work 'carga'
$serial = Join-Path $work 'serie.log'
$errors = Join-Path $work 'qemu.log'
$log = Join-Path $results 'registro.txt'
$null = New-Item -ItemType Directory $payload, $results
$process = $null
try {
    $before = Get-Mark
    Copy-Item (Join-Path $app '*') $payload -Recurse
    Copy-Item (Join-Path $PSScriptRoot 'Guest.ps1') $payload
    Copy-Item (Join-Path $PSScriptRoot 'Payload.ps1') (Join-Path $payload 'crkw-carga.ps1')
    if ($Setup) { Copy-Item -LiteralPath (Resolve-Path $Setup).ProviderPath (Join-Path $payload 'instalador') -Recurse }
    ConvertTo-Json @(Get-TestPlan -Setup:([bool]$Setup) -SetupOnly:$SetupOnly | ForEach-Object { @{ phases = $_ } }) -Depth 4 | Set-Content (Join-Path $payload 'fases.json')
    Export-Disc -Path (Join-Path $work 'carga.iso') -Source $payload -Label 'CRKWCARGA'
    Copy-Item $Firmware (Join-Path $work 'vars.fd')
    & (Join-Path (Split-Path $qemu) 'qemu-img.exe') create -q -f qcow2 -F qcow2 -b $Image (Join-Path $work 'disco.qcow2')
    if ($LASTEXITCODE) { throw 'No se ha podido crear el disco temporal.' }

    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
    # QEMU no ofrece virtualización anidada con WHPX. Con «host» anuncia VMX y SGX, y falla ya el arranque UEFI.
    $arguments = @(
        '-name', 'crkwvirtualaudio-pruebas', '-machine', 'q35', '-accel', 'whpx', '-cpu', 'Skylake-Client-v4,-vmx', '-m', $Memory, '-smp', '4,sockets=1,cores=4'
        '-drive', "if=pflash,format=raw,readonly=on,file=`"$(Join-Path $share 'edk2-x86_64-code.fd')`""
        '-drive', "if=pflash,format=raw,file=`"$(Join-Path $work 'vars.fd')`""
        '-drive', "if=none,id=disco,format=qcow2,cache=unsafe,discard=unmap,file=`"$(Join-Path $work 'disco.qcow2')`""
        '-device', 'ich9-ahci,id=sata', '-device', 'ide-hd,drive=disco,bus=sata.0,bootindex=1'
        '-drive', "if=none,id=carga,media=cdrom,readonly=on,file=`"$(Join-Path $work 'carga.iso')`"", '-device', 'ide-cd,drive=carga,bus=sata.1'
        '-rtc', 'base=localtime', '-nic', 'none', '-vga', 'std', '-display', 'none'
        '-chardev', "file,id=serie,append=on,path=`"$serial`"", '-serial', 'chardev:serie', '-no-reboot', '-monitor', "tcp:127.0.0.1:$port,server=on,wait=off"
    )
    $shown = 0
    do {
        # Con el equipo muy cargado, Windows a veces no llega a abrir un programa (0xC0000142). Como no ha hecho nada, se repite.
        foreach ($attempt in 1..3) {
            $process = Start-Process $qemu $arguments -PassThru -WindowStyle Hidden -RedirectStandardError $errors
            $null = $process.Handle # Sin esto no se puede leer después el código de salida.
            if (-not $process.WaitForExit(5000)) { break }
            if ($process.ExitCode -ne -1073741502) { throw "QEMU se ha cerrado: $(Get-Content $errors -Raw)" }
        }
        "QEMU en marcha, proceso $($process.Id)."
        $news = Get-Date
        $last = ''
        do {
            $ended = $process.WaitForExit(5000)
            $lines = @(if (Test-Path $serial) {
                    $reader = [IO.StreamReader]::new([IO.File]::Open($serial, 'Open', 'Read', 'ReadWrite'))
                    try { $reader.ReadToEnd() -replace '\x1b\[=?[0-9;]*[A-Za-z]' -split '\r?\n' } finally { $reader.Dispose() }
                })
            # La última puede estar a medias.
            $ready = $lines.Count - 1
            if ($ready -gt $shown) { $lines[$shown..($ready - 1)] | Tee-Object $log -Append; $last = $lines[$ready - 1]; $shown = $ready; $news = Get-Date }
            if (-not $ended -and (Get-Date) -gt $news.AddMinutes($QuietMinutes)) {
                Invoke-Monitor $port "screendump `"$((Join-Path $results 'pantalla.png').Replace('\', '/'))`" -f png"
                throw "La máquina lleva $QuietMinutes minutos sin decir nada. Última pantalla en $results"
            }
        } until ($ended)
    } while ($last -eq 'SIGUE')
    $text = if (Test-Path $log) { Get-Content $log -Raw }
    if ($text -notmatch '(?m)^FIN 0\s*$') { throw "La prueba no ha terminado bien. Registro en $log" }
    if ($text -match 'SIN PROBAR') { "Bien, salvo lo que no se ha podido probar aquí: $(([regex]::Matches($text, 'SIN PROBAR: (.+)') | ForEach-Object { $_.Groups[1].Value.Trim() } | Select-Object -Unique) -join ', ')." }
    else { 'Todo correcto.' }
}
finally {
    if ($process -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    if (Test-Path $errors) { Copy-Item $errors $results }
    if ($before -and (Get-Mark) -ne $before) { throw 'LA IMAGEN BASE HA CAMBIADO.' }
    Remove-Item $work -Recurse -Force
    'Imagen base intacta y disco temporal borrado.'
}
