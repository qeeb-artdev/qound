param(
    [string]$OutDir = "$PSScriptRoot\..\..\artifacts\native"
)
$ErrorActionPreference = "Stop"

$meta = @{}
Get-Content "$PSScriptRoot\VERSION" | ForEach-Object {
    if ($_ -match '^([^=]+)=(.+)$') { $meta[$matches[1].Trim()] = $matches[2].Trim() }
}

$work = Join-Path $env:TEMP "qound-rnnoise-$($meta.VERSION)"
$tarball = Join-Path $work "rnnoise.tar.gz"
$srcRoot = Join-Path $work "src"
$buildDir = Join-Path $work "build"

New-Item -ItemType Directory -Force -Path $work, $srcRoot, $OutDir | Out-Null

if (-not (Test-Path $tarball)) {
    Write-Host "Downloading RNNoise $($meta.VERSION)..."
    Invoke-WebRequest -Uri $meta.URL -OutFile $tarball
}

$hash = (Get-FileHash -Algorithm SHA256 -Path $tarball).Hash.ToLowerInvariant()
if ($hash -ne $meta.SHA256.ToLowerInvariant()) {
    throw "SHA-256 mismatch for RNNoise tarball: expected $($meta.SHA256), got $hash"
}

if (Test-Path $srcRoot) { Remove-Item -Recurse -Force $srcRoot }
New-Item -ItemType Directory -Force -Path $srcRoot | Out-Null
tar -xzf $tarball -C $srcRoot
$extracted = Get-ChildItem -Directory $srcRoot | Select-Object -First 1

cmake -S $PSScriptRoot -B $buildDir -G "Ninja" -DCMAKE_C_COMPILER=clang-cl -DCMAKE_BUILD_TYPE=Release "-DRNNOISE_SRC_DIR=$($extracted.FullName)"
if ($LASTEXITCODE -ne 0) { throw "CMake configure failed for RNNoise." }
cmake --build $buildDir --config Release
if ($LASTEXITCODE -ne 0) { throw "CMake build failed for RNNoise." }

$dll = Join-Path $buildDir "rnnoise.dll"
if (-not (Test-Path $dll)) { throw "Expected $dll after RNNoise build." }
Copy-Item $dll (Join-Path $OutDir "rnnoise.dll") -Force
Write-Host "Built $(Join-Path $OutDir 'rnnoise.dll') ($((Get-Item $dll).Length) bytes)"
