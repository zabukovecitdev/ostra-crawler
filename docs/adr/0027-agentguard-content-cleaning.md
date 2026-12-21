# 0027. AgentGuard cleans crawled Markdown

Status: Accepted

## Context

Crawled pages are untrusted. They can hide instructions for a later LLM stage in ordinary prose, or smuggle them
with invisible Unicode (zero-width characters, BiDi overrides, Unicode tags). `IContentCleaner` sits after
conversion in `MarkdownPipeline` and was a pass-through (`PassthroughContentCleaner`).

AgentGuard 0.16.0 ships offline rules for this. The umbrella `AgentGuard` package also pulls ONNX Defender and PII
engines. `AgentGuard.Core` alone is enough for Unicode stripping and regex-based indirect injection sanitization.

## Decision

- Adapters depend on **`AgentGuard.Core` 0.16.0** (not the umbrella package).
- `AgentGuardContentCleaner` is the `IContentCleaner` registration. It never blocks or fails a page: it returns
  cleaned text as `Result.Ok`.
- **Invisible Unicode** uses `InputNormalizationRule` with only `StripInvisibleUnicode = true`. Base64, hex,
  reversed-text, homoglyph and leetspeak decoding stay off so Markdown code fences and ordinary UTF-8 (for example
  Slovenian `čšž`) are not rewritten.
- **Indirect prompt injection** uses `RetrievalGuardrailRule.EvaluateChunks` with
  `RetrievalFilterAction.Sanitize` and `ToolRiskLevel.Medium`. Sanitize replaces the paragraph that holds a match
  with `[FILTERED]` and keeps the rest of the page. Medium catches instruction overrides and jailbreaks without
  the High-tier false positives on ordinary wording such as "system prompt template". Secrets and PII filters stay
  off: this step only cleans injection and smuggled Unicode.
- **Fail closed on incomplete scans.** Under Sanitize, AgentGuard still drops a chunk when the scan cannot finish
  (`TriggeredFilter = scan-incomplete`): a regex match exceeds the 200 ms budget, or encoded-payload decoding hits
  `MaxDecodedLength` (262,144 characters), which is well below `StoredContent.MaxBytes` (2 MiB). In that case
  `ApprovedChunks` is empty. `Clean` must not return the raw input; it returns `Result.Ok("[FILTERED]")`, using the
  same `SanitizationReplacement` constant as `RetrievalGuardrailOptions.SanitizationReplacement`.
- `PassthroughContentCleaner` remains in the tree for tests and local overrides; production DI uses
  `AgentGuardContentCleaner`.

## Consequences

- Markdown served from the crawl pipeline is safer to feed to an LLM, at the cost of one offline regex pass per page.
- A page that is only an injection may become `[FILTERED]` alone. Mixed pages keep non-matching paragraphs.
- A page that exhausts the injection scan (large base64/hex runs or a regex timeout) is also replaced with
  `[FILTERED]` rather than passed through unsanitized.
- Central package pins for `Microsoft.Extensions.Logging.Abstractions` and
  `Microsoft.Extensions.DependencyInjection.Abstractions` move to 10.0.12 so they meet AgentGuard.Core's minimums under
  transitive pinning.
- Raising the risk level to High, or turning on encoding normalisation, needs a new decision: both increase false
  positives on technical documentation.
