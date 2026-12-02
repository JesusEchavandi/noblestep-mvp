#!/usr/bin/env bash
set -euo pipefail
umask 077

container=${NOBLESTEP_SMOKE_MYSQL_CONTAINER:?Falta el contenedor MySQL de ensayo}
: "${MYSQL_PWD:?Falta la contraseña temporal de MySQL}"
if [[ ! "$container" =~ ^noblestep-stock-[a-f0-9]{8}$ ]]; then
    echo 'El respaldo de ensayo requiere un contenedor MySQL desechable.' >&2
    exit 1
fi

# El cliente MySQL se ejecuta dentro del contenedor; Git Bash no debe convertir sus rutas.
export MSYS_NO_PATHCONV=1
tmp_root=$(cd -- "${TMPDIR:-/tmp}" && pwd -P)
temp_dir=$(mktemp -d "$tmp_root/noblestep-smoke-XXXXXXXX")
config=/tmp/noblestep-backup-client.cnf
export GNUPGHOME="$temp_dir/keys"
cleanup() {
    gpgconf --kill gpg-agent || true
    docker exec "$container" rm -f "$config" >/dev/null 2>&1 || true
    if [[ "$temp_dir" == "$tmp_root"/noblestep-smoke-???????? ]]; then
        rm -rf -- "$temp_dir"
    fi
}
trap cleanup EXIT
mkdir -m 700 "$GNUPGHOME" "$temp_dir/bin"

gpg --batch --pinentry-mode loopback --passphrase '' \
    --quick-generate-key 'NobleStep smoke <backup@example.invalid>' default default 1d
fingerprint=$(gpg --batch --with-colons --fingerprint | awk -F: '$1 == "fpr" && !seen++ { print $10 }')

printf '[client]\nuser=root\npassword=%s\n' "$MYSQL_PWD" \
    | docker exec -i "$container" sh -c 'umask 077; cat > "$1"' sh "$config"
cat > "$temp_dir/bin/mysqldump" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
exec docker exec "$NOBLESTEP_SMOKE_MYSQL_CONTAINER" mysqldump "$@"
EOF
chmod 700 "$temp_dir/bin/mysqldump"
PATH="$temp_dir/bin:$PATH" NOBLESTEP_BACKUP_DIR="$temp_dir" \
    NOBLESTEP_BACKUP_DATABASE=noblestep_db NOBLESTEP_BACKUP_RECIPIENT="$fingerprint" \
    NOBLESTEP_BACKUP_MYSQL_CONFIG="$config" bash "$(dirname -- "$0")/4_backup.sh"

archives=("$temp_dir"/noblestep_db_*.sql.gz.gpg)
test -s "${archives[0]}"
gpg --batch --decrypt "${archives[0]}" | gzip -dc \
    | docker exec -i "$container" mysql --defaults-extra-file="$config" noble_restore
echo 'Respaldo cifrado con GPG y restaurado en la base aislada.'
