#requires -Version 7.0
<#
.SYNOPSIS
Compila el controlador para x64, comprueba el INF y crea el catálogo, todo sin firmar.
.DESCRIPTION
Restaura el WDK y el SDK oficiales de nuget.org en driver\packages. No instala nada en el equipo,
no firma y no toca los almacenes de certificados.
.PARAMETER Configuration
Configuraciones que se compilan.
.PARAMETER Analyze
Ejecuta también el análisis de código para controladores.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string[]]$Configuration = @('Release'),
    [switch]$Analyze
)

$ErrorActionPreference = 'Stop'
$driver = Join-Path (Split-Path $PSScriptRoot) 'driver'
$packages = Join-Path $driver 'packages'

[xml]$config = Get-Content (Join-Path $driver 'packages.config') -Raw
foreach ($package in $config.packages.package) {
    $folder = Join-Path $packages "$($package.id).$($package.version)"
    if (Test-Path (Join-Path $folder '.complete')) { continue }
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    $id = $package.id.ToLowerInvariant()
    $null = New-Item -ItemType Directory -Force $packages
    $file = Join-Path $packages "$id.$($package.version).zip"
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/$($package.version)/$id.$($package.version).nupkg" -OutFile $file
    [IO.Compression.ZipFile]::ExtractToDirectory($file, $folder)
    Remove-Item $file
    $null = New-Item -ItemType File (Join-Path $folder '.complete')
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$studio = & $vswhere -latest -products * -requires Component.Microsoft.Windows.DriverKit -property installationPath
if (-not $studio) { throw 'Falta Visual Studio con el componente «Windows Driver Kit» (Component.Microsoft.Windows.DriverKit).' }
$msbuild = Join-Path $studio 'MSBuild\Current\Bin\amd64\MSBuild.exe'

foreach ($name in $Configuration) {
    $options = @((Join-Path $driver 'src\CrkwVirtualAudio.vcxproj'), '-nologo', '-v:minimal', '-m', "-p:Configuration=$name", '-p:Platform=x64')
    if ($Analyze) { $options += '-p:RunCodeAnalysis=true', '-t:Rebuild' }
    & $msbuild @options
    if ($LASTEXITCODE) { throw "No se ha podido compilar el controlador en $name." }
}
