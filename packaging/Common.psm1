$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$Root = Split-Path $PSScriptRoot
$Shell = Join-Path $Root 'src/WindowsShell/WindowsShell.csproj'

# Reads the values the build itself uses, so that a script never repeats them.
function Get-BuildValues {
    $names = 'ProductName', 'ProductFileName', 'ProductPublisher', 'ProductRepository', 'ProductVersion', 'BuildRoot', 'TargetPlatformMinVersion'
    $json = dotnet msbuild $Shell "-getProperty:$($names -join ',')" | Out-String | ConvertFrom-Json
    $json.Properties
}

# Publishes the app as one file into an empty folder.
function Publish-App([string] $Folder) {
    if (Test-Path $Folder) { Remove-Item $Folder -Recurse -Force }
    dotnet publish $Shell -c Release -o $Folder --nologo -v quiet | Out-Host
    $files = @(Get-ChildItem $Folder -Recurse -File)
    if ($files.Count -ne 1) { throw "Expected a single file, found: $($files.Name -join ', ')" }
}

function Copy-Notices([string] $Folder) {
    Copy-Item (Join-Path $Root 'LICENSE') (Join-Path $Folder 'LICENSE.txt')
    Copy-Item (Join-Path $Root 'THIRD-PARTY-NOTICES.md') $Folder
}

# Writes the checksum next to a file, in the format that sha256sum reads.
function Write-Checksum([string] $File) {
    $hash = (Get-FileHash $File -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content "$File.sha256" "$hash  $(Split-Path $File -Leaf)"
}

Export-ModuleMember -Function Get-BuildValues, Publish-App, Copy-Notices, Write-Checksum
