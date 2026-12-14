# Downloads an ambientCG (CC0) PBR texture set (2K jpg) and keeps only Color, NormalGL,
# Roughness (and Opacity if present) in Assets/ThirdParty/AmbientCG/<id>/ .
# Usage: ./Download-AmbientCG.ps1 -Id Fabric026
param(
    [Parameter(Mandatory = $true)][string]$Id,
    [string]$Res = "2K-JPG"
)
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root "Assets/ThirdParty/AmbientCG/$Id"
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("acg_" + $Id + "_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $dir, $tmp | Out-Null
$zip = Join-Path $tmp "$Id.zip"
Invoke-WebRequest -Uri "https://ambientcg.com/get?file=${Id}_$Res.zip" -OutFile $zip -UseBasicParsing
Expand-Archive -Path $zip -DestinationPath (Join-Path $tmp "x") -Force
Get-ChildItem (Join-Path $tmp "x") -File | Where-Object { $_.Name -match '_(Color|NormalGL|Roughness|Opacity)\.jpg$' } |
    ForEach-Object { Copy-Item $_.FullName (Join-Path $dir $_.Name) -Force; Write-Output "kept $($_.Name)" }
Remove-Item $tmp -Recurse -Force
