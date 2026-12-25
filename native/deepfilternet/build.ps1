param(
    [string]$OutDir = "$PSScriptRoot\..\..\artifacts\native"
)
$ErrorActionPreference = "Stop"

$meta = @{}
Get-Content "$PSScriptRoot\VERSION" | ForEach-Object {
    if ($_ -match '^([^=]+)=(.+)$') { $meta[$matches[1].Trim()] = $matches[2].Trim() }
}

$work = Join-Path $env:TEMP "qound-deepfilternet-$($meta.TAG)"
$repoDir = Join-Path $work "src"
New-Item -ItemType Directory -Force -Path $work, $OutDir | Out-Null

if (-not (Test-Path $repoDir)) {
    git clone --depth 1 --branch $meta.TAG $meta.REPO $repoDir
}

Push-Location (Join-Path $repoDir "libDF")
try {
    cargo build --release --features capi
}
finally {
    Pop-Location
}

$dll = Join-Path $repoDir "target\release\df.dll"
$model = Join-Path $repoDir "models\$($meta.MODEL_FILE)"
if (-not (Test-Path $dll)) { throw "Expected $dll after cargo build." }
Copy-Item $dll (Join-Path $OutDir "df.dll") -Force
if (Test-Path $model) {
    Copy-Item $model (Join-Path $OutDir $meta.MODEL_FILE) -Force
}
Write-Host "Built DeepFilterNet native artifacts into $OutDir"
