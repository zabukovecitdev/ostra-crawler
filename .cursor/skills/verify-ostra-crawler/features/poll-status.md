# Poll crawl status

## Sub-features

- `GET /api/v1/crawls/{token}` → `200 CrawlStatusDto` always (never `202` for status)
- While `done` is false, response includes `Retry-After: 2`
- Fields: `status` (`queued`/`running`/`completed`/`failed`/`cancelled`), `done`, `counts`, `result` (when page mode completes), `error`
- Unknown token → `404`; missing/invalid key → `401`

## How to get to it (user POV)

1. Start a crawl and take `token` from the `202` body (or `statusUrl`)
2. Poll `GET /api/v1/crawls/{token}` with `X-Api-Key` until `done` is true
3. Check `status == "completed"` and `counts.discovered == 1` for a normal single-page success

## Driving it with helpers/curl

`helpers/drive-start-crawl.sh` polls until `done` and writes `crawl-status.json` under the evidence dir.

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
TOKEN=…   # from start response
curl -sS -H "X-Api-Key: $KEY" "http://127.0.0.1:5080/api/v1/crawls/$TOKEN"
```

MCP equivalent: tool `get_crawl_status` with `{ "crawlId": "<token>" }` via `POST /mcp`.

## Gotchas

- Paused jobs are reported as `running`
- A page-mode crawl that finishes with no stored page is `failed` with an `error` sentence (no trailing period)
- Status alone is not enough proof — also fetch content (or MCP `fetch_page`) to confirm Markdown side effects
- Honor `Retry-After` under rate limits (`429`)
