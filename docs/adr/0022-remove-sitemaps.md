# 0022. Remove the sitemap subsystem

Status: Accepted

## Context

Sitemaps were read for two reasons: to seed a `site` crawl ([0008](0008-sitemaps.md)) and to show a host's sitemap in the dashboard.
The dashboard is gone ([0019](0019-remove-the-dashboard.md)) and a crawl fetches exactly the URL it is asked for
([0021](0021-one-url-per-crawl.md)), so nothing reads or needs a sitemap.

## Decision

- The sitemap loop, the seeding loop and everything only they used are removed: `Core/Sitemaps`, `ISitemapStore`, `ISitemapSource`,
  `ISitemapReader`, `ISiteSeedStore`, `HttpSitemapSource`, the Postgres adapters, `SitemapTimeoutSeconds` and the sitemap
  contracts. `CrawlSettings.SeedFromSitemap`, the `discovering` status and the `sitemap` field of the status are gone.
- Read ports whose only callers were the removed dashboard controllers go too: `ISiteReader`, `IJobPageReader`, `IJobProgressReader`
  and the site overview cache.
- Migration 035 drops `SitemapRequests`, `SitemapFiles`, `SitemapUrls` and `JobSeedHosts`. It cannot be reversed.
- A redirect of a seed to another allowed host still adds that host to the job; it no longer queues a sitemap walk.
- Robots rules, directives and per-host pacing are unchanged.

## Consequences

- A `site` crawl that is still running when this is deployed is no longer seeded. Let them finish first.
- Link following in the parser stays until its own clean-up: no new job asks for it, since every job has a depth of 0.
