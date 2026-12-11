param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\dist'))
$ErrorActionPreference = 'Stop'
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
try {
    $payload = Join-Path $stage 'platform'
    dotnet publish (Join-Path $PSScriptRoot '..\Platform\Platform.csproj') -c Release -o $payload -p:UseAppHost=true
    if ($LASTEXITCODE) { throw 'Platform publish failed' }
    $releaseTag = if ($env:RELEASE_TAG) { $env:RELEASE_TAG } else { '0.0.0' }
    Set-Content (Join-Path $payload 'release-tag.txt') $releaseTag -Encoding UTF8
    $archive = Join-Path $stage 'platform.zip'
    Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $archive
    $out = New-Item -ItemType Directory -Force $OutputDirectory
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $compiler /nologo /target:winexe /reference:System.IO.Compression.dll /reference:System.Windows.Forms.dll "/resource:$archive,platform.zip" "/out:$($out.FullName)\WinAppCraftSetup.exe" (Join-Path $PSScriptRoot 'Setup.cs')
    if ($LASTEXITCODE) { throw 'Installer compilation failed' }
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
