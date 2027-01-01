# Production deployment

`docker-compose.production.yml` is separate from local development. Postgres
has no published port; API listens only on `127.0.0.1:18081` behind the existing
NixOS Caddy service. The API container runs as non-root, with a read-only root,
no added capabilities and bounded Docker logs.

## Server setup

Optional bridge settings belong in `~/law-backend/bridge.env` (0600,
Docker Compose 2.24+). Use only `Bridge__...` entries as described in README.
Without this file the bridge stays disabled. For consent routes also configure
Chats and a trusted OIDC issuer. Never reuse a site key as a bridge key.
For the shared consent audience, add `Bridge__ConsentAudience=meridian-consents`
to `bridge.env` after configuring the Keycloak access token mappers. Before
the first PostgreSQL consent release stop issuing requests for five minutes
and drain the old instances. Do not mix in-memory and PostgreSQL versions.
Stop consumers during recovery and allow at least five minutes after the last
issuance before re-enabling them. Keep all replica clocks synchronized.
With a configured `law` agent, `Bridge__LocalLawHeartbeat=true` records
local availability every 30 seconds after a successful database probe.

Provision `~/law-backend/.env` outside Git, mode `0600`:

```dotenv
LAW_DB_PASSWORD=<random-hex>
AI__AccessKey=<random-hex-at-least-32-characters>
AI__Provider=nvidia
AI__DefaultModel=nvidia/nemotron-3.5-lightning-30b-a3b
AI__Nvidia__ApiKey=<nvidia-key>
LAW_FRONTEND_ORIGIN=https://samedy.xyz
# Managed by the receiver after readiness:
LAW_IMAGE_TAG=<40-char SHA of the deployed image>
```

Never expose `.env` or `AI__AccessKey` in a public client, repository, logs or
image. `POST /api/ai/ask` requires header `X-API-Key`; documents and health are
public. A shared client-side key is **not** real user authentication. AI
requests are also limited globally to 10/minute and 2 concurrent calls per
instance; these limits do not replace user accounts, quotas or billing alerts.

DNS: `A law-api → 176.104.18.3` (for direct ACME, disable proxying). Inside the
existing `services.caddy` in `/etc/nixos/configuration.nix`:

```nix
virtualHosts."law-api.samedy.xyz".extraConfig = ''
  reverse_proxy 127.0.0.1:18081
'';
```

Use `sudo nixos-rebuild switch --flake /etc/nixos#nixserver` after reviewing
the change. The server must be reachable on 80/443 for automatic certificates.

The server exposes the deployment directory to Dockge as a stack via a
symlink: `/opt/stacks/law-backend -> ~/law-backend` (the Dockge container
also mounts `/home/samedy`, so the link resolves inside it). Dockge can then
show status, restart, stop and tail logs for the stack. Its deploy button
recreates containers from the `LAW_IMAGE_TAG` pinned in `.env`. After local
readiness the receiver atomically replaces this regular file (0600), updating
the tag without printing configuration. Use one assignment per line. Avoid
concurrent edits and Dockge actions during deployment or failure recovery.

## CI/CD

`.github/workflows/ci.yml` runs tests and an image smoke test first; on a push
to `main` or manual dispatch for `main`, it builds an image tagged by the
40-character commit and sends it and the production Compose file via SSH.
Immediately before SSH, CI queries `refs/heads/main` and rejects stale SHAs
or lookup errors. A push during transfer can still advance main.
Only absence of `compose.yml`, project containers and `law-backend_law_data`
allows an initial installation without a dump. Otherwise the receiver requires
the existing Compose file and running Postgres with that volume mounted.
It checks a nonempty `pg_dump` with `pg_restore --list` before starting the
new image and waiting for `/health/ready`. For a stopped database, verify the
volume and start only the existing database (`docker compose start postgres`)
before retrying. Investigate missing files or volumes before recreating anything.
Run `bash deploy/test-release.sh` locally for isolated fake-Docker checks.
`/health` is liveness only; readiness checks Postgres connectivity. Startup
currently performs migrations, so schema changes can delay startup. Review
migrations and restore procedures before updating production.

The GitHub deployment key is restricted in `authorized_keys`:

```text
restrict,command="/home/samedy/law-backend/receive-release.sh" ssh-ed25519 ...
```

`receive-release.sh` accepts only `deploy <40-character-sha>`. It is installed
on the server separately; updates to this script require an explicit secure
administrative installation. The server user belongs to the Docker group,
which is effectively root-equivalent: protect GitHub `main`, workflow changes,
and deployment secrets accordingly. The forced command is defense in depth,
not isolation from malicious code already approved for deployment.

