# 0020. Remove analytics

Status: Accepted

## Context

The analytics queries (overview, per-host figures, status code classes, content types, timeseries with percentiles) fed the
dashboard charts. With the dashboard gone ([0019](0019-remove-the-dashboard.md)) nothing reads them, and they were the heaviest
SQL in the API.

## Decision

`IAnalyticsReader`, `PostgresAnalyticsReader`, `AnalyticsSql`, the analytics models and `AnalyticsWindow` are removed, with their
tests. The data they read (`UrlFetches` with its response times, sizes and status codes) is still written by the crawler and
stays in the schema; the `IX_UrlFetches_FetchedAt` index is dropped with the unused tables later.

## Consequences

- Nothing in the API reports response time percentiles or per-host figures. If an operator needs them, they come from the
  database or from metrics, not from the API.
