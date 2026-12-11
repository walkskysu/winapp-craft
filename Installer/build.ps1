param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\dist'))
$ErrorActionPreference = 'Stop'
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
try {
    $payload = Join-Path $stage 'platform'
    dotnet publish (Join-Path $PSScriptRoot '..\Platform\Platform.csproj') -c Release -o $payload -p:UseAppHost=true
    if ($LASTEXITCODE) { throw 'Platform publish failed' }
    $releaseTag = if ($env:RELEASE_TAG) { $env:RELEASE_TAG } else { '0.0.0' }
    Set-Content (Join-Path $payload 'release-tag.txt') $releaseTag -Encoding UTF8
    $compiler = (Get-Command makensis.exe -ErrorAction SilentlyContinue).Source
    if (!$compiler) {
        $compiler = @(
            "${env:ProgramFiles(x86)}\NSIS\makensis.exe"
            "$env:ProgramFiles\NSIS\makensis.exe"
            "$env:LOCALAPPDATA\tauri\NSIS\makensis.exe"
        ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
    if (!$compiler) { throw 'Install NSIS 3 or add makensis.exe to PATH.' }
    $out = New-Item -ItemType Directory -Force $OutputDirectory
    # Delete only published files on uninstall. User-created apps share the install tree.
    $cleanup = Join-Path $stage 'cleanup.nsh'
    $commands = foreach ($entry in Get-ChildItem -LiteralPath $payload -Recurse | Sort-Object FullName -Descending) {
        $relative = $entry.FullName.Substring($payload.Length + 1).Replace('$','$$')
        $verb = if ($entry.PSIsContainer) { 'RMDir' } else { 'Delete' }
        '{0} "$INSTDIR\{1}"' -f $verb, $relative
    }
    Set-Content -LiteralPath $cleanup -Value $commands -Encoding UTF8
    & $compiler /V2 "/DPAYLOAD=$payload" "/DCLEANUP=$cleanup" "/DOUTPUT=$($out.FullName)\WinAppCraftSetup.exe" (Join-Path $PSScriptRoot 'Setup.nsi')
    if ($LASTEXITCODE) { throw 'Installer compilation failed' }
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
