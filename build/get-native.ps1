param(
    [string]$RunId = "",
    [string]$OutDir = "$PSScriptRoot\..\artifacts\native"
)
$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

if ([string]::IsNullOrWhiteSpace($RunId)) {
    $RunId = (gh run list --workflow "build.yml" --status success --limit 1 --json databaseId --jq ".[0].databaseId")
}

if ([string]::IsNullOrWhiteSpace($RunId)) {
    throw "No successful Build and test workflow run found. Pass -RunId <id> or trigger CI first."
}

Write-Host "Downloading qound-native artifact from workflow run $RunId into $OutDir..."
gh run download $RunId --name qound-native --dir $OutDir
Get-ChildItem $OutDir | Format-Table Name, Length
