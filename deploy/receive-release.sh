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
release="$root/backups/$(date -u +%Y%m%dT%H%M%SZ)-$LAW_IMAGE_TAG-${work##*.}"
previous=none
previous_id=none
backup=none
status=started
manifest() {
    printf 'utc=%s\nsha=%s\nprevious_image=%s\nprevious_id=%s\nbackup=%s\nstatus=%s\n' \
        "$(date -u +%FT%TZ)" "$LAW_IMAGE_TAG" "$previous" "$previous_id" "$backup" "$status" \
        > "$work/manifest"
    mv "$work/manifest" "$release.manifest"
}
cleanup() {
    if [[ $status != ready ]]; then
        status=failed
        manifest || printf 'Failed to record release failure\n' >&2
    fi
    rm -rf -- "$work"
}
trap cleanup EXIT
manifest
cat > "$work/archive.tar"

# Extract only expected regular files to explicit destinations, never paths from
# the archive. The trusted workflow builds the archive from a tested commit.
tar -xOf "$work/archive.tar" compose.yml > "$work/compose.yml"
docker compose -p law-backend --env-file "$root/.env" -f "$work/compose.yml" config --quiet
compose() {
    docker compose -p law-backend --env-file "$root/.env" -f "$root/compose.yml" "$@"
}
volume="$(docker volume ls -q --filter name=law-backend_law_data | awk '$0 == "law-backend_law_data"')"
containers="$(docker ps -aq --filter label=com.docker.compose.project=law-backend)"
if [[ -f "$root/compose.yml" || -n "$volume$containers" ]]; then
    test -f "$root/compose.yml"
    api="$(compose ps -aq api)"
    if [[ -n "$api" ]]; then
        previous="$(docker inspect --format '{{.Config.Image}}' "$api")"
        previous_id="$(docker inspect --format '{{.Image}}' "$api")"
    fi
    cp "$root/compose.yml" "$release.previous.yml"
    postgres="$(compose ps -q postgres)"
    if [[ -z "$postgres" || "$volume" != law-backend_law_data ]]; then
        printf 'Existing stack requires running Postgres and its data volume\n' >&2
        exit 1
    fi
    mounted="$(docker inspect --format '{{range .Mounts}}{{if eq .Destination "/var/lib/postgresql/data"}}{{.Name}}{{end}}{{end}}' "$postgres")"
    test "$mounted" = "$volume"
    docker exec "$postgres" pg_dump -U law -d law -Fc > "$work/db.dump"
    test -s "$work/db.dump"
    docker exec -i "$postgres" pg_restore --list < "$work/db.dump" >/dev/null
    mv "$work/db.dump" "$release.dump"
    backup="$release.dump"
fi

tar -xOf "$work/archive.tar" image.tar.gz | gzip -dc | docker load
docker image inspect "law-api:$LAW_IMAGE_TAG" >/dev/null
status=deploying
manifest
install -m 600 "$work/compose.yml" "$root/compose.yml"
compose up -d

for _ in $(seq 1 45); do
    if curl -fsS --max-time 3 http://127.0.0.1:18081/health/ready >/dev/null; then
        awk -v tag="$LAW_IMAGE_TAG" '
            /^[[:space:]]*(export[[:space:]]+)?LAW_IMAGE_TAG[[:space:]]*=/ { next }
            { print }
            END { print "LAW_IMAGE_TAG=" tag }
        ' "$root/.env" > "$work/pinned"
        mv "$work/pinned" "$root/.env"
        status=ready
        manifest
        printf 'Deployment ready: %s\n' "$LAW_IMAGE_TAG"
        exit 0
    fi
    sleep 2
done
printf 'Deployment failed readiness. Database backup was retained; inspect before rollback.\n' >&2
exit 1
