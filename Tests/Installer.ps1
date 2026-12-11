$ErrorActionPreference = 'Stop'
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
try {
    & "$PSScriptRoot\..\Installer\build.ps1" $stage
    $root = Join-Path $stage 'custom install'
    foreach ($attempt in 1..2) {
        $setup = Start-Process -FilePath (Join-Path $stage 'WinAppCraftSetup.exe') -ArgumentList "/quiet `"/dir=$root`"" -WindowStyle Hidden -Wait -PassThru
        if ($setup.ExitCode) { throw "Installer failed: $($setup.ExitCode)" }
        foreach ($file in 'Platform.exe','Platform.dll','Platform.runtimeconfig.json','apps') {
            if (!(Test-Path (Join-Path $root $file))) { throw "Missing $file" }
        }
        $saved = Join-Path $root 'apps\existing\title.txt'
        if ($attempt -eq 1) {
            New-Item -ItemType Directory (Split-Path $saved) | Out-Null
            Set-Content $saved 'existing'
        } elseif ((Get-Content $saved) -ne 'existing') { throw 'Existing application lost' }
    }
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
