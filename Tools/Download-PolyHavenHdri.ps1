# Downloads a Poly Haven (CC0) HDRI (2K .exr) into Assets/ThirdParty/PolyHaven/HDRI/ .
# Usage: ./Download-PolyHavenHdri.ps1 -Id dikhololo_night
param(
    [Parameter(Mandatory = $true)][string]$Id,
    [string]$Res = "2k"
)
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root "Assets/ThirdParty/PolyHaven/HDRI"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$files = Invoke-RestMethod "https://api.polyhaven.com/files/$Id"
$entry = $files.hdri.$Res.exr
if (-not $entry) { Write-Warning "$Id has no exr at $Res"; return }
$out = Join-Path $dir ("{0}_{1}.exr" -f $Id, $Res)
Invoke-WebRequest -Uri $entry.url -OutFile $out -UseBasicParsing
Write-Output "downloaded $out"
