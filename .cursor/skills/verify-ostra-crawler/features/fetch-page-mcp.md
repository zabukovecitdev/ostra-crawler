# fetch_page (HTTP MCP)

## Sub-features

- Streamable HTTP MCP at `POST /mcp` (same host/port and `X-Api-Key` as REST)
- Tools: `fetch_page`, `get_crawl_status`, `get_crawl_content` (`start_crawl` must not appear)
- `fetch_page` starts/reuses a crawl and, with `wait` true (default), blocks up to ~30s for cleaned Markdown in one call
- Arguments: `url`, optional `renderJs`, `maxAgeSeconds`, `wait`, `waitSeconds`, `maxChars`, `offset`

## How to get to it (user POV)

1. Point an MCP client at `http://127.0.0.1:5080/mcp` with `X-Api-Key`
2. Call `tools/list`, then `tools/call` name `fetch_page` with `{ "url": "https://example.com/" }`
3. Read Markdown from the tool result (`result.content[0].text` JSON field `markdown` when using SSE `data:` lines)

## Driving it with scripts/smoke-test.sh

After Launch (or any running stack) with the API key exported:

```bash
set -a; . .cursor/skills/verify-ostra-crawler/.scratch/compose.env; set +a
scripts/smoke-test.sh
```

Manual:

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
curl -sS -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}' \
  http://127.0.0.1:5080/mcp

curl -sS -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"fetch_page","arguments":{"url":"https://example.com/"}}}' \
  http://127.0.0.1:5080/mcp
```

Parse SSE: `sed -n 's/^data: //p'` then `jq` as in `scripts/smoke-test.sh`.

## Gotchas

- `Accept: application/json, text/event-stream` is required for the streamable HTTP transport used here
- `waitSeconds` is capped by `Mcp:FetchPage:MaxWaitSeconds` (55); keep below proxy idle timeouts
- Same crawl-start rate limit and active-crawl cap as REST
- This is **not** the stdio search server in `src/Ostra.Crawler.Mcp` (`search_pages`)
