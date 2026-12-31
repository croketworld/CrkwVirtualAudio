<#
.SYNOPSIS
Fases que se ejecutan DENTRO de la máquina virtual. Fuera de una se niega a seguir.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Sign', 'TestMode', 'Install', 'Microphone', 'Sound', 'VerifierOn', 'VerifierCheck', 'VerifierOff', 'IntegrityOn', 'IntegrityOff', 'IntegrityCheck', 'Uninstall', 'Setup', 'Clean', 'Collect')][string]$Phase)

$ErrorActionPreference = 'Stop'
$computer = Get-CimInstance Win32_ComputerSystem
if ($computer.Model -ne 'Virtual Machine' -and $computer.Manufacturer -ne 'QEMU') { throw 'Esto solo se ejecuta dentro de la máquina virtual de pruebas.' }
$console = Join-Path $PSScriptRoot 'crkwaudio.exe'
$results = Join-Path $PSScriptRoot 'results'
$null = New-Item -ItemType Directory -Force $results

function Invoke-Console([string[]]$Arguments, [int]$Expected = 0) {
    & $console @Arguments
    if ($LASTEXITCODE -ne $Expected) { throw "crkwaudio $Arguments devuelve $LASTEXITCODE y se esperaba $Expected." }
}

# Pureza: proporción de la energía que está en la frecuencia. Nivel: amplitud del tono. Cortes: silencios de 1 ms.
# Saltos: cambios de fase entre bloques de 10 ms, que delatan muestras perdidas o repetidas aunque no haya silencio.
function Measure-Tone([string]$Path, [double]$Frequency) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $data = [Text.Encoding]::ASCII.GetString($bytes, 0, 200).IndexOf('data') + 8
    $count = [int][Math]::Floor(($bytes.Length - $data) / 4)
    $samples = New-Object 'double[]' $count
    for ($i = 0; $i -lt $count; $i++) { $samples[$i] = [BitConverter]::ToInt16($bytes, $data + 4 * $i) / 32768 }
    $first = 0; while ($first -lt $count -and [Math]::Abs($samples[$first]) -lt 0.01) { $first++ }
    $last = $count - 1; while ($last -gt $first -and [Math]::Abs($samples[$last]) -lt 0.01) { $last-- }
    $from = $first + 4800; $to = $last - 4800
    if ($to -le $from) { return @{ seconds = 0; purity = 0; level = 0; gaps = 0; jumps = 0 } }
    $energy = 0.0; $sin = 0.0; $cos = 0.0; $gaps = 0; $quiet = 0; $jumps = 0; $blockSin = 0.0; $blockCos = 0.0; $previous = $null
    for ($i = $from; $i -lt $to; $i++) {
        $x = $samples[$i]; $angle = 2 * [Math]::PI * $Frequency * $i / 48000
        $partSin = $x * [Math]::Sin($angle); $partCos = $x * [Math]::Cos($angle)
        $energy += $x * $x; $sin += $partSin; $cos += $partCos; $blockSin += $partSin; $blockCos += $partCos
        if (($i - $from) % 480 -eq 479) {
            $phase = [Math]::Atan2($blockCos, $blockSin)
            if ($null -ne $previous -and [Math]::Abs([Math]::IEEERemainder($phase - $previous, 2 * [Math]::PI)) -gt 0.05) { $jumps++ }
            $previous = $phase; $blockSin = 0.0; $blockCos = 0.0
        }
        if ([Math]::Abs($x) -lt 0.001) { $quiet++; if ($quiet -eq 48) { $gaps++ } } else { $quiet = 0 }
    }
    @{ seconds = ($last - $first) / 48000; purity = 2 * ($sin * $sin + $cos * $cos) / ($energy * ($to - $from)); level = 2 * [Math]::Sqrt($sin * $sin + $cos * $cos) / ($to - $from); gaps = $gaps; jumps = $jumps }
}

