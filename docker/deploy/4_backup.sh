#!/usr/bin/env bash
set -euo pipefail
umask 077

backup_dir=${NOBLESTEP_BACKUP_DIR:-/var/backups/noblestep}
database=${NOBLESTEP_BACKUP_DATABASE:-noblestep_db}
recipient=${NOBLESTEP_BACKUP_RECIPIENT:?Configura el destinatario GPG del respaldo}
defaults_file=${NOBLESTEP_BACKUP_MYSQL_CONFIG:?Configura el archivo privado de credenciales MySQL}

if [[ ! "$database" =~ ^[A-Za-z0-9_]+$ ]] || [[ ! "$recipient" =~ ^[A-Fa-f0-9]{40}$ ]]; then
    echo "Configura un nombre de base válido y la huella GPG completa del destinatario." >&2
    exit 1
fi
mkdir -p -- "$backup_dir"
stamp=$(date -u +'%Y%m%dT%H%M%SZ')
temp_file=$(mktemp "$backup_dir/.noblestep-XXXXXXXX")
trap 'rm -f -- "$temp_file"' EXIT
output="$backup_dir/${database}_${stamp}.sql.gz.gpg"

mysqldump --defaults-extra-file="$defaults_file" --single-transaction --quick \
    --no-tablespaces --set-gtid-purged=OFF --hex-blob --routines --triggers "$database" \
    | gzip -c \
    | gpg --batch --no-tty --trust-model always --recipient "$recipient" --encrypt > "$temp_file"
test -s "$temp_file"
mv -- "$temp_file" "$output"
sha256sum "$output" > "$output.sha256"
# Optional mounted external destination. A successful local backup is never called an external copy.
external=${NOBLESTEP_BACKUP_EXTERNAL_DIR:-}
if [[ -n "$external" ]]; then
    test -d "$external" && test -w "$external"
    cp -- "$output" "$external/$(basename "$output").partial"
    cmp -- "$output" "$external/$(basename "$output").partial"
    mv -- "$external/$(basename "$output").partial" "$external/$(basename "$output")"
    cp -- "$output.sha256" "$external/$(basename "$output").sha256"
fi
printf '{"completed_utc":"%s","external_copy":%s}\n' "$(date -u +'%Y-%m-%dT%H:%M:%SZ')" "$([[ -n "$external" ]] && echo true || echo false)" > "$backup_dir/status.json.tmp"
mv -- "$backup_dir/status.json.tmp" "$backup_dir/status.json"
printf 'Respaldo cifrado completado.\n'
