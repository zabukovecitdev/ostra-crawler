# Cancel crawl

## Sub-features

- `DELETE /api/v1/crawls/{token}` cancels an owned in-flight crawl → `204`
- `403` when another client owns the crawl (shared page crawls keep the first owner)
- `404` unknown token; `409` when already completed
- Cancelled page-mode crawls report `status: cancelled` and a fixed `error` sentence on status

## How to get to it (user POV)

1. Start a crawl that will not finish instantly (busy worker or a slow public URL)
2. `DELETE /api/v1/crawls/{token}` with the same `X-Api-Key` that started it
3. Confirm `204`, then `GET` status shows `cancelled` / `done: true`

## Driving it with curl

No dedicated helper yet — use curl after Launch + Doctor:

```bash
KEY=$(grep ^DASHBOARD_API_KEY= .cursor/skills/verify-ostra-crawler/.scratch/compose.env | cut -d= -f2-)
# start, capture token, then:
curl -sS -o /dev/null -w '%{http_code}\n' -X DELETE \
  -H "X-Api-Key: $KEY" \
  "http://127.0.0.1:5080/api/v1/crawls/$TOKEN"
```

Prefer proving cancel on a crawl that is still `done: false`; completed jobs return `409`.

## Gotchas

- Freshness reuse attaches later callers to the **original** owner’s token — only that owner may DELETE
- Cancellation does not always stop parse of a page already fetched; content may still appear briefly
- Do not use cancel as the default happy-path proof; use [start-crawl](start-crawl.md) first