# Mide cuánto tiempo seguido se queda parado cada núcleo. Si el equipo anfitrión va cargado, congela la máquina y el sonido se corta sin
# que el controlador tenga nada que ver.
Add-Type -TypeDefinition @"
using System; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Threading;
public static class CpuStall
{
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern UIntPtr SetThreadAffinityMask(IntPtr thread, UIntPtr mask);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    static volatile bool running; static Thread[] threads; static double[] worst;
    public static void Start()
    {
        timeBeginPeriod(1);
        running = true; worst = new double[Environment.ProcessorCount];
        threads = Enumerable.Range(0, worst.Length).Select(core => new Thread(() => Watch(core)) { Priority = ThreadPriority.Highest, IsBackground = true }).ToArray();
        foreach (Thread thread in threads) thread.Start();
    }
    public static int Stop() { running = false; foreach (Thread thread in threads) thread.Join(); return (int)worst.Max(); }
    static void Watch(int core)
    {
        SetThreadAffinityMask(GetCurrentThread(), (UIntPtr)(1UL << core));
        for (long last = Stopwatch.GetTimestamp(); running;)
        {
            Thread.Sleep(1);
            long now = Stopwatch.GetTimestamp();
            worst[core] = Math.Max(worst[core], (now - last) * 1000.0 / Stopwatch.Frequency);
            last = now;
        }
    }
}
"@

function Invoke-Verifier([string[]]$Arguments) {
    & verifier.exe @Arguments
    # 2 significa que hace falta reiniciar.
    if ($LASTEXITCODE -notin 0, 2) { throw "verifier devuelve $LASTEXITCODE." }
}

