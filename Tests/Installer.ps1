param([string]$InstallerPath)
$ErrorActionPreference = 'Stop'
# Model a build machine with a Western ANSI code page. A Unicode BOM takes
# precedence over the fallback encoding, as it does for makensis.
$setupScript = Join-Path $PSScriptRoot '..\Installer\Setup.nsi'
$source = [IO.File]::ReadAllText($setupScript, [Text.Encoding]::GetEncoding(1252))
$launchLabel = [char]0x542F + [string][char]0x52A8 + ' WinApp Craft'
if (!$source.Contains(('!define MUI_FINISHPAGE_RUN_TEXT "{0}"' -f $launchLabel))) {
    throw 'The installer finish-page launch label did not decode correctly.'
}
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
try {
    New-Item -ItemType Directory -Path $stage | Out-Null
    if (!$InstallerPath) {
        & "$PSScriptRoot\..\Installer\build.ps1" $stage
        $InstallerPath = Join-Path $stage 'WinAppCraftSetup.exe'
    }
    $root = Join-Path $stage 'custom install'
    $registration = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\WinAppCraft'
    $key = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\WinAppCraft'
    $hkcu = [Microsoft.Win32.RegistryKey]::OpenBaseKey('CurrentUser', 'Registry32')
    $shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'WinApp Craft.lnk'
    $backup = Join-Path $stage 'registration.reg'
    if ($hkcu.OpenSubKey($key)) {
        reg.exe export $registration $backup /y /reg:32 | Out-Null
        if ($LASTEXITCODE) { throw 'Cannot back up existing uninstall registration' }
    }
    $savedShortcut = Join-Path $stage 'original.lnk'
    if (Test-Path -LiteralPath $shortcut) { Copy-Item -LiteralPath $shortcut $savedShortcut }
    $restore = $true
    foreach ($attempt in 1..2) {
        $arguments = "/quiet `"/dir=$root`""
        if ($attempt -eq 2) {
            # Exercise the handoff when the previous process has already exited.
            $arguments += " /waitpid=$($setup.Id)"
        }
        $setup = Start-Process -FilePath $InstallerPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
        if ($setup.ExitCode) { throw "Installer failed: $($setup.ExitCode)" }
        foreach ($file in 'WinAppCraft.exe','WinAppCraft.dll','WinAppCraft.runtimeconfig.json','release-tag.txt','Uninstall.exe','apps') {
            if (!(Test-Path (Join-Path $root $file))) { throw "Missing $file" }
        }
        $saved = Join-Path $root 'apps\existing\title.txt'
        if ($attempt -eq 1) {
            New-Item -ItemType Directory (Split-Path $saved) | Out-Null
            Set-Content $saved 'existing'
            Set-Content (Join-Path $root 'Platform.exe') 'old launcher'
        } elseif ((Get-Content $saved) -ne 'existing') { throw 'Existing application lost' }
    }
    if (Test-Path (Join-Path $root 'Platform.exe')) { throw 'Upgrade left the old launcher behind' }
    $entry = $hkcu.OpenSubKey($key)
    $launcher = Join-Path $root 'WinAppCraft.exe'
    $uninstaller = Join-Path $root 'Uninstall.exe'
    node "$PSScriptRoot\InstallerIcon.js" $InstallerPath $launcher
    if ($LASTEXITCODE) { throw 'Installer or launcher icon check failed' }
    if (!$entry -or $entry.GetValue('InstallLocation') -ne $root -or
        $entry.GetValue('DisplayIcon') -ne $launcher -or
        $entry.GetValue('UninstallString') -ne ('"{0}"' -f $uninstaller)) {
        throw 'Windows uninstall registration is missing or incorrect'
    }
    $entry.Close()
    if (!(Test-Path -LiteralPath $shortcut)) { throw 'Start menu shortcut missing' }
    if ((New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath -ne $launcher) {
        throw 'Start menu shortcut has the wrong launcher'
    }
    $uninstall = Start-Process -FilePath $uninstaller -ArgumentList '/S' -Wait -PassThru -WindowStyle Hidden
    if ($uninstall.ExitCode) { throw "Uninstaller failed: $($uninstall.ExitCode)" }
    if ((Get-Content -LiteralPath $saved) -ne 'existing') { throw 'Uninstall removed a user app' }
    if ((Get-ChildItem -LiteralPath $root | Where-Object Name -ne 'apps') -or
        $hkcu.OpenSubKey($key) -or (Test-Path -LiteralPath $shortcut)) {
        throw 'Uninstall left platform files, registration or shortcut behind'
    }
} finally {
    if ($restore) {
        $hkcu.DeleteSubKeyTree($key, $false)
        if (Test-Path -LiteralPath $backup) {
            reg.exe import $backup /reg:32 | Out-Null
            if ($LASTEXITCODE) { throw "Cannot restore registration from $backup" }
        }
        if (Test-Path -LiteralPath $savedShortcut) {
            Copy-Item -LiteralPath $savedShortcut $shortcut -Force
        } elseif (Test-Path -LiteralPath $shortcut) {
            Remove-Item -LiteralPath $shortcut
        }
        $hkcu.Close()
    }
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
