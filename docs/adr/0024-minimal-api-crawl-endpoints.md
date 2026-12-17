# 0024. The API is one minimal-API group

Status: Accepted

## Context

After the dashboard went ([0019](0019-remove-the-dashboard.md)) the API had four controllers that all served `/api/v1/crawls`
(start, status, content, cancel). One analyzer rule (one responsibility per controller) had forced the split, and the Result to HTTP
mapping needed MVC types only to write a response.

## Decision

- `CrawlEndpoints.MapCrawlEndpoints()` maps one group, `/api/v1/crawls`, with four routes: `POST`, `GET /{token}`,
  `GET /{token}/content` and `DELETE /{token}`. The group requires authorization; `POST` also uses the crawl-start rate limit (since [0026](0026-deduplicate-by-page.md), taken only when a new crawl is inserted, and shared with MCP).
- The handlers are static methods in `CrawlHandlers`; routes and URLs are built in `CrawlRoutes`. No controllers and no MVC.
- `ToHttpResult()` replaces `ToProblem` and `ToActionResult`: a `Result` becomes `TypedResults` (200, or a problem with the status of
  its error type, plus `Retry-After` for 429). One place still maps errors to status codes.
- Routes, status codes, headers and bodies are unchanged. The only other endpoints are the health probes and `POST /mcp`, which
  were never controllers.

## Consequences

- No MVC pipeline, model binding or filters; request validation stays in `CrawlRequestMapper` and the handlers.
- A new route goes into `CrawlEndpoints` and `CrawlHandlers`. Tests call the handlers directly and the routes through a test host.
