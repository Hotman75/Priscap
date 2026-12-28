#Requires -Version 7.4
# Makes an unsigned package for development, that installs next to the one of the Store.
# To install it, as administrator: Add-AppxPackage -AllowUnsigned <package>
Import-Module "$PSScriptRoot/../Common.psm1" -Force
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$kits = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
$makeAppx = Get-Item "$kits\10.*\x64\makeappx.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $makeAppx) { throw "makeappx.exe is missing: install the Windows SDK." }

$build = Get-BuildValues
$output = Join-Path $build.BuildRoot 'packages'
$folder = Join-Path $output 'msix'
Publish-App $folder
Copy-Notices $folder
Copy-Item "$PSScriptRoot/images" $folder -Recurse

$values = @{
    IdentityName         = "$($build.ProductPublisher).$($build.ProductFileName).Dev"
    # Windows only accepts an unsigned package whose publisher carries this identifier.
    IdentityPublisher    = "CN=$($build.ProductPublisher), OID.2.25.311729368913984317654407730594956997722=1"
    Version              = "$($build.ProductVersion).0"
    DisplayName          = "$($build.ProductName) (dev)"
    PublisherDisplayName = $build.ProductPublisher
    Executable           = "$($build.ProductFileName).exe"
}
$manifest = Get-Content "$PSScriptRoot/AppxManifest.xml" -Raw
foreach ($name in $values.Keys) {
    $manifest = $manifest.Replace("{$name}", [Security.SecurityElement]::Escape($values[$name]))
}
Set-Content (Join-Path $folder 'AppxManifest.xml') $manifest

$package = Join-Path $output "$($build.ProductFileName)-$($build.ProductVersion)-win-x64-dev.msix"
& $makeAppx pack /o /d $folder /p $package | Out-Null
Write-Checksum $package
"{0}  {1:N1} MB" -f $package, ((Get-Item $package).Length / 1MB)
