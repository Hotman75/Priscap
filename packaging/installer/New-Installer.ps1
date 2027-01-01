#Requires -Version 7.4
# Makes the installer: for one user, without administrator rights. Needs Inno Setup 7 (https://jrsoftware.org).
param([Parameter(Mandatory)] [string] $Compiler)
Import-Module "$PSScriptRoot/../Common.psm1" -Force
$ErrorActionPreference = 'Stop'

$build = Get-BuildValues
$name = "$($build.ProductFileName)-$($build.ProductVersion)-win-x64-setup"
$output = Join-Path $build.BuildRoot 'packages'
$folder = Join-Path $output $name

Publish-App $folder
Copy-Notices $folder
$license = Join-Path (Split-Path $Compiler) 'license.txt'
Copy-Item $license (Join-Path $folder 'INSTALLER-LICENSE.txt')

$pictures = Join-Path $build.BuildRoot 'installer-pictures'
& "$PSScriptRoot/New-Pictures.ps1" -Icon "$PSScriptRoot/../../assets/app.ico" -Folder $pictures

$values = @{
    AppName = $build.ProductName; AppFileName = $build.ProductFileName; AppVersion = $build.ProductVersion
    AppPublisher = $build.ProductPublisher; AppRepository = $build.ProductRepository
    AppMinWindows = $build.TargetPlatformMinVersion -replace '\.0$'
    Root = Split-Path (Split-Path $PSScriptRoot); Files = $folder; Pictures = $pictures; Output = $output; OutputName = $name
}
& $Compiler /Qp @($values.GetEnumerator() | ForEach-Object { "/D$($_.Key)=$($_.Value)" }) "$PSScriptRoot/installer.iss"

$setup = "$folder.exe"
Write-Checksum $setup
"{0}  {1:N1} MB" -f $setup, ((Get-Item $setup).Length / 1MB)