switch ($Phase) {
    'Sign' {
        $certificate = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=CrkwVirtualAudio pruebas en VM' -CertStoreLocation Cert:\LocalMachine\My
        foreach ($name in 'Root', 'TrustedPublisher') {
            $store = [Security.Cryptography.X509Certificates.X509Store]::new($name, 'LocalMachine')
            $store.Open('ReadWrite'); $store.Add($certificate); $store.Close()
        }
        # La firma no cambia el resumen del .sys que guarda el catálogo.
        foreach ($name in 'sys', 'cat') {
            $signature = Set-AuthenticodeSignature (Join-Path $PSScriptRoot "driver\CrkwVirtualAudio.$name") $certificate -HashAlgorithm SHA256
            if ($signature.Status -ne 'Valid') { throw "No se ha podido firmar el .${name}: $($signature.StatusMessage)" }
        }
    }
    'TestMode' {
        & bcdedit.exe -set TESTSIGNING ON
        if ($LASTEXITCODE) { throw 'No se ha podido activar el modo de prueba.' }
    }
    'Install' {
        Invoke-Console 'estado'
        Invoke-Console 'instalar', '--simular'
        Invoke-Console 'instalar', '--aceptar-controlador-de-prueba'
        Invoke-Console 'instalar' -Expected 4
        Invoke-Console 'dispositivos'
        $ours = @((& $console dispositivos --json | Out-String | ConvertFrom-Json) | ForEach-Object { $_ } | Where-Object isOurs)
        if (($ours.kind | Sort-Object) -join ',' -ne 'Input,Output') { throw "Faltan extremos de sonido: $($ours.name -join ', ')" }
        # Es lo que se lee en Configuración > Sonido y en los demás programas.
        $wrong = @($ours.name) -notmatch '\((\d+- )?CroketWorld Virtual Audio\)$'
        if ($wrong) { throw "Windows no enseña el nombre CroketWorld Virtual Audio: $($wrong -join ', ')" }
    }
    'Microphone' {
        # El mismo permiso que se da en Configuración > Privacidad y seguridad > Micrófono.
        $consent = 'SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
        foreach ($key in "HKLM:\$consent", "HKCU:\$consent", "HKCU:\$consent\NonPackaged") {
            if (-not (Test-Path $key)) { $null = New-Item $key -Force }
            Set-ItemProperty $key -Name Value -Value Allow
        }
    }
    'Sound' {
        # Solo vale una toma limpia. Una con cortes se repite únicamente si se ha medido que la máquina estuvo parada; si no, es un fallo.
        foreach ($take in 1..12) {
            $stamp = Get-Date -Format HHmmss
            $speaker = Join-Path $results "altavoz-$stamp.wav"
            $microphone = Join-Path $results "microfono-$stamp.wav"
            $silence = Join-Path $results "silencio-$stamp.wav"
            Invoke-Console 'grabar', $silence, '--microfono', '--segundos', '2'
            $recordings = @(
                Start-Process $console "grabar `"$speaker`" --segundos 12" -PassThru -NoNewWindow
                Start-Process $console "grabar `"$microphone`" --microfono --segundos 12" -PassThru -NoNewWindow
            )
            $null = $recordings.Handle # Sin esto no se puede leer después el código de salida.
            [CpuStall]::Start()
            # En una máquina lenta, las grabaciones tardan en empezar. Si no llegan a tiempo, el tono sale corto y la prueba falla.
            Start-Sleep -Seconds 5
            Invoke-Console 'tono', '--frecuencia', '1000', '--segundos', '4', '--volumen', '0.25'
            $stall = [CpuStall]::Stop()
            $recordings | Wait-Process -Timeout 60
            if ($recordings.ExitCode | Where-Object { $_ }) { throw 'Ha fallado una grabación.' }

            # El mezclador de Windows añade un ruido de un solo paso (±1 de 32768) al convertir a 16 bits. Más que eso no es silencio.
            $bytes = [IO.File]::ReadAllBytes($silence)
            $loudest = 0
            for ($i = [Text.Encoding]::ASCII.GetString($bytes, 0, 200).IndexOf('data') + 8; $i -lt $bytes.Length; $i += 2) { $loudest = [Math]::Max($loudest, [Math]::Abs([int][BitConverter]::ToInt16($bytes, $i))) }
            "$(Split-Path $silence -Leaf): valor más alto $loudest de 32768"
            if ($loudest -gt 1) { throw 'El micrófono no está en silencio cuando no suena nada.' }
            $bad = @()
            foreach ($file in $speaker, $microphone) {
                $tone = Measure-Tone $file 1000
                "$(Split-Path $file -Leaf): $($tone.seconds) s, pureza $($tone.purity), nivel $($tone.level), cortes $($tone.gaps), saltos $($tone.jumps)"
                if ($tone.seconds -lt 3.95 -or $tone.purity -lt 0.99 -or [Math]::Abs($tone.level - 0.25) -gt 0.0125 -or $tone.gaps -or $tone.jumps) { $bad += Split-Path $file -Leaf }
            }
            "Parada más larga de un núcleo: $stall ms"
            if (-not $bad) { break }
            if ($stall -lt 40) { throw "El tono no llega bien a $($bad -join ', ')." }
            if ($take -eq 12) { throw 'El equipo está demasiado cargado: ninguna toma ha salido limpia.' }
            "Toma $take no válida: el equipo anfitrión ha parado la máquina. Se repite."
            Start-Sleep -Seconds 20
        }
    }    # Las comprobaciones normales (0x209BB) y la de compatibilidad con la integridad de memoria (0x2000000).
    'VerifierOn' { Invoke-Verifier '/flags', '0x020209BB', '/driver', 'CrkwVirtualAudio.sys' }
    'VerifierCheck' {
        $active = & verifier.exe /query | Out-String
        $active
        if ($active -notmatch 'crkwvirtualaudio\.sys') { throw 'Driver Verifier no está vigilando el controlador.' }
    }
    'VerifierOff' { Invoke-Verifier '/reset' }
    { $_ -in 'IntegrityOn', 'IntegrityOff' } {
        # No se exige arranque seguro, porque el modo de prueba obliga a quitarlo.
        $guard = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard'
        $scenario = "$guard\Scenarios\HypervisorEnforcedCodeIntegrity"
        if (-not (Test-Path $scenario)) { $null = New-Item $scenario -Force }
        $enabled = [int]($Phase -eq 'IntegrityOn')
        Set-ItemProperty $guard -Name EnableVirtualizationBasedSecurity -Value $enabled -Type DWord
        Set-ItemProperty $guard -Name RequirePlatformSecurityFeatures -Value 0 -Type DWord
        Set-ItemProperty $scenario -Name Enabled -Value $enabled -Type DWord
    }
    'IntegrityCheck' {
        $status = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard
        $status | Format-List *Properties, SecurityServices*, VirtualizationBasedSecurityStatus, *EnforcementStatus | Out-String
        # Windows solo tiene el proceso «Secure System» cuando el núcleo protegido está en marcha de verdad.
        $secure = Get-Process 'Secure System' -ErrorAction SilentlyContinue
        "Proceso del núcleo protegido: $(if ($secure) { $secure.Id } else { 'no' })"
        if ($status.SecurityServicesRunning -notcontains 2 -or $status.CodeIntegrityPolicyEnforcementStatus -ne 2 -or -not $secure) { throw 'La integridad de memoria está activada, pero no en ejecución.' }
    }
    'Collect' {
        # La carpeta de resultados se crea en la primera fase: solo interesa lo que ha pasado desde entonces.
        $start = (Get-Item $results).CreationTime
        Copy-Item "$env:windir\INF\setupapi.dev.log", "$env:ProgramData\CrkwVirtualAudio\journal.json" $results -ErrorAction SilentlyContinue
        Get-PnpDevice -Class MEDIA, AudioEndpoint -ErrorAction SilentlyContinue | Format-Table Status, Problem, Class, FriendlyName, InstanceId -AutoSize |
            Out-String -Width 220 | Tee-Object (Join-Path $results 'dispositivos.txt')
        foreach ($log in 'System', 'Microsoft-Windows-CodeIntegrity/Operational') {
            Get-WinEvent -FilterHashtable @{ LogName = $log; StartTime = $start; Level = 1, 2, 3 } -ErrorAction SilentlyContinue |
                Format-List TimeCreated, ProviderName, Id, Message | Out-String -Width 220 | Add-Content (Join-Path $results 'eventos.txt') -Encoding UTF8
        }
        $dumps = Get-ChildItem "$env:windir\Minidump", "$env:windir\LiveKernelReports", "$env:windir\MEMORY.DMP" -Recurse -Filter *.dmp -ErrorAction SilentlyContinue |
            Where-Object LastWriteTime -GT $start
        if ($dumps) {
            $dumps | Format-Table FullName, Length, LastWriteTime | Out-String -Width 220 | Tee-Object (Join-Path $results 'volcados.txt')
            throw 'Windows ha creado volcados de memoria durante la prueba.'
        }
    }
    'Uninstall' {
        Invoke-Console 'desinstalar'
        Invoke-Console 'desinstalar'
    }
    # El instalador completo, si se ha dado uno: instala, usa el controlador desde allí y desinstala.
    'Setup' {
        $installer = (Get-Item (Join-Path $PSScriptRoot 'instalador\*.Installer.exe')).FullName
        $target = "$env:ProgramFiles\CroketWorld\CrkwVirtualAudio"
        $installed = Join-Path $target 'crkwaudio.exe'
        $entries = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
        function Get-Trace {
            if (Test-Path $target) { "carpeta $target" }
            Get-ItemProperty $entries -ErrorAction SilentlyContinue | Where-Object DisplayName -Like 'CrkwVirtualAudio*' | ForEach-Object { "entrada $($_.PSChildName)" }
            foreach ($scope in 'Machine', 'User') { if ([Environment]::GetEnvironmentVariable('Path', $scope) -like '*CrkwVirtualAudio*') { "Path de $scope" } }
            Get-ChildItem "$env:ProgramData\Microsoft\Windows\Start Menu", "$env:APPDATA\Microsoft\Windows\Start Menu", "$env:PUBLIC\Desktop", "$env:USERPROFILE\Desktop" -Recurse -Filter 'CrkwVirtualAudio*' -ErrorAction SilentlyContinue | ForEach-Object FullName
        }
        function Invoke-Setup([string]$Program, [string[]]$Arguments) {
            $process = Start-Process $Program $Arguments -PassThru -Wait -NoNewWindow
            if ($process.ExitCode) { throw "El instalador devuelve $($process.ExitCode) con: $Arguments" }
        }
        if (Get-Trace) { throw "Antes de empezar ya hay: $(Get-Trace)" }

        Invoke-Setup $installer '--silent', '--accept-terms'
        "Instalado: $((Get-Trace) -join '; ')"
        if (-not (Test-Path $installed) -or @(Get-Trace).Count -lt 4) { throw 'El instalador no ha dejado todo lo que debía.' }
        # No debe aceptar un controlador de prueba por su cuenta: aquí lo acepta la prueba.
        if (Get-PnpDevice | Where-Object HardwareID -Contains 'ROOT\CrkwVirtualAudio') { throw 'El instalador ha puesto un controlador sin firma de Microsoft.' }
        Copy-Item (Join-Path $PSScriptRoot 'driver\*') (Join-Path $target 'driver') -Force
        & $installed instalar --aceptar-controlador-de-prueba
        if ($LASTEXITCODE) { throw "La consola instalada devuelve $LASTEXITCODE." }

        # Con la orden que queda apuntada en Windows, no con el instalador original.
        $command = (Get-ItemProperty $entries -ErrorAction SilentlyContinue | Where-Object DisplayName -Like 'CrkwVirtualAudio*').QuietUninstallString
        if ($command -notmatch '^"([^"]+)" (.+)$') { throw "La orden de desinstalar no es válida: $command" }
        Invoke-Setup $Matches[1] ($Matches[2] -split ' ')
        # El desinstalador termina de borrarse a sí mismo poco después de cerrarse.
        $limit = (Get-Date).AddMinutes(1)
        while ((Get-Trace) -and (Get-Date) -lt $limit) { Start-Sleep -Seconds 2 }
        if (Get-Trace) { throw "Quedan restos del instalador: $((Get-Trace) -join '; ')" }
        'Desinstalado sin restos.'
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
