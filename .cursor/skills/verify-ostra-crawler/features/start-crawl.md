# Start / reuse crawl

## Sub-features

- Start a new single-URL crawl: `POST /api/v1/crawls` with JSON `{ "url": "https://…" }`
- Optional `renderJs` (needs Chrome profile) and `maxAgeSeconds` (freshness window)
- Reuse: same normalized URL + `renderJs` returns an in-flight or fresh completed crawl with `cached: true`
- Validation: non-http(s), private/loopback/link-local/metadata URLs → `400`
- Caps: crawl-start rate limit and `MaxActiveCrawlsPerClient` → `429` with `Retry-After`

## How to get to it (user POV)

1. Obtain an API key (`DASHBOARD_API_KEY` from Launch scratch env or `.env`)
2. `POST http://127.0.0.1:5080/api/v1/crawls` with header `X-Api-Key` and body `{"url":"https://example.com/"}`
3. Expect `202` with `{ token, jobId, status, statusUrl, cached }` and a `Location` toward the status URL
4. Follow status / content (see sibling feature files) — a crawl fetches exactly that URL (redirects allowed, no link following)

## Driving it with helpers/curl

```bash
.cursor/skills/verify-ostra-crawler/helpers/drive-start-crawl.sh
```

Or manually after Launch + Doctor:

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
curl -sS -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -d '{"url":"https://example.com/"}' http://127.0.0.1:5080/api/v1/crawls
```

Assert: HTTP `202`, non-null `token`; a private URL probe returns `400`. Broader coverage: `scripts/smoke-test.sh`.

## Gotchas

- Production images refuse keys shorter than 32 characters or placeholders — Launch always generates `openssl rand -hex 32`
- Without a healthy **worker**, the crawl stays pending forever; Doctor checks the worker container
- Default target needs outbound HTTPS; override with `SMOKE_URL` / `SMOKE_QUERY`
- Repeat calls within the freshness window return `cached: true` and do not consume the crawl-start bucket
- `conversationId` from older clients is ignored
