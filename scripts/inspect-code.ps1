#!/usr/bin/env pwsh
# JetBrains code inspection on Windows, the same as inspect-code.sh: fails when it reports anything at SUGGESTION level
# or above.
#   ./scripts/inspect-code.ps1            build + inspect
#   ./scripts/inspect-code.ps1 -NoBuild   inspect the last build
param([switch]$NoBuild)

if (-not (Get-Command jb -ErrorAction SilentlyContinue)) {
    Write-Host 'jb not found - install: dotnet tool install -g JetBrains.ReSharper.GlobalTools'
    Write-Host '(and make sure ~/.dotnet/tools is on PATH)'
    exit 1
}

# What is left out, and why, is in inspect-code.sh; this script reads the list from there.
$excluded = (Select-String -Path (Join-Path $PSScriptRoot 'inspect-code.sh') -Pattern '^excluded\+?="(.+)"$' |
    ForEach-Object { $_.Matches[0].Groups[1].Value }) -join ''
if (-not $excluded) {
    Write-Host 'The list excluded="..." was not found in inspect-code.sh.'
    exit 1
}

$report = [IO.Path]::GetTempFileName()
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if (-not $NoBuild) {
        dotnet build Shipment.slnx --nologo -v q
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    jb inspectcode Shipment.slnx --no-build --format=Text --severity=SUGGESTION "--exclude=$excluded" "--output=$report" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "jb inspectcode failed (exit code $LASTEXITCODE)."
        exit $LASTEXITCODE
    }

    $issues = @(Select-String -Path $report -Pattern '\.(cs|razor)(:[0-9]+ |: )').Count
    if ($issues -gt 0) {
        Get-Content $report
        Write-Host ''
        Write-Host "$issues code inspection issue(s) - fix them (Rider: Code | Inspect Code shows the same list)."
        exit 1
    }
    Write-Host 'Code inspection: no issues.'
}
finally {
    Pop-Location
    Remove-Item $report -ErrorAction SilentlyContinue
}
