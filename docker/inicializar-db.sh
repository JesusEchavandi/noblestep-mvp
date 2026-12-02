#!/usr/bin/env bash
(
    set -euo pipefail
    MYSQL_PWD="$MYSQL_ROOT_PASSWORD" bash /opt/noblestep/instalar.sh "$MYSQL_DATABASE" --user=root
    if [[ "${NOBLESTEP_CARGAR_DEMO:-0}" == 1 ]]; then
        MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql --user=root --batch --database="$MYSQL_DATABASE" \
            < /opt/noblestep/desarrollo/datos_demo.sql
    fi
)
