#!/usr/bin/env bash
set -euo pipefail

base=${1:?Indica el nombre de la base de datos vacía.}
shift
if [[ ! "$base" =~ ^[a-zA-Z0-9_]+$ ]]; then
    echo 'Nombre de base de datos inválido.' >&2
    exit 1
fi
for opcion in "$@"; do
    if [[ "$opcion" == --force || "$opcion" == -f ]]; then
        echo 'La instalación debe detenerse ante cualquier error SQL.' >&2
        exit 1
    fi
done

directorio=$(cd -- "$(dirname -- "$0")" && pwd)
export LC_ALL=C
tablas=$(mysql "$@" --batch --skip-column-names --database="$base" \
    --execute='SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE()')
if [[ "$tablas" != 0 ]]; then
    echo 'La instalación inicial requiere una base vacía. Para una base existente, sigue la guía de migraciones.' >&2
    exit 1
fi

{
    for archivo in "$directorio/esquema.sql" "$directorio"/migrations/*.sql; do
        cat -- "$archivo" || exit 1
        printf '\n'
    done
} | mysql "$@" --batch --database="$base"
