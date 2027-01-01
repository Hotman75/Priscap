#Requires -Version 7.4
# Draws the two pictures of the installer from the icon of the app.
param([Parameter(Mandatory)] [string] $Icon, [Parameter(Mandatory)] [string] $Folder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing.Common

function Save-Picture([string] $Name, [int] $Width, [int] $Height, [int] $LogoSize, [Drawing.Color] $Back) {
    $picture = [Drawing.Bitmap]::new($Width, $Height)
    $canvas = [Drawing.Graphics]::FromImage($picture)
    $canvas.InterpolationMode = 'HighQualityBicubic'
    $canvas.Clear($Back)
    $canvas.DrawImage($logo, [int](($Width - $LogoSize) / 2), [int](($Height - $LogoSize) / 2), $LogoSize, $LogoSize)
    $picture.Save((Join-Path $Folder $Name), [Drawing.Imaging.ImageFormat]::Png)
    $canvas.Dispose()
    $picture.Dispose()
}

$null = New-Item $Folder -ItemType Directory -Force
$logo = [Drawing.Icon]::new((Resolve-Path $Icon).Path, 256, 256).ToBitmap()
Save-Picture 'small.png' 174 174 174 ([Drawing.Color]::Transparent)
Save-Picture 'side.png' 492 942 256 ([Drawing.Color]::FromArgb(16, 17, 19))