Required repository secrets: `DEPLOY_HOST`, `DEPLOY_SSH_KEY` and
`DEPLOY_KNOWN_HOSTS`. The host key must be verified out-of-band; do not disable
strict host verification. Never put database or NVIDIA secrets in the workflow.

## Optional features and the agent bridge

Chats, Brave search and the inter-site bridge are independent opt-in features.
Run `python3 deploy/check-features.py --help` for local preflight flags. The
checker reads only the current process environment, never `.env`, and does not
verify credentials or model availability. Configure OIDC before enabling chats;
the shared AI key alone is not user authentication. Keep both disabled until
their server configuration and retention policy are approved.

The bridge uses separate per-site `Bridge__Agents__<id>__Key` values and explicit
server-side recipient lists. It never transfers a full chat or automatically
forwards a message. See the [bridge contract](../README.md#мост-между-сайтами-и-оркестратором)
and run the local client tests before configuring an operator account:

```sh
python3 -m unittest discover -s tools/bridge -v
```

Set `Bridge__Enabled=true` only after provisioning all required agents and their
keys through the server's secret store. The API validates names, distinct keys,
allowed routes and a 1–168-hour retention period at startup. The migration adds
`AgentBriefs`; it does not populate production data. Rollback is blocked while
briefs exist: take a backup and archive them deliberately before reverting the
schema or application image. Expired briefs are hidden from reads immediately;
the background purge runs every five minutes and is not an immediate-deletion SLA.

Before enabling this on a shared server, review TLS termination, access to the
database/backups and the operator's logging policy. Do not put site keys in a
public frontend bundle or logs. The client is for trusted server-side operators,
not browser JavaScript. No production bridge keys or recipients are configured
by the tests in this repository.

## Operations and recovery

Run `bash deploy/test-release.sh` for receiver failure scenarios and
`bash deploy/test-restore.sh` to round-trip synthetic rows in an isolated
PostgreSQL 17 container. The latter does not check production backups.

Backups reside in `~/law-backend/backups/`; a pre-deploy backup is retained
for every update. They contain database data and are not automatically pruned
or copied off-host. Configure separate encrypted off-host backups and rehearse
restores before relying on this in production.

Each `backups/*.manifest` records UTC, target SHA, previous API container
image reference and ID (or `none`), verified dump path and receiver status.
`ready` covers local readiness and pinning only. Treat `failed` and interrupted
`started`/`deploying` releases as requiring inspection. The matching
`.previous.yml` is the old Compose file when available.

1. In `~/law-backend`, suspend deployments, stop writes and inspect local
   logs. Stop the API (`docker compose stop api`) and preserve the current
   database separately. A failed startup may already have migrated it.
2. Restore the indicated dump into an empty isolated database with
   `pg_restore --exit-on-error -U law -d law` and verify data and schema.
   A list check alone cannot prove recoverability. If the dump or previous
   image is absent, locate a known-good pair before proceeding.
3. After approval of any data loss, restore the verified dump into a clean
   production database with the API stopped. Restore the matching Compose
   file and compatible secrets. Verify `docker image inspect --format
   '{{.Id}}' <previous_image>` matches `previous_id`, set `LAW_IMAGE_TAG`
   to that image's tag in `.env` and unset any shell override.
4. Run `docker compose up -d`, check `/health/ready` and representative reads
   before resuming traffic and deployments.

The initial official-document dataset is imported separately using
`tools/legal-import/README.md`; it is not embedded in an image or automatically
overwritten on redeploy.

## Frontend acceptance on staging

1. Configure the staging Vite client's `VITE_API_URL` for public reads. Allow
   its exact origin in `Cors:AllowedOrigins`. Check that a browser from that
   origin can load the catalogue and that a preflight from an unlisted origin
   does not get `Access-Control-Allow-Origin`.
2. Choose a country and topic, open a document and submit a question through
   the frontend's server-side endpoint. That server adds `X-API-Key` when
   forwarding the request to Law. Check the browser's requests and built
   bundle for accidental key exposure. Do not use a `VITE_` variable for it.
3. Open the cited `documentId`. For an imported edition highlight
   `content.slice(start, start + length)` and check that it equals `excerpt`.
   Import another selected edition and reopen a saved citation; the same
   `documentId` must still return the original text. Check that the glossary
   language picker uses `/api/glossary/scopes` independently of the catalogue.
4. With an empty test database expect `200` and `[]` for the country and topic
   catalogues and `404` for an AI question without matching sources. With
   matching sources and a test provider returning an upstream error, expect
   `502` with no citations.
5. Restore the staging dump to a separate database and run the same public
   reads and citation check against the restored data before relying on the
   backup for rollback.
