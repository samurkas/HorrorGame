# Downloads a Poly Haven (CC0) PBR texture set (2K jpg: diffuse, normal GL, roughness) into
# Assets/ThirdParty/PolyHaven/<id>/ . Usage: ./Download-PolyHavenTexture.ps1 -Id old_wooden_floor_02
param(
    [Parameter(Mandatory = $true)][string]$Id,
    [string]$Res = "2k"
)
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root "Assets/ThirdParty/PolyHaven/$Id"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$files = Invoke-RestMethod "https://api.polyhaven.com/files/$Id"
$maps = @{ "Diffuse" = "diff"; "nor_gl" = "nor"; "Rough" = "rough" }
foreach ($key in $maps.Keys) {
    $entry = $files.$key.$Res.jpg
    if (-not $entry) { Write-Warning "$Id has no $key at $Res"; continue }
    $out = Join-Path $dir ("{0}_{1}_{2}.jpg" -f $Id, $maps[$key], $Res)
    Invoke-WebRequest -Uri $entry.url -OutFile $out -UseBasicParsing
    Write-Output "downloaded $out"
}
