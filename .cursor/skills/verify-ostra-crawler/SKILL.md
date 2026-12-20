---
name: verify-ostra-crawler
description: Verify the ostra-crawler polite web crawler (REST API + HTTP MCP on :5080, Docker Compose stack with Postgres/RustFS/Meilisearch/worker). Use when proving a change works end-to-end, before claiming crawl/MCP behavior is fixed, or when you need a project-local launch → doctor → drive → evidence → cleanup loop against a real stack.
---

# Verify ostra-crawler

ostra-crawler is a .NET 10 polite single-URL web crawler. Callers touch the **REST API** and **HTTP MCP** on `http://127.0.0.1:5080` with header `X-Api-Key`. A background **worker** crawls; state lives in **Postgres**, page bodies in **RustFS (S3)**, and search in **Meilisearch**. There is no product web UI (dashboard/SignalR removed) and no product CLI.

Primary local path is **Docker Compose** (`compose.yaml`). Prefer the helpers in this skill, then `scripts/smoke-test.sh`, then raw `curl`. Unit tests (`dotnet test … Category!=Integration`) are a fast gate but do not replace this stack proof.

## Prerequisites

- Docker Engine with Compose v2 (`docker compose version`)
- `curl`, `jq`, `openssl`
- Outbound HTTPS so the default crawl target `https://example.com/` is reachable
- Host ports free: `5080`, `5432`, `9000`, `9001`, `7700` (all bound to `127.0.0.1`)
- Working Docker **bridge** networking:
  - Containers must reach each other by service name. If migrations fail with a Postgres connection timeout / exit 139, set `net.bridge.bridge-nf-call-iptables=0` (and ip6tables) and retry.
  - The **worker** must reach the public internet (to fetch the crawl URL and `robots.txt`). If crawls fail with robots/timeouts while `curl` from the host works, check for a dual iptables stack: `iptables-legacy -P FORWARD DROP` can block compose-bridge egress. `helpers/launch.sh` applies both mitigations when passwordless `sudo`/sysctl write is available.

**Isolation:** two stacks cannot run side by side with the defaults — ports, the fixed Docker network name `ostra-mcp`, and Chrome subnets collide. This skill uses compose project `ostra-verify` and a scratch env file so cleanup is scoped, but it still claims those host ports. Free them first.

**JS rendering** (`--profile js` / `CHROME_RENDERING_ENABLED=true`) is optional and not part of the default verify path.

## Launch

From the repository root:

```bash
.cursor/skills/verify-ostra-crawler/helpers/launch.sh
```

What it does:

1. Refuses to start if a verify session already exists or if something already answers on `:5080`
2. Writes a scratch env file at `.cursor/skills/verify-ostra-crawler/.scratch/compose.env` with a fresh `DASHBOARD_API_KEY` (`openssl rand -hex 32`) and the documented defaults for Postgres/RustFS/Meilisearch
3. Runs `docker compose -p ostra-verify --env-file <scratch> down -v` then `up -d --build` so volumes start empty (migrations create the schema; there is no seed data)
4. Waits until `GET http://127.0.0.1:5080/health/ready` body contains `Healthy` (not merely “port open”), and the `worker` container is running/healthy
5. Writes `.cursor/skills/verify-ostra-crawler/.scratch/session.env` and creates an evidence directory under `/tmp/ostra-crawler-verify-evidence/<run-id>/`

Equivalent manual commands (if you are not using the helper):

```bash
cp .env.example .env
# set DASHBOARD_API_KEY=$(openssl rand -hex 32) in .env
docker compose up -d --build
# ready when: curl -sS http://127.0.0.1:5080/health/ready | grep -i Healthy
```

## Doctor

Read-only sanity check after Launch:

```bash
.cursor/skills/verify-ostra-crawler/helpers/doctor.sh
```

Checks:

- `GET /health/ready` and `GET /health/live` → body contains `Healthy`
- `GET /api/v1/crawls/<uuid>` without a key → `401`
- same path with the session key → `404`
- compose service `worker` is `running`

Do not drive features until doctor passes.

## Drive

Map of user-facing features: [features/README.md](features/README.md).

Drive **one** mapped feature with the matching recipe (prefer the helper when one exists).

### Preferred: start-crawl (REST)

```bash
.cursor/skills/verify-ostra-crawler/helpers/drive-start-crawl.sh
# optional: SMOKE_URL=https://example.com/ SMOKE_QUERY=Example
```

This is the real user path: `POST /api/v1/crawls` → poll `GET /api/v1/crawls/{token}` until `done` → `GET /api/v1/crawls/{token}/content`, plus a `400` check that `http://localhost/` is refused.

