# 0026. Deduplicate crawls by page, not by a client-made key

Status: Accepted

## Context

`POST /api/v1/crawls` and `start_crawl` were idempotent on the normalized URL plus a `conversationId` that the client generated
(migration 034). A client could make up a new id on every call, so the key never stopped repeat fetches of one page, and it pushed
bookkeeping onto every client.

## Decision

- `conversationId` is removed from REST and MCP; REST ignores it if sent. The columns `ConversationId` and `IdempotencyKey` stay as
  unused nullable columns so migration 037 can be reversed.
- The key is `PageKey`: SHA-256 of the normalized URL (the `UrlNormalizer` rules, tracking parameters removed) and the render mode.
  It is shared by every client: a public page fetched without client headers or cookies looks the same to everyone.
- A new crawl starts only when none of these is found for the key, in order:
  1. a crawl in flight (`Pending`, `Running`, `Paused`): attach to it. A partial unique index over in-flight crawls makes this exact
     across API replicas; the loser of an insert race reads the winner.
  2. a completed crawl whose stored page was fetched within `maxAgeSeconds` (default `Crawler:DefaultFreshnessSeconds`, 3600),
     raised to `Crawler:MinFreshnessSeconds` (300) so a client cannot force a refetch on every call.
  3. a completed crawl with no stored page (404, robots disallow, blocked address) that finished within
     `Crawler:FailureFreshnessSeconds` (300), so an agent cannot hammer a dead URL.
  Crawls that gave up after transient failures (timeouts, 429, 5xx: `max-failures`) and cancelled crawls are never reused.
- A reused crawl keeps its first owner. Attaching or reusing does not count against the active-crawl cap and takes no token from
  the crawl-start bucket. `cached` in the answer says the crawl was reused.
- `DELETE /api/v1/crawls/{token}` is allowed only for the owner (403 otherwise), so one client cannot cancel a crawl another is
  waiting on.

## Consequences

- One page is fetched at most once per freshness window, whoever asks. Robots rules, page directives and per-host pacing are
  unchanged; deduplication only removes requests. A noarchive page is never returned from a reused crawl.
- A client that needs a newer copy than five minutes old cannot get one; that is the point.
- Breaking for clients that relied on a new `conversationId` to fetch a page again, and for clients that cancelled others' crawls.
