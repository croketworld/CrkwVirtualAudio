#requires -Version 7.0
<#
.SYNOPSIS
Pruebas del controlador que no necesitan instalarlo.
.DESCRIPTION
Compila y ejecuta en modo usuario las pruebas del búfer del cable, con AddressSanitizer.
Si el controlador ya está compilado, comprueba también el INF con InfVerif y las secciones del binario.
No carga ni instala nada.
.PARAMETER Configuration
Compilación del controlador que se comprueba.
#>
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$driver = Join-Path (Split-Path $PSScriptRoot) 'driver'
$output = Join-Path $driver 'obj\tests'
$null = New-Item -ItemType Directory -Force $output

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$studio = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $studio) { throw 'Faltan las herramientas de C++ para x64 de Visual Studio.' }
$vcvars = Join-Path $studio 'VC\Auxiliary\Build\vcvars64.bat'
$sources = "`"$driver\tests\cablebuffer_tests.cpp`" `"$driver\src\cablebuffer.cpp`""
$batch = Join-Path $output 'build.cmd'
Set-Content $batch -Encoding oem -Value @"
@call "$vcvars" >nul 2>nul
@cl /nologo /std:c++17 /EHsc /W4 /WX /O2 /Zi /fsanitize=address $sources /Fe"$output\cablebuffer_tests.exe" /Fo"$output\\" /Fd"$output\\"
@if errorlevel 1 exit /b 1
@"$output\cablebuffer_tests.exe"
"@
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE) { throw 'Fallan las pruebas del búfer del cable.' }

$binary = Join-Path $driver "bin\$Configuration\CrkwVirtualAudio.sys"
if (-not (Test-Path $binary)) { 'Controlador sin compilar: no se comprueban el INF ni el binario.'; return }

$inf = Join-Path $driver "bin\$Configuration\CrkwVirtualAudio\CrkwVirtualAudio.inf"
$infverif = Get-ChildItem (Join-Path $driver 'packages') -Recurse -Filter infverif.exe | Where-Object FullName -Match '\\x64\\' | Select-Object -First 1
if (-not $infverif) { throw 'No se encuentra InfVerif en los paquetes restaurados.' }
& $infverif.FullName /v /w $inf
if ($LASTEXITCODE) { throw 'InfVerif encuentra errores en el INF.' }

# Integridad de memoria: ninguna sección puede ser a la vez ejecutable y modificable, y deben ir alineadas a página.
$image = [IO.File]::ReadAllBytes($binary)
$pe = [BitConverter]::ToInt32($image, 0x3C)
$count = [BitConverter]::ToUInt16($image, $pe + 6)
$table = $pe + 24 + [BitConverter]::ToUInt16($image, $pe + 20)
if ([BitConverter]::ToUInt32($image, $pe + 24 + 32) % 4096) { throw 'Las secciones no están alineadas a página.' }
for ($i = 0; $i -lt $count; $i++) {
    $section = $table + 40 * $i
    $name = [Text.Encoding]::ASCII.GetString($image, $section, 8).Trim([char]0)
    $flags = [BitConverter]::ToUInt32($image, $section + 36)
    if (($flags -band 0x20000000) -and ($flags -band 0x80000000L)) { throw "La sección $name es ejecutable y modificable." }
}
"Binario: $count secciones, ninguna ejecutable y modificable."
