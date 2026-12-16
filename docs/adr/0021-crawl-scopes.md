# 0021. Crawl scopes

Status: Accepted

## Context

[ADR 0018](0018-crawl-modes.md) made a crawl mode a named preset of the settings, with an `Overridable` list, a configuration section
(`Crawler:Modes`) and a validator. The presets existed so a dashboard could offer a picker and an operator could add modes. The
dashboard is gone ([0019](0019-remove-the-dashboard.md)), and an agent needs one of two things: one page, or a whole site.

## Decision

A crawl has a **scope**, `page` or `site`, fixed in code (`CrawlScopes` in `Core/Domain`). `CrawlPreset`, `CrawlPresetOptions`,
`OverridableSettings`, the preset validator and `Crawler:Modes` are removed. `spider` is gone: following links out to other hosts is
no longer a way to start a crawl.

- `POST /api/v1/crawls` takes `scope` (was `mode`) and `renderJs` (was `useJsRendering`). `linkLimit` is allowed for a `site` only.
  `maxDepth` and `followExternalLinks` are no longer request fields.
- Chrome rendering stays. It is the `renderJs` switch of each crawl.
- The crawl status and the start answer return `scope` (was `mode`).
- The engine still reads `CrawlSettings` and never the scope name, as in 0018. The scope is stored in `CrawlJobs.Mode`, which keeps its
  name, so there is no migration. Jobs made before this change keep `spider` or `custom` there and keep working.
- `/api/v1/crawl-jobs` (list, create, actions, pages, links, progress, events) is removed with its DTOs and requests. A crawl is
  started and read through `/api/v1/crawls` and the MCP tools.

## Consequences

- Breaking change for REST and MCP clients: `mode` is `scope`, `useJsRendering` is `renderJs`, `maxDepth` and `followExternalLinks` are ignored when a client still sends them.
- A new scope is a code change in `CrawlScopes` and the mapper, with tests.
- `CrawlLimits.MaxDepth` is removed with the `maxDepth` override.
- Core ports and adapters that only the removed controllers used stay until the schema clean-up step.
