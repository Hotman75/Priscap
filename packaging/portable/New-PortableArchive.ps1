#Requires -Version 7.4
# Makes the archive that runs without installation: unzip it, start the program.
Import-Module "$PSScriptRoot/../Common.psm1" -Force
$ErrorActionPreference = 'Stop'

$build = Get-BuildValues
$name = "$($build.ProductFileName)-$($build.ProductVersion)-win-x64-portable"
$output = Join-Path $build.BuildRoot 'packages'
$folder = Join-Path $output $name

Publish-App $folder
Copy-Notices $folder
# This file makes the app keep its data next to itself.
Copy-Item "$PSScriptRoot/portable.txt" $folder

$archive = "$folder.zip"
Compress-Archive -Path $folder -DestinationPath $archive -CompressionLevel Optimal -Force
Write-Checksum $archive
"{0}  {1:N1} MB" -f $archive, ((Get-Item $archive).Length / 1MB)
