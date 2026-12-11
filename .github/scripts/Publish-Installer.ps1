param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][ValidateSet('push', 'release')][string]$Event
)
$asset = './dist/WinAppCraftSetup.exe'
if ($Event -eq 'push') {
    gh release view --repo $env:GITHUB_REPOSITORY -- $Tag *> $null
    if ($LASTEXITCODE -ne 0) {
        gh release create --repo $env:GITHUB_REPOSITORY --verify-tag --prerelease --title $Tag --generate-notes -- $Tag $asset
        if ($LASTEXITCODE -ne 0) { throw "Could not create prerelease for $Tag" }
        return
    }
}
gh release upload --repo $env:GITHUB_REPOSITORY --clobber -- $Tag $asset
if ($LASTEXITCODE -ne 0) { throw "Could not upload installer for $Tag" }
