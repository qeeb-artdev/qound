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
    Write-Host "Cloning DeepFilterNet $($meta.TAG)..."
    git clone --depth 1 --branch $meta.TAG $meta.REPO $repoDir
    if ($LASTEXITCODE -ne 0) { throw "git clone failed for DeepFilterNet." }
}

$manifest = Join-Path $repoDir "libDF\Cargo.toml"
Write-Host "Updating time crate in Cargo.lock for Rust 1.80+ compatibility..."
cargo update --manifest-path $manifest -p time
if ($LASTEXITCODE -ne 0) { throw "cargo update -p time failed for DeepFilterNet." }

Write-Host "Building DeepFilterNet libDF cdylib..."
cargo rustc --manifest-path $manifest --lib --release --no-default-features --features capi --crate-type cdylib
if ($LASTEXITCODE -ne 0) { throw "cargo rustc failed for DeepFilterNet." }

$dll = Join-Path $repoDir "target\release\df.dll"
$model = Join-Path $repoDir "models\$($meta.MODEL_FILE)"
if (-not (Test-Path $dll)) { throw "Expected $dll after cargo build." }
if (-not (Test-Path $model)) { throw "Expected $model in DeepFilterNet checkout." }

Copy-Item $dll (Join-Path $OutDir "df.dll") -Force
Copy-Item $model (Join-Path $OutDir $meta.MODEL_FILE) -Force
Write-Host "Built $(Join-Path $OutDir 'df.dll') ($((Get-Item $dll).Length) bytes) + $($meta.MODEL_FILE) ($((Get-Item $model).Length) bytes)"
