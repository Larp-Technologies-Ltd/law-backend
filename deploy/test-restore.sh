#!/usr/bin/env bash
# Rehearse pg_dump and pg_restore with synthetic data, without host ports or mounts.
set -euo pipefail
db="$(docker run --rm -d --network none -e POSTGRES_USER=law -e POSTGRES_DB=law \
    -e POSTGRES_PASSWORD=local-test-only postgres:17-alpine)"
trap 'docker rm -f "$db" >/dev/null' EXIT
for _ in $(seq 1 60); do
    if docker exec "$db" pg_isready -h 127.0.0.1 -U law -d law >/dev/null; then break; fi
    sleep 1
done
sql() {
    docker exec "$db" psql -X -v ON_ERROR_STOP=1 -U law -d "$1" -Atc "$2"
}
sql law "CREATE TABLE history(id uuid PRIMARY KEY, response jsonb);
    INSERT INTO history VALUES (gen_random_uuid(), '{\"claims\":[\"тест\"]}'), (gen_random_uuid(), NULL);"
docker exec "$db" createdb -U law restored
docker exec "$db" pg_dump -U law -d law -Fc |
    docker exec -i "$db" pg_restore --exit-on-error -U law -d restored
query='SELECT id, response FROM history ORDER BY id'
original="$(sql law "$query")"
test -n "$original"
test "$original" = "$(sql restored "$query")"
echo 'PASS isolated PostgreSQL restore'
