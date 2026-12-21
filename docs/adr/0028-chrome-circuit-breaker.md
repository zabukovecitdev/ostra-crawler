# 0028. Chrome circuit breaker

Status: Accepted

## Context

JavaScript rendering needs a connection from the worker to Chrome over CDP. When Chrome is down, every render fails, and
the URL retry rules would spend the five attempts of each page. The faster connection retries of ADR 0004 would also send
those attempts within a few seconds.

## Decision

**Scope (`BrowserFetcher`, `ChromeCircuit`).** The circuit covers only the worker-to-Chrome CDP connection. There is no
per-website circuit. HTTP fetches that do not use JavaScript rendering do not consult the circuit.

**Open and trial.** Three Chrome connection failures in a row open the circuit for 30 seconds. While it is open, the
browser fetcher does not call Chrome. After the cooldown, one trial request is allowed. A successful Chrome connection
closes the circuit and resets the failure count. A failed trial opens the circuit again for another 30 seconds.

**Jobs wait (`FetchResponse.RendererUnavailable`, `Deferred`, `FetchRecorder`).** While the circuit is open, a URL that
needs JavaScript rendering is deferred: it stays Idle, keeps its failure count, and is due after the remaining cooldown.
The fetch is not stored, so `LastCrawlAt` stays empty and the job does not complete. The host pacing of the website does
not change, because no request went to that host.

**Website failures stay separate.** A failure while connecting to the CDP endpoint counts as a Chrome failure. A failure
while rendering a page, after Chrome is connected, is a website or render failure and does not open the circuit. A
successful Chrome connection resets the Chrome failure count even when the page itself fails.

**Per process, not Postgres.** Each worker holds its own Playwright connection to Chrome. Circuit state stays in that
process. Sharing it through Postgres would need a new table and locking, and would not make a worker's own CDP socket
healthier. After Chrome returns, each worker finds that out on its own trial. A few extra trials from several workers
are acceptable.

## Consequences

A Chrome outage no longer burns the five attempts of JavaScript pages. Those pages wait and can succeed after Chrome is
reachable again. Operators still need Chrome itself to recover; the circuit only stops the worker from calling it.
