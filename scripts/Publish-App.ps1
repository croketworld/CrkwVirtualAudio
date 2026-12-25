#requires -Version 7.0
<#
.SYNOPSIS
Deja la aplicación, la consola y el controlador juntos en artifacts\app.
.DESCRIPTION
No firma ni instala nada. Si el controlador no está compilado, lo compila antes.
.PARAMETER SelfContained
Incluye .NET y Windows App Runtime: ocupa más, pero no hay que instalarlos.
#>
[CmdletBinding()]
param(
    [string]$Output = (Join-Path (Split-Path $PSScriptRoot) 'artifacts\app'),
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not (Test-Path (Join-Path $root 'driver\bin\Release\CrkwVirtualAudio\CrkwVirtualAudio.sys'))) {
    & (Join-Path $PSScriptRoot 'Build-Driver.ps1') -Configuration Release
}

dotnet publish (Join-Path $root 'src\CrkwVirtualAudio.App') -c Release -o $Output -v quiet -nologo `
    "-p:SelfContained=$SelfContained" "-p:WindowsAppSDKSelfContained=$SelfContained"
if ($LASTEXITCODE) { throw 'No se ha podido publicar la aplicación.' }
Copy-Item (Join-Path $root 'LICENSE') $Output
Copy-Item (Join-Path $root 'driver\LICENSE') (Join-Path $Output 'driver\LICENSE')
$missing = 'CrkwVirtualAudio.exe', 'crkwaudio.exe', 'driver\CrkwVirtualAudio.inf', 'driver\CrkwVirtualAudio.cat', 'driver\CrkwVirtualAudio.sys' |
    Where-Object { -not (Test-Path (Join-Path $Output $_)) }
if ($missing) { throw "Falta en la salida: $($missing -join ', ')" }
"Publicado en $Output"
