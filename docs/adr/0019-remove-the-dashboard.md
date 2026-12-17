# 0019. Remove the dashboard

Status: Accepted. Supersedes [0015](0015-dashboard-frontend.md).

## Context

ostra-crawler now has one purpose: crawl a site politely, clean what it fetched, and hand safe Markdown to an AI agent. The dashboard
(React frontend, Google sign-in, cookie sessions, CSRF and origin checks, CORS, SignalR and twelve read controllers behind it)
served people browsing hosts, pages, analytics and search. Agents use none of it, and it made up most of the API surface.

## Decision

The frontend, the SignalR hub and its event listener, the Google sign-in and cookie session code, the CSRF, origin and CORS
handling, and the twelve dashboard controllers (auth, me, hosts, host pages, host robots, host sitemaps, pages, job links,
job telemetry, crawl modes, analytics, search) are removed. API keys are the only way in: `X-Api-Key`, one key per client.

What stays: the crawl endpoints (`/api/v1/crawls`, the older `/api/v1/crawl-jobs`), the MCP endpoint, the health probes, and the
worker. The page result of a finished `page` crawl points at `GET /crawls/{token}/content`.

If a dashboard is wanted again, it comes back as a separate client of the agent API with its own small backend, not as part of
this API.

## Consequences

- Core ports and adapters that only the removed controllers read (analytics queries, host and page readers, the search query
  port used by `Ostra.Crawler.Mcp`) stay for now. The analytics queries went in [step 5](0020-remove-analytics.md); the rest go when the tables are dropped.
- Existing sessions and `Google:*`, `Auth:*` and `Cors:*` settings have no effect and can be deleted from deployments.
- `RateLimiting:SignInPermitsPerMinute` is gone.
