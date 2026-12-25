#requires -Version 7.0
$ErrorActionPreference = 'Stop'

# Lee la ISO sin asignarle letra, para que Windows no abra ninguna ventana. Devuelve la imagen de Windows 11 Pro.
function Get-WindowsImageInfo([Parameter(Mandatory)][string]$Iso) {
    $path = (Resolve-Path -LiteralPath $Iso).ProviderPath
    $mounted = (Get-DiskImage -ImagePath $path).Attached
    if (-not $mounted) { $null = Mount-DiskImage -ImagePath $path -Access ReadOnly -NoDriveLetter }
    try {
        $limit = (Get-Date).AddSeconds(20)
        do {
            $volume = Get-DiskImage -ImagePath $path | Get-Volume -ErrorAction SilentlyContinue
            if (-not $volume) { Start-Sleep -Milliseconds 300 }
        } until ($volume -or (Get-Date) -gt $limit)
        if (-not $volume) { throw 'Windows no puede leer la ISO.' }
        $file = 'install.wim', 'install.esd' | ForEach-Object { "$($volume.Path)sources\$_" } |
            Where-Object { [IO.File]::Exists($_) } | Select-Object -First 1
        if (-not $file) { throw 'La ISO no tiene sources\install.wim ni install.esd: no es un disco de instalación de Windows.' }
        $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($file))
        try {
            # Cabecera WIM: la descripción en XML, sin comprimir, está donde dice el campo del byte 72.
            if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(5)) -ne 'MSWIM') { throw 'La imagen de Windows de la ISO no es válida.' }
            $reader.BaseStream.Position = 72
            $size = $reader.ReadInt64() -band 0xFFFFFFFFFFFFFF
            $reader.BaseStream.Position = $reader.ReadInt64()
            [xml]$description = [Text.Encoding]::Unicode.GetString($reader.ReadBytes([int]$size)).Trim([char]0xFEFF, [char]0)
        }
        finally { $reader.Dispose() }
    }
    finally { if (-not $mounted) { $null = Dismount-DiskImage -ImagePath $path } }

    $image = $description.WIM.IMAGE | Where-Object NAME -EQ 'Windows 11 Pro' | Select-Object -First 1
    if (-not $image) { throw "La ISO no trae Windows 11 Pro. Trae: $($description.WIM.IMAGE.NAME -join ', ')." }
    if ($image.WINDOWS.ARCH -ne '9') { throw 'La ISO no es de Windows x64.' }
    [pscustomobject]@{ index = [int]$image.INDEX; language = $image.WINDOWS.LANGUAGES.DEFAULT; build = [int]$image.WINDOWS.VERSION.BUILD }
}

# Crea una ISO con el contenido de una carpeta, usando lo que ya trae Windows (IMAPI). No necesita administrador.
function Export-Disc([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Label) {
    if (-not ('CrkwVmTest.ComStream' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace CrkwVmTest
{
    public static class ComStream
    {
        public static void Save(object source, string path)
        {
            var stream = (IStream)source;
            var buffer = new byte[65536];
            var read = Marshal.AllocHGlobal(4);
            try
            {
                using var file = new FileStream(path, FileMode.CreateNew);
                while (true)
                {
                    stream.Read(buffer, buffer.Length, read);
                    var count = Marshal.ReadInt32(read);
                    if (count == 0) break;
                    file.Write(buffer, 0, count);
                }
            }
            finally { Marshal.FreeHGlobal(read); }
        }
    }
}
'@
    }
    $disc = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
    $disc.FileSystemsToCreate = 3 # ISO 9660 y Joliet
    $disc.FreeMediaBlocks = 0 # Sin límite de tamaño
    $disc.VolumeName = $Label
    $disc.Root.AddTree($Source, $false)
    $image = $disc.CreateResultImage()
    $stream = $image.ImageStream
    [CrkwVmTest.ComStream]::Save($stream, $Path)
    # Hasta soltarlos, IMAPI deja abiertos los archivos de la carpeta y no se pueden borrar.
    foreach ($object in $stream, $image, $disc) { $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($object) }
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
}

# Disco con el archivo de respuestas para instalar Windows sin intervención.
function Export-AnswerDisc([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)]$Image, [Parameter(Mandatory)][pscredential]$Credential) {
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'autounattend.xml'))
    $values = @{ Idioma = $Image.language; Imagen = $Image.index; Usuario = $Credential.UserName; Clave = $Credential.GetNetworkCredential().Password }
    foreach ($name in $values.Keys) { $text = $text.Replace("{{$name}}", [Security.SecurityElement]::Escape($values[$name])) }
    $source = "$Path.tmp"
    $null = New-Item -ItemType Directory $source
    try {
        [IO.File]::WriteAllText((Join-Path $source 'autounattend.xml'), $text)
        Export-Disc -Path $Path -Source $source -Label 'RESPUESTAS'
    }
    finally { Remove-Item $source -Recurse -Force }
}

function Get-RandomCredential {
    $password = 'aA1' + [Security.Cryptography.RandomNumberGenerator]::GetString('ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789', 24)
    [pscredential]::new('pruebas', [Net.NetworkCredential]::new('', $password).SecurePassword)
}

# Lo que se puede saber sin administrador y sin cambiar nada. Devuelve solo lo que falta.
function Get-HostProblem([Parameter(Mandatory)][string]$Folder, [switch]$Reuse) {
    $identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { 'Hace falta una consola de administrador.' }
    if (-not (Get-Service vmms -ErrorAction SilentlyContinue)) { 'Hyper-V no está instalado. Este guion no lo instala.' }
    if (-not (Get-Module -ListAvailable Hyper-V)) { 'Falta el módulo de PowerShell de Hyper-V.' }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { 'Falta el SDK de .NET 11.' }
    $memory = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
    if ($memory -lt 8) { 'Hacen falta 8 GB de memoria libre y hay {0:N1}.' -f $memory }
    if ($Reuse) { return }
    $space = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($Folder)).AvailableFreeSpace / 1GB
    if ($space -lt 80) { 'Hacen falta 80 GB libres para {0} y hay {1:N0}.' -f $Folder, $space }
    if ((Test-Path $Folder) -and (Get-ChildItem $Folder -Force)) {
        "La carpeta $Folder ya existe y no está vacía. Si es de una prueba a medias, límpiala con Remove-TestVm.ps1."
    }
}

# Lo que se prueba en Windows 11. Entre un grupo y el siguiente se reinicia.
function Get-TestPlan([switch]$Setup, [switch]$SetupOnly) {
    if ($SetupOnly) {
        , @('Sign', 'TestMode')
        , @('Setup')
        , @('Clean', 'Collect')
        return
    }
    # Primero sin integridad de memoria, para separar sus fallos de los demás.
    , @('Sign', 'TestMode', 'Microphone', 'IntegrityOff')
    , @('Install', 'Sound')
    , @('Sound', 'VerifierOn')
    , @('Sound', 'VerifierCheck', 'Uninstall', 'Install', 'Uninstall', 'VerifierOff', 'IntegrityOn')
    , @('IntegrityCheck', 'Install', 'Sound')
    , @('IntegrityCheck', 'Sound', 'Uninstall')
    if ($Setup) { , @('Clean', 'Setup') }
    , @('Clean', 'Collect')
}

Export-ModuleMember -Function Get-TestPlan, Export-Disc, Get-WindowsImageInfo, Export-AnswerDisc, Get-RandomCredential, Get-HostProblem
