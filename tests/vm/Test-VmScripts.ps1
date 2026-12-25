#requires -Version 7.0
<#
.SYNOPSIS
Prueba los guiones de la máquina virtual sin administrador y sin tocar Hyper-V.
.DESCRIPTION
Los analiza, fabrica ISO pequeñas de mentira y comprueba el disco de respuestas, las comprobaciones previas, la
simulación y las negativas. Usa una carpeta temporal y la borra.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VmTest.psm1') -Force
$work = Join-Path ([IO.Path]::GetTempPath()) "crkwva-$([guid]::NewGuid().ToString('N'))"
$failures = [Collections.Generic.List[string]]::new()

function Assert([bool]$Condition, [string]$What) {
    if ($Condition) { "bien: $What" } else { "MAL: $What"; $script:failures.Add($What) }
}

# Una ISO con una cabecera WIM válida y sin datos.
function Export-FakeIso([string]$Path, [string]$Edition, [string]$Architecture = '9') {
    $source = "$Path.dir"
    $null = New-Item -ItemType Directory -Force (Join-Path $source 'sources')
    $xml = "<WIM><IMAGE INDEX=`"1`"><WINDOWS><ARCH>9</ARCH></WINDOWS><NAME>Windows 11 Home</NAME></IMAGE><IMAGE INDEX=`"6`"><WINDOWS><ARCH>$Architecture</ARCH><LANGUAGES><LANGUAGE>es-ES</LANGUAGE><DEFAULT>es-ES</DEFAULT></LANGUAGES><VERSION><BUILD>26200</BUILD></VERSION></WINDOWS><NAME>$Edition</NAME></IMAGE></WIM>"
    $data = [byte[]](0xFF, 0xFE) + [Text.Encoding]::Unicode.GetBytes($xml)
    $header = [byte[]]::new(208)
    [Text.Encoding]::ASCII.GetBytes('MSWIM').CopyTo($header, 0)
    [BitConverter]::GetBytes([long]$data.Length -bor (2L -shl 56)).CopyTo($header, 72)
    [BitConverter]::GetBytes([long]208).CopyTo($header, 80)
    [IO.File]::WriteAllBytes((Join-Path $source 'sources\install.wim'), [byte[]]($header + $data))
    $disc = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
    $disc.FileSystemsToCreate = 3
    $disc.Root.AddTree($source, $false)
    [CrkwVmTest.ComStream]::Save($disc.CreateResultImage().ImageStream, $Path)
}

function Invoke-Script([string]$Script, [string[]]$Arguments) {
    $text = & (Get-Process -Id $PID).Path -NoProfile -File (Join-Path $PSScriptRoot $Script) @Arguments 2>&1 | Out-String -Width 400
    [pscustomobject]@{ code = $LASTEXITCODE; text = $text }
}

