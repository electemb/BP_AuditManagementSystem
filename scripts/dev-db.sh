#!/usr/bin/env bash
# Starts a PostgreSQL server that belongs to this project only, so the application needs no
# password and never touches another database on this machine.
#
#   scripts/dev-db.sh start   create (first time) and start the server on port 5440
#   scripts/dev-db.sh stop    stop it
#   scripts/dev-db.sh reset   stop it and delete all its data
#
# Data lives in .localdb/ (git-ignored). Connection string:
#   Host=localhost;Port=5440;Database=bp_audit_crm;Username=crm
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DATA="${CRM_DB_DIR:-$ROOT/.localdb}"
PORT="${CRM_DB_PORT:-5440}"
LOG="$DATA/server.log"

running() { pg_ctl -D "$DATA" status >/dev/null 2>&1; }

case "${1:-start}" in
  start)
    if [ ! -f "$DATA/PG_VERSION" ]; then
      mkdir -p "$DATA"
      initdb -D "$DATA" -U crm --auth=trust --encoding=UTF8 >/dev/null
    fi
    if ! running; then
      # Sockets only on localhost: trust authentication must not be reachable from the network.
      pg_ctl -D "$DATA" -l "$LOG" -o "-p $PORT -c listen_addresses=localhost -k /tmp" -w start >/dev/null
    fi
    for db in bp_audit_crm bp_audit_crm_test; do
      psql -h localhost -p "$PORT" -U crm -d postgres -tAc "select 1 from pg_database where datname='$db'" | grep -q 1 \
        || createdb -h localhost -p "$PORT" -U crm "$db"
    done
    echo "PostgreSQL is running on localhost:$PORT (databases: bp_audit_crm, bp_audit_crm_test)"
    ;;
  stop)
    running && pg_ctl -D "$DATA" -m fast -w stop >/dev/null
    echo "PostgreSQL stopped"
    ;;
  reset)
    running && pg_ctl -D "$DATA" -m fast -w stop >/dev/null
    rm -rf "$DATA"
    echo "PostgreSQL data deleted"
    ;;
  *)
    echo "Usage: $0 {start|stop|reset}" >&2
    exit 2
    ;;
esac
