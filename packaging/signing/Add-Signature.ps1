#Requires -Version 7.4
# Signs a package: writes a .sig file next to it, to publish with it. Asks for the password of the key.
param([Parameter(Mandatory)] [string] $Package, [Parameter(Mandatory)] [string] $PrivateKeyFile, [securestring] $Password)
$ErrorActionPreference = 'Stop'

if (-not $Password) { $Password = Read-Host 'Password of the private key' -AsSecureString }
$key = [Security.Cryptography.ECDsa]::Create()
$key.ImportFromEncryptedPem((Get-Content $PrivateKeyFile -Raw), [Net.NetworkCredential]::new('', $Password).Password)
$file = Get-Item $Package
$hash = (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant()
# The same text as in PackageSignature: the name carries the version.
$text = [Text.Encoding]::UTF8.GetBytes("$($file.Name)`n$hash`n")
Set-Content "$file.sig" ([Convert]::ToBase64String($key.SignData($text, [Security.Cryptography.HashAlgorithmName]::SHA256)))

$public = [xml](Get-Content "$PSScriptRoot/../../build/Product.props") | ForEach-Object { $_.Project.PropertyGroup.ProductUpdateKey }
if ($public -ne [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())) { Write-Warning 'This is not the key that the app of this repository trusts.' }
"$file.sig"
