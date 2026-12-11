$ErrorActionPreference = 'Stop'
$tag = 'v0.2.0-rc.1'
function gh {
    [void]$calls.Add(($args -join ' '))
    $global:LASTEXITCODE = 0
    if ($args[1] -eq 'view' -and !$exists) { $global:LASTEXITCODE = 1 }
}

foreach ($eventName in 'push', 'release') {
    foreach ($exists in $false, $true) {
        $calls = New-Object System.Collections.ArrayList
        $env:GITHUB_REPOSITORY = 'example/project'
        & "$PSScriptRoot/../.github/scripts/Publish-Installer.ps1" -Tag $tag -Event $eventName
        $expected = if ($eventName -eq 'push' -and !$exists) {
            "release create --repo example/project --verify-tag --prerelease --title $tag --generate-notes $tag ./dist/WinAppCraftSetup.exe"
        } else {
            "release upload --repo example/project --clobber $tag ./dist/WinAppCraftSetup.exe"
        }
        if (($calls[-1] -join ' ') -ne $expected) { throw "Got [$($calls[-1] -join ' ')]. Unexpected publish command for $eventName (existing release: $exists)" }
    }
}
