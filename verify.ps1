#!/usr/bin/env pwsh
# Proof commands of the specs on Windows: ./verify.ps1 <group> | ./verify.ps1 all
# The groups and what each one proves are listed in the bash script verify; this one reads them from there.
param([Parameter(Position = 0)][string]$Name)

$line = Select-String -Path (Join-Path $PSScriptRoot 'verify') -Pattern '^groups=\((.+)\)$'
if (-not $line) {
    Write-Host 'The list groups=(...) was not found in the file verify.'
    exit 1
}
$groups = $line.Matches[0].Groups[1].Value -split '\s+'

if ($Name -notin ($groups + 'all')) {
    if ($Name) { Write-Host "unknown group '$Name'" }
    Write-Host "usage: ./verify.ps1 <$($groups -join '|')|all>"
    exit 2
}

Push-Location $PSScriptRoot
try {
    docker info *> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Docker is not running - the tests start PostgreSQL in a container (Testcontainers).'
        exit 1
    }

    dotnet build tests/Shipment.Tests --nologo -v q
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    # Exit code 8 of the test platform = no test matched: a group without tests is a failure, not a pass.
    $arguments = @('test', '--project', 'tests/Shipment.Tests', '--no-build')
    if ($Name -ne 'all') { $arguments += '--', '--filter-trait', "verify=$Name" }
    dotnet @arguments
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
