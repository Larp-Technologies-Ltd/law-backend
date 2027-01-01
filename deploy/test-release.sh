#!/usr/bin/env bash
set -euo pipefail
dir="$(cd "$(dirname "$0")" && pwd)"
tmp="$(mktemp -d)"
trap 'rm -rf -- "$tmp"' EXIT
export HOME="$tmp" PATH="$tmp:$PATH"
root="$HOME/law-backend"
sha=1111111111111111111111111111111111111111
export SSH_ORIGINAL_COMMAND="deploy $sha"
printf 'image' | gzip > "$tmp/image.tar.gz"
cp "$dir/docker-compose.production.yml" "$tmp/compose.yml"
tar -C "$tmp" -cf "$tmp/input" compose.yml image.tar.gz

cat > "$tmp/docker" <<'EOF'
#!/usr/bin/env bash
set -eu
echo "$*" >> "$HOME/calls"
case "$*" in
    'volume ls '*) if [[ $scenario != first ]]; then echo law-backend_law_data; fi ;;
    'ps -aq '*|*' config --quiet'|'image inspect '*) ;;
    *' ps -aq api') echo api ;;
    *' ps -q postgres') if [[ $scenario != stopped ]]; then echo db; fi ;;
    *'{{.Config.Image}} api') echo law-api:actual ;;
    *'{{.Image}} api') echo sha256:actual ;;
    *'.Mounts'*' db') echo law-backend_law_data ;;
    'exec db pg_dump '*) echo dump; [[ $scenario != dump-error ]] ;;
    'exec -i db pg_restore '*) grep -qx dump; [[ $scenario != invalid ]] ;;
    load) grep -qx image ;;
    *' up -d') ;;
    *) exit 99 ;;
esac
EOF
printf '%s\n' '#!/usr/bin/env bash' '[[ $scenario != unhealthy ]]' > "$tmp/curl"
printf '#!/bin/sh\nexit 0\n' > "$tmp/sleep"
chmod +x "$tmp"/{docker,curl,sleep}
export scenario
for scenario in first update orphan stopped dump-error invalid unhealthy; do
    rm -rf "$root"
    mkdir "$root"
    : > "$tmp/calls"
    printf 'KEY=private-test-value\nLAW_IMAGE_TAG=stale\n' > "$root/.env"
    if [[ $scenario != first && $scenario != orphan ]]; then
        cp "$tmp/compose.yml" "$root/compose.yml"
    fi
    result=ready
    bash "$dir/receive-release.sh" < "$tmp/input" > "$tmp/output" 2>&1 || result=failed
    manifest=("$root"/backups/*.manifest)
    grep -qx "status=$result" "${manifest[0]}"
    if grep -q private-test-value "$tmp/output" "${manifest[0]}"; then exit 1; fi
    grep -qx KEY=private-test-value "$root/.env"
    case "$scenario" in
        first|update)
            test "$result" = ready
            grep -qx "LAW_IMAGE_TAG=$sha" "$root/.env"
            test "$(stat -c %a "$root/.env")" = 600 ;;
        *)
            test "$result" = failed
            grep -qx LAW_IMAGE_TAG=stale "$root/.env" ;;
    esac
    case "$scenario" in
        update|unhealthy)
            grep -qx previous_image=law-api:actual "${manifest[0]}"
            grep -qx previous_id=sha256:actual "${manifest[0]}"
            grep -qx dump "$(sed -n 's/^backup=//p' "${manifest[0]}")"
            grep -q ' up -d' "$tmp/calls" ;;
        first) grep -qx backup=none "${manifest[0]}" ;;
        *) if grep -q ' up -d' "$tmp/calls"; then exit 1; fi ;;
    esac
    echo "PASS $scenario"
done
