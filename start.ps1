#!/usr/bin/env pwsh
# The local stack on Docker Compose (ADR 0003). Keep in step with start.sh.
#   ./start.ps1 build         build the images
#   ./start.ps1 start         start everything and wait until it is ready (builds missing images)
#   ./start.ps1 stop          stop and remove the containers; the data stays
#   ./start.ps1 clean [-y]    stop and delete the data (volumes) and the built images; asks first, -y does not
param(
    [Parameter(Position = 0)][string]$Command,
    [Alias('y')][switch]$Yes
)

if ($Command -notin 'build', 'start', 'stop', 'clean' -or ($Yes -and $Command -ne 'clean')) {
    Write-Host 'usage: ./start.ps1 <build|start|stop|clean [-y]>'
    exit 2
}

# Ports come from .env only: Compose would prefer a variable of the shell, such as another project's POSTGRES_PORT.
# The script runs in the caller's session, so the variables are put back at the end.
$ports = 'SHIPMENT_PORT', 'POSTGRES_PORT', 'RABBITMQ_PORT', 'RABBITMQ_UI_PORT'
$saved = @{}
foreach ($name in $ports) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }

$exitCode = 0
Push-Location $PSScriptRoot
try {
    foreach ($name in $ports) { [Environment]::SetEnvironmentVariable($name, $null) }

    docker info *> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Docker is not running.'
        exit 1
    }

    # Compose reads SHIPMENT_PASSWORD from .env in every command, also in down.
    if (-not (Test-Path .env)) {
        Copy-Item .env.sample .env -ErrorAction Stop
        Write-Host 'Created .env from .env.sample.'
    }

    switch ($Command) {
        'build' {
            docker compose build
            $exitCode = $LASTEXITCODE
        }
        'start' {
            docker compose up -d --wait
            $exitCode = $LASTEXITCODE
            docker compose ps -a
            if ($exitCode -ne 0) {
                Write-Host 'The stack did not start - see: docker compose logs <service>'
            }
            else {
                Write-Host ''
                Write-Host "Shipment:  http://$(docker compose port web 8080)"
                Write-Host "RabbitMQ:  http://$(docker compose port rabbitmq 15672)  (shipment / shipment)"
            }
        }
        'stop' {
            docker compose down --remove-orphans
            $exitCode = $LASTEXITCODE
        }
        'clean' {
            if (-not $Yes) {
                $answer = Read-Host 'Delete the database, the queues, the session keys and the built images? [y/N]'
                if ($answer -ne 'y') {
                    Write-Host 'Cancelled.'
                    exit 1
                }
            }
            docker compose down -v --rmi local --remove-orphans
            $exitCode = $LASTEXITCODE
        }
    }
}
finally {
    foreach ($name in $ports) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
    Pop-Location
}
exit $exitCode
