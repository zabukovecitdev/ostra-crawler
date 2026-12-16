# Operations

How to run, configure and secure SamoBot. The design behind it is in [architecture.md](architecture.md), and the reasons are
in the [ADRs](adr/README.md).

## Run with Docker Compose

```bash
cp .env.example .env
openssl rand -hex 32   # put the output in .env as DASHBOARD_API_KEY
docker compose up --build
```

This starts PostgreSQL, RustFS (S3 storage, console at http://localhost:9001/rustfs/console/), Meilisearch, the migrations, the
worker and the API (port 5080).

| Service (`compose.yaml`) | Published on | Notes |
|---|---|---|
| `api` | `127.0.0.1:5080` | REST under `/api/v1` and MCP at `/mcp` |
| `postgres` | `127.0.0.1:5432` | PostgreSQL 16, database, user and default password `samobot` |
| `rustfs` | `127.0.0.1:9000`, `127.0.0.1:9001` | S3 API and console |
| `meilisearch` | `127.0.0.1:7700` | Meilisearch v1.11 |
| `migrations` | | Runs once; the worker and the API start after it succeeds |
| `worker` | | The crawl, parse, index, job completion, sitemap and sitemap seeding loops |
| `chrome` | | Only with the profile `js` (see [JavaScript rendering](#javascript-rendering)) |

Scripts and agents send the key in the header `X-Api-Key`. Start a crawl with `POST /api/v1/crawls`, poll
`GET /api/v1/crawls/{token}` and read the cleaned Markdown from `GET /api/v1/crawls/{token}/content`; the same three operations
are MCP tools at `/mcp` (see [the API contract](api-contract.md)). The [search MCP server](../src/SamoBot.Mcp/README.md) does not call
the API: it reads Meilisearch directly and needs no API key.

## Environment variables

Compose reads `.env` next to `compose.yaml` (copy `.env.example`).

| Variable | Default | Sets |
|---|---|---|
| `DASHBOARD_API_KEY` | none, required | `DashboardApi:Key` of the API (see [API key](#api-key)) |
| `POSTGRES_PASSWORD` | `samobot` | The PostgreSQL password and the connection strings. Avoid `;`, `=` and spaces in it. |
| `S3_ACCESS_KEY`, `S3_SECRET_KEY` | `minioadmin` | RustFS credentials and `MinIO:AccessKey`, `MinIO:SecretKey` |
| `MEILI_MASTER_KEY` | `masterKey` | Meilisearch master key and `Meilisearch:ApiKey` |
| `CHROME_RENDERING_ENABLED` | `false` | `ChromeRendering:Enabled` of the worker |
| `CRAWLER_MAX_URLS_PER_JOB` | `50000` | `Crawler:MaxUrlsPerJob` (see [Crawl scopes](#crawl-scopes)) |

## Crawl scopes

`POST /api/v1/crawls` starts a crawl with a scope, `page` or `site`; see [ADR 0021](adr/0021-crawl-scopes.md). The scopes are fixed in
code, so there is nothing to configure. `renderJs` switches Chrome rendering on for the crawl (the worker needs
`ChromeRendering:Enabled`).

| Scope | Settings |
|---|---|
| `page` | The seed alone (`MaxDepth` 0), redirects of the seed may lead to any host, the status shows the one page as its result. A request may change nothing else |
| `site` | Seeded from the sitemaps of the host, then links on that host only, redirects of the seed may lead to the `www.` or bare form of the host. A request may set `linkLimit` |

The limits of the server are in `Crawler`:

| Setting | Default | Meaning |
|---|---|---|
| `MaxUrlsPerJob` | `50000` | The ceiling of the URL limit of every crawl . A crawl without a limit gets it. Environment variable `Crawler__MaxUrlsPerJob`, `CRAWLER_MAX_URLS_PER_JOB` in `.env` |
| `MaxLinkLimit` | `10000` | The largest `linkLimit` of a request |

The API reads the limits when it creates the job, so set them on the `api` service; `compose.yaml` passes
`Crawler__MaxUrlsPerJob` to the `api` and the `worker`. The settings are stored on the job, so changing a limit affects new crawls only.

### Sitemap seeding and the upgrade to the crawl modes

A crawl with `SeedFromSitemap` (the `site` scope) waits for the sitemaps of its hosts. The
`SiteSeedBatchHandler` loop of the worker does that every second: it requests a sitemap walk for each host the crawl still waits
for, and adds the sitemap URLs once every host is read, up to the URL limit of the crawl. It seeds one host at a time in chunks of
5,000 URLs, with a progress row per job and host (`JobSeedHosts`). The API takes no part, so a worker must be running for such a
crawl to leave `discovering`. A sitemap that was read within 24 hours is reused; a host whose walk gave up
counts as having no sitemap. See [ADR 0008](adr/0008-sitemaps.md).

Migration `031_AddCrawlModes` drops the old `MaxDepth` and `MaxUrls` columns of `CrawlJobs`, which a worker of the previous version
still reads. **Stop the workers before migrating** (`docker compose stop worker`, run the migrations, start the new worker). The
API of the previous version cannot create crawls after it. Migration `032_AddSitemapUrlsHostIdIndex` builds an index
`CONCURRENTLY`, so crawling continues while it runs. A database that ran an earlier build of 031, 032 or 033 from the branch of
this feature needs a reset (ADR 0018, Migration).

## Security settings

### API key

`DASHBOARD_API_KEY` is required. In Production (the Docker images) the API refuses to start when the key is shorter than 32
characters or a placeholder such as `change-me`; an existing deployment with a short key must be changed.

### Ports

Compose binds every published port (PostgreSQL, RustFS, Meilisearch, the API) to `127.0.0.1`. The database, storage and search
credentials default to development values; set `POSTGRES_PASSWORD`, `S3_ACCESS_KEY`, `S3_SECRET_KEY` and `MEILI_MASTER_KEY` in
`.env` before publishing on another interface, and then only behind a firewall.

### Rate limits

Token buckets in the API (`Hosting/RateLimitingExtensions.cs`, section `RateLimiting`), answering `429` with `Retry-After`.

| Setting (`RateLimiting:`) | Default | Applies to |
|---|---|---|
| `UserPermitsPerMinute` | 300 | Each API client (one bucket per client id). The deprecated `PermitsPerMinute` is still read when this one is not set, and logs a warning at startup. |
| `AnonymousPermitsPerMinute` | 120 | Each anonymous client address |
| `ApiKeyFailuresPerMinute` | 10 | An `X-Api-Key` that does not match |
| `CrawlStartPermitsPerMinute` | 10 | `POST /api/v1/crawls`, per client |

A bucket holds a burst (a fifth of the per-minute rate, at least 3) and refills steadily. The limiter runs after authentication
and before authorization, so unauthenticated calls to protected endpoints are counted too.

The API reads the client address and scheme from `X-Forwarded-For` and `X-Forwarded-Proto` only from the networks in
`ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks` (compose trusts the private ranges); otherwise every client
behind a proxy would share one bucket. Never publish the API port to the internet directly, since a direct client could forge these headers.

Counters are in memory, so request limits are per API instance. The cap on running crawls per client (`Crawler:MaxActiveCrawlsPerClient`, 5) is kept in the database and holds across instances.

## JavaScript rendering

Pages that need JavaScript can be rendered with headless Chrome. It is off by default:

```bash
CHROME_RENDERING_ENABLED=true docker compose --profile js up --build
```

The `chrome` service sits on two networks of its own: `browser` (internal, shared only with the worker) and `chrome_egress` (a
bridge with the fixed subnet `172.31.250.0/24`). It is not on the default network, so Chrome cannot reach PostgreSQL, RustFS,
Meilisearch or the API. The worker reaches it at `http://172.31.251.10:9222` (an IP, because the DevTools endpoint rejects other
`Host` headers).

Chrome resolves host names itself, so the address checks of the crawler cannot close a DNS rebinding window completely. The
network is the control: drop new connections from the egress subnet to private and special ranges on the Docker host.

```bash
iptables -I DOCKER-USER -s 172.31.250.0/24 -m conntrack --ctstate NEW \
  -d 10.0.0.0/8,172.16.0.0/12,192.168.0.0/16,169.254.0.0/16,100.64.0.0/10,127.0.0.0/8 -j DROP
```

On a cloud deployment use the provider's egress controls (security group or network policy) for the same ranges, including the
metadata address 169.254.169.254. This setup has not been verified end to end here (no Docker available); run
`docker compose --profile js up` once and crawl a JavaScript page before relying on it.

## Run on Kubernetes

The manifests live in a separate deploy repository; CI here publishes the images to GHCR, tagged with the commit SHA. The grace
periods, the API's preStop hook and the probe settings it must use are in [ADR 0017](adr/0017-health-probes-and-shutdown.md).

## Swagger

Swagger is served only in Development (`dotnet run`).

## Tests

```bash
dotnet build SamoBot.sln -warnaserror
dotnet test src/SamoBot.Tests --filter "Category!=Integration"
dotnet test src/SamoBot.Tests --filter "Category=Integration"   # needs Docker
```

`scripts/smoke-test.sh` checks a running stack end to end: the API probes, the API key, a crawl of one public page
(`https://example.com/` by default, `SMOKE_URL` and `SMOKE_QUERY` change it), search, the stored page and its Markdown, the two crawl scopes
through `POST /api/v1/crawls` (the whole site check asserts that the crawl completes and was seeded, not what the sitemap holds;
the limited site check crawls `SMOKE_SPIDER_URL`, an IANA page, with a link limit of 3 and asserts the limit), and the MCP tools. It needs internet access and `DASHBOARD_API_KEY` from `.env`:

```bash
docker compose up -d --build
set -a; . ./.env; set +a
scripts/smoke-test.sh
```

The Smoke test workflow runs it on every pull request and every push to `main`, then stops the API and the worker and checks
that both exit with 0 (the graceful shutdown of ADR 0017).

Mutation testing is described in [mutation-testing.md](mutation-testing.md).
