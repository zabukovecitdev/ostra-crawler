# ostra-crawler feature map

User-facing surfaces are the **REST API** and **HTTP MCP** on `http://127.0.0.1:5080` (auth: `X-Api-Key`). There is no dashboard UI.

| Feature | Entry | Helper / harness |
|---|---|---|
| [Start / reuse crawl](start-crawl.md) | `POST /api/v1/crawls` | `helpers/drive-start-crawl.sh`, `scripts/smoke-test.sh` |
| [Poll crawl status](poll-status.md) | `GET /api/v1/crawls/{token}` | same helpers (polling loop) |
| [Read Markdown content](read-content.md) | `GET /api/v1/crawls/{token}/content` | same helpers |
| [fetch_page (MCP)](fetch-page-mcp.md) | `POST /mcp` tool `fetch_page` | `scripts/smoke-test.sh` MCP section |
| [Cancel crawl](cancel-crawl.md) | `DELETE /api/v1/crawls/{token}` | manual curl |

Adjacent (not mapped as a primary feature here): stdio MCP `search_pages` in `src/Ostra.Crawler.Mcp` (talks to Meilisearch only).
