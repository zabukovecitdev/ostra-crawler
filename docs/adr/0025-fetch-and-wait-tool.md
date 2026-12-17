# 0025. fetch_page: one MCP call that fetches and waits

Status: Accepted

## Context

An agent needed three MCP tools to read one page: `start_crawl`, `get_crawl_status` in a loop, then `get_crawl_content`. Most
pages are ready in 1 to 6 seconds, so the loop cost the agent several tool calls and tokens for nothing.

## Decision

- `fetch_page` replaces `start_crawl`, which is removed in the same release with no alias. `wait` (default true) makes the call
  wait up to `waitSeconds` (default 30, at most `Mcp:FetchPage:MaxWaitSeconds`, 55); `wait` false returns the crawl id at once,
  as `start_crawl` did. `get_crawl_status` and `get_crawl_content` stay for slow pages and for crawls started with `wait` false.
- Settled means parsed, not indexed: `CrawlReadiness.IsSettled` is true when the crawl is done or its page is `Indexing`,
  `Indexed` or `NotIndexed`. By then the page policy (noarchive, canonical) is known. Search indexing stays out of the fetch path.
  Once settled with a page, the result says `completed` and `done` true, even while `get_crawl_status` still says `running`
  for the second it takes to index.
- The wait polls the database (`CrawlWaiter`: 250 ms, 500 ms, then 1 s) on `TimeProvider`. It ends at the deadline, when the
  request goes away, or on `ApplicationStopping`; each returns the not-ready result and the crawl carries on in the worker. Polling
  instead of `LISTEN` for v1: a listener needs a connection per replica, a dispatcher, reconnects and a poll fallback anyway,
  because `pg_notify` skips large envelopes and no event says "parsed". The worker's idle loops dominate the latency, not the poll.
- Not ready in time, and crawls that found no page (404, robots, blocked address), are normal results. Only an invalid request,
  the active-crawl cap and the crawl-start limit are tool errors. The agent learns something true about the page either way.
- The Markdown is returned as a slice (`maxChars`, default 20,000) cut after the last blank line before the limit (or else the last
  line break); `nextOffset` reads on. Slices do not parse Markdown, so one can end inside a code block; they are contiguous, so no
  text is lost. Repeat calls reuse the same crawl (ADR [0026](0026-deduplicate-by-page.md)), so reading a long page
  never fetches it again.
- The maximum wait is 55 s because proxies and ingresses often close idle requests at 60 s.
- MCP tool parameters are the tool's flat argument schema, so `FetchTools.cs` is exempt from the six-parameter rule (S107) in
  `.editorconfig`. Bundling them in an object would nest the arguments for every client.
- `PageFetcher` (start or reuse, wait, read one page, slice) lives in the API, not in the MCP class, so a REST `POST /api/v1/fetch`
  can reuse it later.

## Consequences

- MCP clients that call `start_crawl` break and must switch to `fetch_page` with `wait` false.
- A waiting call holds a request for up to 55 s and makes about two small queries a second. With the cap of five active crawls per
  client this is modest; if it is not, a `LISTEN` signal can wake waiters early, with the poll kept as the fallback.
- JavaScript pages can take longer than the wait (Chrome alone may take 45 s). The agent calls again with the same URL.