### Full stack smoke (broader)

Against an already-running stack (Launch or `docker compose up -d --build`):

```bash
set -a; . .cursor/skills/verify-ostra-crawler/.scratch/compose.env; set +a
# or: set -a; . ./.env; set +a
scripts/smoke-test.sh
```

Smoke also exercises MCP `tools/list` and `tools/call` `fetch_page` at `POST /mcp` with `Accept: application/json, text/event-stream`.

### Manual curl / MCP

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
API=http://127.0.0.1:5080

curl -sS -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -d '{"url":"https://example.com/"}' "$API/api/v1/crawls"

curl -sS -H "X-Api-Key: $KEY" "$API/api/v1/crawls/{token}"
curl -sS -H "X-Api-Key: $KEY" "$API/api/v1/crawls/{token}/content"

curl -sS -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"fetch_page","arguments":{"url":"https://example.com/"}}}' \
  "$API/mcp"
```

Auth header is always `X-Api-Key`. Health probes are anonymous.

## Evidence

`drive-start-crawl.sh` writes under `/tmp/ostra-crawler-verify-evidence/<run-id>/` (override with `VERIFY_EVIDENCE_DIR`). That path is **outside** compose volumes and **survives** Cleanup.

Minimum files for a start-crawl proof:

| File | Meaning |
|---|---|
| `SUMMARY.md` | Run metadata and pass summary |
| `start-crawl-response.json` | `202` body with `token`, `jobId`, `cached` |
| `crawl-status.json` | Final status (`status=completed`, `counts.discovered==1`) |
| `crawl-content.json` / `page.markdown` | Cleaned Markdown; must contain the expected query word |
| `private-url-response.json` | SSRF refusal of a private URL |
| `compose-api-worker.log` | Recent API/worker logs |

Also useful: HTTP status codes from doctor, `docker compose -p ostra-verify logs --no-color --tail=200`, exit codes of the helpers (`0` = pass).

Confirm after Cleanup that the evidence directory still exists and `SUMMARY.md` is readable.

## Cleanup

```bash
.cursor/skills/verify-ostra-crawler/helpers/cleanup.sh
```

- Runs `docker compose -p ostra-verify --env-file <scratch> down -v --remove-orphans` using the **project name recorded in the session** (never `docker kill` / `pkill` by process or image name)
- Deletes `.scratch/session.env` and `.scratch/compose.env`
- Leaves `/tmp/ostra-crawler-verify-evidence/<run-id>/` intact

If Launch failed mid-way, the helper already tears down the project; remove a stale `.scratch/session.env` only if you are sure no `ostra-verify` containers remain (`docker compose -p ostra-verify ps -a`).

## Helpers

All scripts are executable. Invoke them by path from the repo root (or absolute path):

| Script | Role |
|---|---|
| `.cursor/skills/verify-ostra-crawler/helpers/launch.sh` | Empty volumes → build/up → readiness → session + evidence dir |
| `.cursor/skills/verify-ostra-crawler/helpers/doctor.sh` | Read-only worth-driving check |
| `.cursor/skills/verify-ostra-crawler/helpers/drive-start-crawl.sh` | Drive REST start-crawl + content; write evidence |
| `.cursor/skills/verify-ostra-crawler/helpers/cleanup.sh` | Stop only this skill’s compose project; keep evidence |
| `.cursor/skills/verify-ostra-crawler/helpers/common.sh` | Shared paths (sourced by the others; not run directly) |

Optional env overrides: `VERIFY_COMPOSE_PROJECT`, `VERIFY_API_BASE`, `VERIFY_EVIDENCE_DIR`, `VERIFY_SCRATCH_DIR`, `SMOKE_URL`, `SMOKE_QUERY`.

## Suggested proof loop

```bash
.cursor/skills/verify-ostra-crawler/helpers/launch.sh
.cursor/skills/verify-ostra-crawler/helpers/doctor.sh
.cursor/skills/verify-ostra-crawler/helpers/drive-start-crawl.sh
# note the evidence dir printed by drive/launch
.cursor/skills/verify-ostra-crawler/helpers/cleanup.sh
ls -la /tmp/ostra-crawler-verify-evidence/*/SUMMARY.md
```

## Out of scope / unverified here unless you opt in

- Chrome JS rendering (`docker compose --profile js`) and host iptables guidance in `docs/operations.md`
- Stdio search MCP (`dotnet run --project src/Ostra.Crawler.Mcp`) — needs .NET 10 SDK and already-indexed pages
- Non-Docker `dotnet run` of Api/Worker (needs external Postgres, RustFS, Meilisearch, migrations)
- Side-by-side multi-instance setups (port/network remap not provided by this skill)
