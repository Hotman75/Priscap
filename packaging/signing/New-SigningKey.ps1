#Requires -Version 7.4
# Makes the pair of keys that proves where the packages come from. To run once.
# The private key stays out of the repository. Whoever has it can publish a version that the app accepts,
# and without it the copies already installed accept no new version: keep a backup.
param([Parameter(Mandatory)] [string] $PrivateKeyFile, [securestring] $Password)
$ErrorActionPreference = 'Stop'

$path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PrivateKeyFile)
$repository = [IO.Path]::GetFullPath("$PSScriptRoot/../..") + [IO.Path]::DirectorySeparatorChar
if ($path.StartsWith($repository, 'OrdinalIgnoreCase')) { throw 'Keep the private key out of the repository.' }
if (Test-Path $path) { throw "This file exists already: $path" }

if (-not $Password) { $Password = Read-Host 'Password that protects the private key' -AsSecureString }
$plain = [Net.NetworkCredential]::new('', $Password).Password
if ($plain.Length -lt 12) { throw 'Choose at least 12 characters.' }
$key = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$protection = [Security.Cryptography.PbeParameters]::new('Aes256Cbc', 'SHA256', 600000)
Set-Content $path $key.ExportEncryptedPkcs8PrivateKeyPem($plain, $protection)
'Private key: {0}' -f $path
'Public key, for ProductUpdateKey in build/Product.props:'
[Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())
