#!/usr/bin/env bash
# The local stack on Docker Compose (ADR 0003). Keep in step with start.ps1.
#   ./start.sh build         build the images
#   ./start.sh start         start everything and wait until it is ready (builds missing images)
#   ./start.sh stop          stop and remove the containers; the data stays
#   ./start.sh clean [-y]    stop and delete the data (volumes) and the built images; asks first, -y does not
set -euo pipefail
cd "$(dirname "$0")"

usage() {
  echo "usage: ./start.sh <build|start|stop|clean [-y]>" >&2
  exit 2
}

[[ $# -eq 1 || ( $# -eq 2 && "$1" == "clean" && "$2" == "-y" ) ]] || usage
case "$1" in build | start | stop | clean) ;; *) usage ;; esac

if ! docker info >/dev/null 2>&1; then
  echo "Docker is not running." >&2
  exit 1
fi

# Compose reads SHIPMENT_PASSWORD from .env in every command, also in down.
if [[ ! -f .env ]]; then
  cp .env.sample .env
  echo "Created .env from .env.sample."
fi

# Ports come from .env only: Compose would prefer a variable of the shell, such as another project's POSTGRES_PORT.
unset SHIPMENT_PORT POSTGRES_PORT RABBITMQ_PORT RABBITMQ_UI_PORT

case "$1" in
  build)
    docker compose build
    ;;
  start)
    if ! docker compose up -d --wait; then
      docker compose ps -a
      echo "The stack did not start - see: docker compose logs <service>" >&2
      exit 1
    fi
    docker compose ps -a
    echo
    echo "Shipment:  http://$(docker compose port web 8080)"
    echo "RabbitMQ:  http://$(docker compose port rabbitmq 15672)  (shipment / shipment)"
    ;;
  stop)
    docker compose down --remove-orphans
    ;;
  clean)
    if [[ "${2:-}" != "-y" ]]; then
      answer=""
      read -r -p "Delete the database, the queues, the session keys and the built images? [y/N] " answer || true
      [[ "$answer" == [yY] ]] || { echo "Cancelled." >&2; exit 1; }
    fi
    docker compose down -v --rmi local --remove-orphans
    ;;
esac
