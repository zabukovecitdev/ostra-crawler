#!/usr/bin/env bash
# Drive the start-crawl feature: POST /api/v1/crawls, poll status, read Markdown content.
# Writes evidence under VERIFY_EVIDENCE_DIR from the active session (survives cleanup).
# Usage:
#   .cursor/skills/verify-ostra-crawler/helpers/drive-start-crawl.sh
# Optional env: SMOKE_URL (default https://example.com/), SMOKE_QUERY (default Example)
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
. "$SCRIPT_DIR/common.sh"

require_cmd curl
require_cmd jq
load_session

API="$VERIFY_API_BASE"
URL="${SMOKE_URL:-https://example.com/}"
QUERY="${SMOKE_QUERY:-Example}"
OUT="$VERIFY_EVIDENCE_DIR"
mkdir -p "$OUT"

pass() { printf '  PASS %s\n' "$1"; }
fail() { printf '  FAIL %s\n' "$1" >&2; exit 1; }

echo "Drive start-crawl against $API url=$URL"

# SSRF guard still works (side-effect check before the real crawl).
private_code="$(curl -sS -o "$OUT/private-url-response.json" -w '%{http_code}' \
  -H "X-Api-Key: $DASHBOARD_API_KEY" -H 'Content-Type: application/json' \
  -d '{"url":"http://localhost/"}' "$API/api/v1/crawls")"
[ "$private_code" = 400 ] && pass "private URL refused (400)" || fail "private URL expected 400, got $private_code"

start_body="$(curl -sS --fail-with-body -H "X-Api-Key: $DASHBOARD_API_KEY" \
  -H 'Content-Type: application/json' \
  -d "{\"url\":\"$URL\"}" "$API/api/v1/crawls")"
printf '%s\n' "$start_body" >"$OUT/start-crawl-response.json"
token="$(jq -r .token <<<"$start_body")"
[ -n "$token" ] && [ "$token" != null ] && pass "crawl started token=$token" || fail "no token in start response: $start_body"
printf '%s\n' "$token" >"$OUT/crawl-token.txt"

done=0
for _ in $(seq 1 300); do
  status_body="$(curl -sS --fail-with-body -H "X-Api-Key: $DASHBOARD_API_KEY" "$API/api/v1/crawls/$token")"
  printf '%s\n' "$status_body" >"$OUT/crawl-status.json"
  if jq -e '.done == true' >/dev/null <<<"$status_body"; then
    done=1
    break
  fi
  sleep 1
done
[ "$done" = 1 ] && pass "crawl done" || fail "crawl not done after 300s: $(cat "$OUT/crawl-status.json")"

status="$(jq -r .status <"$OUT/crawl-status.json")"
[ "$status" = completed ] && pass "status=completed" || fail "status=$status (expected completed)"
jq -e '.counts.discovered == 1' >/dev/null <"$OUT/crawl-status.json" \
  && pass "discovered==1 (single-URL crawl)" \
  || fail "expected discovered==1: $(cat "$OUT/crawl-status.json")"

content_body="$(curl -sS --fail-with-body -H "X-Api-Key: $DASHBOARD_API_KEY" \
  "$API/api/v1/crawls/$token/content")"
printf '%s\n' "$content_body" >"$OUT/crawl-content.json"
jq -e '.items | length >= 1' >/dev/null <<<"$content_body" || fail "no content items: $content_body"
markdown="$(jq -r '.items[0].markdown' <<<"$content_body")"
printf '%s\n' "$markdown" >"$OUT/page.markdown"
grep -qi "$QUERY" <<<"$markdown" && pass "Markdown contains \"$QUERY\"" || fail "Markdown lacks \"$QUERY\""

# Compose logs as supporting evidence (API + worker for this run).
compose logs --no-color --tail=100 api worker >"$OUT/compose-api-worker.log" 2>&1 || true

cat >"$OUT/SUMMARY.md" <<EOF
# start-crawl evidence

- run_id: $VERIFY_RUN_ID
- api: $API
- url: $URL
- token: $token
- status: $status
- discovered: $(jq -r .counts.discovered <"$OUT/crawl-status.json")
- markdown_bytes: $(wc -c <"$OUT/page.markdown")
- captured_at: $(date -u +%Y-%m-%dT%H:%M:%SZ)

Files: start-crawl-response.json, crawl-status.json, crawl-content.json, page.markdown,
private-url-response.json, compose-api-worker.log, crawl-token.txt
EOF

printf 'evidence written to %s\n' "$OUT"
printf 'drive-start-crawl ok\n'
