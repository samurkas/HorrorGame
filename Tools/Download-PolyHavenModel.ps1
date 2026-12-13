# Downloads a Poly Haven (CC0) model as FBX + its PNG textures into Assets/ThirdParty/PolyHaven/<id>/
# Usage:  .\Tools\Download-PolyHavenModel.ps1 -Ids old_bed_frame,wooden_crate_01 [-Res 1k]
param(
    [Parameter(Mandatory = $true)][string[]]$Ids,
    [string]$Res = "1k"
)

$root = Split-Path -Parent $PSScriptRoot
$total = 0
foreach ($id in $Ids) {
    $dest = Join-Path $root "Assets\ThirdParty\PolyHaven\$id"
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    $files = Invoke-RestMethod "https://api.polyhaven.com/files/$id"
    $fbx = $files.fbx.$Res.fbx
    if ($null -eq $fbx) { Write-Warning "$id has no $Res FBX"; continue }

    $fbxName = Split-Path -Leaf $fbx.url
    curl.exe -s -L -o (Join-Path $dest $fbxName) $fbx.url
    $total += $fbx.size
    foreach ($inc in $fbx.include.PSObject.Properties) {
        $target = Join-Path $dest ($inc.Name -replace '/', '\')
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        curl.exe -s -L -o $target $inc.Value.url
        $total += $inc.Value.size
    }
    Write-Host "OK $id ($fbxName)"
}
Write-Host ("Total ~{0:N1} MB" -f ($total / 1MB))
