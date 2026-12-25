<#
.SYNOPSIS
Fases que se ejecutan DENTRO de la máquina virtual. Fuera de una se niega a seguir.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Prepare', 'Install', 'Sound', 'VerifierOn', 'VerifierOff', 'Uninstall', 'Clean')][string]$Phase)

$ErrorActionPreference = 'Stop'
if ((Get-CimInstance Win32_ComputerSystem).Model -ne 'Virtual Machine') { throw 'Esto solo se ejecuta dentro de la máquina virtual de pruebas.' }
$console = Join-Path $PSScriptRoot 'crkwaudio.exe'
$results = Join-Path $PSScriptRoot 'results'
$null = New-Item -ItemType Directory -Force $results

function Invoke-Console([string[]]$Arguments, [int]$Expected = 0) {
    & $console @Arguments
    if ($LASTEXITCODE -ne $Expected) { throw "crkwaudio $Arguments devuelve $LASTEXITCODE y se esperaba $Expected." }
}

# Proporción de la energía que está en la frecuencia, y cortes entre el principio y el final del tono.
function Measure-Tone([string]$Path, [double]$Frequency) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $data = [Text.Encoding]::ASCII.GetString($bytes, 0, 200).IndexOf('data') + 8
    $count = [int][Math]::Floor(($bytes.Length - $data) / 4)
    $samples = New-Object 'double[]' $count
    for ($i = 0; $i -lt $count; $i++) { $samples[$i] = [BitConverter]::ToInt16($bytes, $data + 4 * $i) / 32768 }
    $first = 0; while ($first -lt $count -and [Math]::Abs($samples[$first]) -lt 0.01) { $first++ }
    $last = $count - 1; while ($last -gt $first -and [Math]::Abs($samples[$last]) -lt 0.01) { $last-- }
    $from = $first + 4800; $to = $last - 4800
    if ($to -le $from) { return @{ seconds = 0; purity = 0; gaps = 0 } }
    $energy = 0.0; $sin = 0.0; $cos = 0.0; $gaps = 0; $quiet = 0
    for ($i = $from; $i -lt $to; $i++) {
        $x = $samples[$i]; $angle = 2 * [Math]::PI * $Frequency * $i / 48000
        $energy += $x * $x; $sin += $x * [Math]::Sin($angle); $cos += $x * [Math]::Cos($angle)
        if ([Math]::Abs($x) -lt 0.001) { $quiet++; if ($quiet -eq 48) { $gaps++ } } else { $quiet = 0 }
    }
    @{ seconds = ($last - $first) / 48000; purity = 2 * ($sin * $sin + $cos * $cos) / ($energy * ($to - $from)); gaps = $gaps }
}

function Set-Verifier([string[]]$Arguments) {
    & verifier.exe @Arguments
    # 2 significa que hace falta reiniciar.
    if ($LASTEXITCODE -notin 0, 2) { throw "verifier devuelve $LASTEXITCODE." }
}

switch ($Phase) {
    'Prepare' {
        $certificate = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=CrkwVirtualAudio pruebas en VM' -CertStoreLocation Cert:\LocalMachine\My
        foreach ($name in 'Root', 'TrustedPublisher') {
            $store = [Security.Cryptography.X509Certificates.X509Store]::new($name, 'LocalMachine')
            $store.Open('ReadWrite'); $store.Add($certificate); $store.Close()
        }
        $signature = Set-AuthenticodeSignature (Join-Path $PSScriptRoot 'driver\CrkwVirtualAudio.cat') $certificate -HashAlgorithm SHA256
        if ($signature.Status -ne 'Valid') { throw "No se ha podido firmar el catálogo: $($signature.StatusMessage)" }
        & bcdedit.exe -set TESTSIGNING ON
        if ($LASTEXITCODE) { throw 'No se ha podido activar el modo de prueba.' }
    }
    'Install' {
        Invoke-Console 'estado'
        Invoke-Console 'instalar', '--simular'
        Invoke-Console 'instalar'
        Invoke-Console 'instalar' -Expected 4
    }
    'Sound' {
        $stamp = Get-Date -Format HHmmss
        $speaker = Join-Path $results "altavoz-$stamp.wav"
        $microphone = Join-Path $results "microfono-$stamp.wav"
        $silence = Join-Path $results "silencio-$stamp.wav"
        Invoke-Console 'grabar', $silence, '--microfono', '--segundos', '2'
        $recordings = @(
            Start-Process $console "grabar `"$speaker`" --segundos 7" -PassThru -NoNewWindow
            Start-Process $console "grabar `"$microphone`" --microfono --segundos 7" -PassThru -NoNewWindow
        )
        $null = $recordings.Handle # Sin esto no se puede leer después el código de salida.
        Start-Sleep -Seconds 1
        Invoke-Console 'tono', '--frecuencia', '1000', '--segundos', '4'
        $recordings | Wait-Process -Timeout 60
        if ($recordings.ExitCode | Where-Object { $_ }) { throw 'Ha fallado una grabación.' }

        if ([BitConverter]::ToString([IO.File]::ReadAllBytes($silence), 60) -match '[1-9A-F]') { throw 'El micrófono no está en silencio cuando no suena nada.' }
        foreach ($file in $speaker, $microphone) {
            $tone = Measure-Tone $file 1000
            "$(Split-Path $file -Leaf): $($tone.seconds) s, pureza $($tone.purity), cortes $($tone.gaps)"
            if ($tone.seconds -lt 3.8 -or $tone.purity -lt 0.95 -or $tone.gaps) { throw "El tono no llega bien a $file." }
        }
    }
    'VerifierOn' { Set-Verifier '/standard', '/driver', 'CrkwVirtualAudio.sys' }
    'VerifierOff' { Set-Verifier '/reset' }
    'Uninstall' {
        Invoke-Console 'desinstalar'
        Invoke-Console 'desinstalar'
    }
    'Clean' {
        $left = @(
            Get-PnpDevice | Where-Object HardwareID -Contains 'ROOT\CrkwVirtualAudio'
            Get-ChildItem "$env:windir\INF\oem*.inf" | Where-Object { Select-String $_ -Pattern 'ROOT\CrkwVirtualAudio' -SimpleMatch -Quiet }
            Get-ChildItem "$env:windir\System32\DriverStore\FileRepository" -Filter 'crkwvirtualaudio.inf_*'
            Get-Item HKLM:\SYSTEM\CurrentControlSet\Services\CrkwVirtualAudio -ErrorAction SilentlyContinue
        )
        if ($left) { throw "Quedan restos: $left" }
        if (Get-ChildItem "$env:windir\Minidump", "$env:windir\MEMORY.DMP" -ErrorAction SilentlyContinue) { throw 'Windows ha tenido un pantallazo azul durante las pruebas.' }
    }
}
exit 0
