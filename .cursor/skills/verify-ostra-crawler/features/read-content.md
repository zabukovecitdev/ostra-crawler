# Read Markdown content

## Sub-features

- `GET /api/v1/crawls/{token}/content?cursor&limit` returns cleaned Markdown pages
- Response shape: `{ items: [{ pageId, url, fetchedAt, markdown, truncated }], skipped, nextCursor, hasMore }`
- `limit` default 10, max 25; `cursor` pages through results
- Pages forbidden to archive / not yet parsed appear in `skipped` with a reason

## How to get to it (user POV)

1. Wait until crawl status shows `done: true` and `status: completed`
2. `GET /api/v1/crawls/{token}/content` with `X-Api-Key`
3. Read `items[0].markdown` (for the default single-URL crawl there is one stored page)

## Driving it with helpers/curl

`helpers/drive-start-crawl.sh` saves `crawl-content.json` and `page.markdown`, and greps for `SMOKE_QUERY` (default `Example` for `https://example.com/`).

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
TOKEN=…
curl -sS -H "X-Api-Key: $KEY" \
  "http://127.0.0.1:5080/api/v1/crawls/$TOKEN/content"
```

MCP equivalent: tool `get_crawl_content` with `{ "crawlId", "cursor", "limit" }`.

## Gotchas

- While the crawl is still running, pagination may stop before an unparsed page (`hasMore: true`); wait for completion for a stable read
- Empty `items` with entries only in `skipped` means directives or parse timing blocked Markdown — check `skipped[].reason`
- Bodies also land in RustFS (`ostra-crawler-content`); the API content route is the supported observation path