$null = New-Item -ItemType Directory $work
try {
    foreach ($file in Get-ChildItem $PSScriptRoot -Include *.ps1, *.psm1 -Recurse) {
        $errors = $null
        $null = [Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$errors)
        Assert (-not $errors) "$($file.Name) no tiene errores de sintaxis"
    }
    if (Get-Module -ListAvailable PSScriptAnalyzer) {
        $found = @(Invoke-ScriptAnalyzer $PSScriptRoot -Severity Warning, Error)
        $found | ForEach-Object { "$($_.ScriptName):$($_.Line) $($_.RuleName): $($_.Message)" }
        Assert (-not $found) 'PSScriptAnalyzer no encuentra avisos'
    }
    else { 'SIN COMPROBAR: falta PSScriptAnalyzer en este equipo.' }

    $image = [pscustomobject]@{ index = 6; language = 'es-ES'; build = 26200 }
    $credential = Get-RandomCredential
    $password = $credential.GetNetworkCredential().Password
    Assert ($password.Length -eq 27 -and $password -cne (Get-RandomCredential).GetNetworkCredential().Password) 'cada contraseña es larga y distinta'

    $answers = Join-Path $work 'respuestas.iso'
    Export-AnswerDisc -Path $answers -Image $image -Credential $credential
    Assert (-not (Test-Path "$answers.tmp")) 'no queda el archivo de respuestas fuera del disco'
    $null = Mount-DiskImage -ImagePath $answers -Access ReadOnly -NoDriveLetter
    try {
        do { Start-Sleep -Milliseconds 300; $volume = Get-DiskImage -ImagePath $answers | Get-Volume -ErrorAction SilentlyContinue } until ($volume)
        $text = [IO.File]::ReadAllText("$($volume.Path)autounattend.xml")
    }
    finally { $null = Dismount-DiskImage -ImagePath $answers }
    $parsed = [xml]$text
    Assert ($text -notmatch '\{\{' -and $parsed.unattend.settings.Count -eq 3) 'el archivo de respuestas está completo'
    $account = ($parsed.unattend.settings.component | Where-Object { $_.UserAccounts }).UserAccounts.LocalAccounts.LocalAccount
    Assert ($account.Name -eq 'pruebas' -and $account.Password.Value -ceq $password) 'el usuario y la contraseña son los generados'

    $good = Join-Path $work 'pro.iso'; Export-FakeIso $good 'Windows 11 Pro'
    $home11 = Join-Path $work 'home.iso'; Export-FakeIso $home11 'Windows 11 Education'
    $arm = Join-Path $work 'arm.iso'; Export-FakeIso $arm 'Windows 11 Pro' '12'
    $read = Get-WindowsImageInfo $good
    Assert ($read.index -eq 6 -and $read.language -eq 'es-ES' -and $read.build -eq 26200) 'reconoce Windows 11 Pro en la ISO'
    foreach ($case in @($home11, 'no trae Windows 11 Pro'), @($arm, 'no es de Windows x64'), @($answers, 'no es un disco de instalación')) {
        $message = try { $null = Get-WindowsImageInfo $case[0]; '' } catch { $_.Exception.Message }
        Assert ($message -match $case[1]) "rechaza una ISO que $($case[1])"
    }
    Assert (-not (Get-DiskImage -ImagePath $good).Attached) 'no deja ninguna ISO montada'

    $folder = Join-Path $work 'vm'
    $run = Invoke-Script 'Invoke-VmTest.ps1' '-Iso', $good, '-Folder', $folder, '-WhatIf'
    $run.text
    Assert ($run.text -match 'compilación 26200' -and -not (Test-Path $folder)) 'la simulación lee la ISO y no crea nada'
    $run = Invoke-Script 'Invoke-VmTest.ps1' '-Folder', $folder, '-WhatIf'
    Assert ($run.code -eq 1 -and $run.text -match 'Falta -Iso') 'la simulación avisa si falta la ISO'
    $run = Invoke-Script 'Invoke-VmTest.ps1' '-Folder', $folder
    Assert ($run.code -ne 0 -and $run.text -match 'No se ha cambiado nada' -and -not (Test-Path $folder)) 'sin lo necesario se niega antes de tocar nada'

    $null = New-Item -ItemType Directory $folder
    Set-Content (Join-Path $folder 'ajeno.txt') 'x'
    $run = Invoke-Script 'Invoke-VmTest.ps1' '-Iso', $good, '-Folder', $folder, '-WhatIf'
    Assert ($run.code -eq 1 -and $run.text -match 'no está vacía') 'no usa una carpeta con archivos ajenos'
    $run = Invoke-Script 'Remove-TestVm.ps1' '-Folder', $folder
    Assert ($run.code -ne 0 -and (Test-Path (Join-Path $folder 'ajeno.txt'))) 'la limpieza no borra una carpeta que no es suya'
    '{"name":"x","vmId":null,"vmmsWasRunning":false,"ready":false}' | Set-Content (Join-Path $folder 'estado.json')
    $run = Invoke-Script 'Remove-TestVm.ps1' '-Folder', $folder, '-WhatIf'
    Assert ($run.code -eq 0 -and (Get-ChildItem $folder).Count -eq 2) 'la limpieza simulada no borra nada'
}
finally { Remove-Item $work -Recurse -Force }
if ($failures.Count) { throw "Fallan $($failures.Count) comprobaciones." }
'Todo bien.'
