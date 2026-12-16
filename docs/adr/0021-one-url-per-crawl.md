# 0021. One URL per crawl

Status: Accepted

## Context

[ADR 0018](0018-crawl-modes.md) made a crawl mode a named preset of the settings, with an `Overridable` list, a configuration section
(`Crawler:Modes`) and a validator. The presets existed so a dashboard could offer a picker and an operator could add modes. The
dashboard is gone ([0019](0019-remove-the-dashboard.md)), and an agent asks for the pages it needs.

## Decision

There are no modes or scopes. A crawl fetches exactly the URL it is asked for, and the pipeline processes it into Markdown: no link
following, no sitemap seeding, no depth. `CrawlPreset`, `CrawlPresetOptions`, `OverridableSettings`, the preset validator and
`Crawler:Modes` are removed.

- `POST /api/v1/crawls` takes `{ conversationId, url, renderJs? }`. `mode`/`scope`, `linkLimit`, `maxDepth`, `followExternalLinks`
  and `useJsRendering` are gone. The MCP `start_crawl` takes `url`, `conversationId` and `renderJs`. To read several pages, a client
  starts one crawl per URL.
- Chrome rendering stays, as the per-crawl `renderJs` switch.
- Every new job has `CrawlSettings.SinglePage` (depth 0, redirects of the seed may lead to any host, the status shows the page).
  Robots, directives and per-host pacing are unchanged.
- The engine still reads `CrawlSettings`. The job keeps the `CrawlJobs.Mode` column, written as `page`, so there is no migration and
  older rows (`site`, `spider`, `custom`) keep working. The API no longer returns a mode.
- `/api/v1/crawl-jobs` (list, create, actions, pages, links, progress, events) is removed with its DTOs and requests.

## Consequences

- Breaking change for REST and MCP clients: `mode` and `useJsRendering` are gone, `renderJs` replaces the latter. Unknown request
  fields are ignored.
- `CrawlLimits.MaxDepth` and `MaxLinkLimit` are removed.
- Sitemap seeding, link following and the code only they use stay in the worker until the clean-up step (step 7).
