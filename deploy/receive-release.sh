#!/usr/bin/env bash
# Intended as a forced SSH command for the GitHub Actions deploy key.
set -euo pipefail
umask 077

command="${SSH_ORIGINAL_COMMAND:-}"
if [[ ! "$command" =~ ^deploy\ ([0-9a-f]{40})$ ]]; then
    printf 'Unsupported deployment command\n' >&2
    exit 2
fi
export LAW_IMAGE_TAG="${BASH_REMATCH[1]}"
root="$HOME/law-backend"
test -f "$root/.env"
exec 9>"$root/.deploy.lock"
if ! flock -n 9; then
    printf 'Another deployment is running\n' >&2
    exit 1
fi
mkdir -p "$root/backups"
work="$(mktemp -d "$root/.release.XXXXXXXX")"
cleanup() {
    rm -f "$work/archive.tar" "$work/compose.yml"
    rmdir "$work"
}
trap cleanup EXIT
cat > "$work/archive.tar"

# Extract only expected regular files to explicit destinations, never paths from
# the archive. The trusted workflow builds the archive from a tested commit.
tar -xOf "$work/archive.tar" compose.yml > "$work/compose.yml"
docker compose -p law-backend --env-file "$root/.env" -f "$work/compose.yml" config --quiet
tar -xOf "$work/archive.tar" image.tar.gz | gzip -dc | docker load
docker image inspect "law-api:$LAW_IMAGE_TAG" >/dev/null

if [[ -f "$root/compose.yml" ]]; then
    postgres="$(docker compose -p law-backend --env-file "$root/.env" -f "$root/compose.yml" ps -q postgres)"
    if [[ -n "$postgres" ]]; then
        backup="$root/backups/law-$(date -u +%Y%m%dT%H%M%SZ)-$LAW_IMAGE_TAG.dump"
        docker exec "$postgres" pg_dump -U law -d law -Fc > "$backup"
        docker exec -i "$postgres" pg_restore --list < "$backup" >/dev/null
        printf 'Database backup verified: %s\n' "$backup"
    fi
    cp "$root/compose.yml" "$root/compose.previous.yml"
fi

install -m 600 "$work/compose.yml" "$root/compose.yml"
docker compose -p law-backend --env-file "$root/.env" -f "$root/compose.yml" up -d

for _ in $(seq 1 45); do
    if curl -fsS --max-time 3 http://127.0.0.1:18081/health/ready >/dev/null; then
        printf 'Deployment ready: %s\n' "$LAW_IMAGE_TAG"
        exit 0
    fi
    sleep 2
done
docker compose -p law-backend --env-file "$root/.env" -f "$root/compose.yml" logs --tail=80 api >&2
printf 'Deployment failed readiness. Database backup was retained; inspect before rollback.\n' >&2
exit 1
