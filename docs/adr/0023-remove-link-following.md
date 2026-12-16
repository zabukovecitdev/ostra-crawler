# 0023. Remove link following

Status: Accepted

## Context

A crawl fetches exactly the URL it is asked for ([0021](0021-one-url-per-crawl.md)), so the parser no longer has any link to
follow. The sitemap code that seeded crawls is already gone ([0022](0022-remove-sitemaps.md)).

## Decision

- The parser queues nothing: `LinkSelector`, `JobScope`, `PageLinkPreparer`, the link rules (`RelLinkRule`), the redirect-like
  sources (`MetaRefreshSource`, `CanonicalTargetSource`) and `ILinkFollowRule` / `IRedirectSource` are removed. A canonical that
  names another page still keeps the copy out of the index; it is no longer queued.
- `ParseResult` is the page and its policy. The parser no longer extracts links, and the `Links` table is dropped (migration 036,
  irreversible).
- The dashboard read models that read the link table or the page list are removed with it: `IPageReader` keeps only
  `ListStoredPages`, which feeds `GET /crawls/{token}/content`.
- `NoFollowRule` and the other policy rules stay, and so do robots.txt, `noindex`, the canonical rule, the directives and per-host
  pacing: they decide what is stored and indexed, and are unchanged.
- The end-to-end test crawls three seeds (a page, a robots-disallowed page and a failing page) instead of a whole site.

## Consequences

- Rows of old multi-page jobs keep working; nothing new adds depth.
- Redirects of a seed are still followed and stored (`RedirectScope`).
