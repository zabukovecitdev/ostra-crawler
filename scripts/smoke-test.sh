#!/usr/bin/env bash
# Checks a running stack (docker compose up) end to end: the API probes, API auth, a real crawl of one public page,
# its cleaned Markdown through the content endpoint, and the MCP endpoint.
#   DASHBOARD_API_KEY=... scripts/smoke-test.sh
# SMOKE_URL (default https://example.com/) is the page to crawl; SMOKE_QUERY a word it contains.
# Nothing here depends on what a third-party site serves beyond that.
set -euo pipefail

API="${API:-http://127.0.0.1:5080}"
URL="${SMOKE_URL:-https://example.com/}"
QUERY="${SMOKE_QUERY:-Example}"
KEY="${DASHBOARD_API_KEY:?Set DASHBOARD_API_KEY}"

pass() { printf '  PASS %s\n' "$1"; }
fail() { printf '  FAIL %s\n' "$1" >&2; exit 1; }
call() { curl -sS --fail-with-body -H "X-Api-Key: $KEY" "$@"; }
api() {
    local body
    body=$(call "$API$1") || { printf '  GET %s answered: %s\n' "$1" "$body" >&2; return 1; }
    printf '%s' "$body"
}
post() {
    local body
    body=$(call -H 'Content-Type: application/json' -d "$2" "$API$1") || fail "POST $1 $2 answered: $body"
    printf '%s' "$body"
}

wait_for() {
    local description="$1" seconds="$2"
    shift 2
    for _ in $(seq "$seconds"); do
        if "$@" > /dev/null 2>&1; then pass "$description"; return; fi
        sleep 1
    done
    "$@" || true
    fail "$description (gave up after ${seconds}s)"
}

new_uuid() { cat /proc/sys/kernel/random/uuid; }
start_crawl() { post /api/v1/crawls "$1" | jq -r .token; }
crawl_status() { api "/api/v1/crawls/$1"; }
crawl_done() { crawl_status "$1" | tee /dev/stderr | jq -e '.done == true' > /dev/null; }
expect_status() {
    local expected="$1" description="$2" path="$3" body="${4:-}" out code
    out=$(curl -s -w '\n%{http_code}' -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' ${body:+-d "$body"} "$API$path")
    code=${out##*$'\n'}
    [ "$code" = "$expected" ] && pass "$description ($expected)" || fail "$description answered $code, expected $expected: ${out%$'\n'*}"
}

echo "API"
wait_for "API is ready (/health/ready)" 180 curl -sS --fail-with-body "$API/health/ready"
curl -sS --fail-with-body "$API/health/live" > /dev/null && pass "API is live (/health/live)" || fail "API /health/live failed"
missing=$(new_uuid)
expect_status 404 "API answers with the API key" "/api/v1/crawls/$missing"
code=$(curl -s -o /dev/null -w '%{http_code}' "$API/api/v1/crawls/$missing")
[ "$code" = 401 ] && pass "API refuses a call without a key (401)" || fail "API without a key answered $code, expected 401"

echo "Crawl"
expect_status 400 "a private address is refused" /api/v1/crawls "{\"url\":\"http://localhost/\"}"

token=$(start_crawl "{\"url\":\"$URL\"}")
[ -n "$token" ] && [ "$token" != null ] && pass "crawl $token started" || fail "crawl not started"
wait_for "crawl completes" 300 crawl_done "$token"
[ "$(crawl_status "$token" | jq -r .status)" = completed ] && pass "crawl completed" || fail "crawl did not complete: $(crawl_status "$token")"
crawl_status "$token" | jq -e '.counts.discovered == 1' > /dev/null && pass "only the requested page was fetched" || fail "crawl fetched more than the requested page: $(crawl_status "$token")"
content=$(api "/api/v1/crawls/$token/content")
jq -e '.items | length >= 1' > /dev/null <<< "$content" || fail "crawl has no content: $content"
jq -r '.items[0].markdown' <<< "$content" | grep -qi "$QUERY" && pass "content is Markdown containing \"$QUERY\"" || fail "Markdown lacks \"$QUERY\": $content"

echo "MCP"
tools=$(curl -sS --fail-with-body -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
    -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}' "$API/mcp")
for tool in fetch_page get_crawl_status get_crawl_content; do
    grep -q "$tool" <<< "$tools" && pass "MCP lists $tool" || fail "MCP does not list $tool: $tools"
done
grep -q start_crawl <<< "$tools" && fail "MCP still lists start_crawl: $tools" || pass "MCP no longer lists start_crawl"
fetched=$(curl -sS --fail-with-body -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
    -d "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"fetch_page\",\"arguments\":{\"url\":\"$URL\"}}}" "$API/mcp")
markdown=$(sed -n 's/^data: //p' <<< "$fetched" | jq -r '.result.content[0].text' | jq -r '.markdown // empty')
grep -qi "$QUERY" <<< "$markdown" && pass "fetch_page returns Markdown containing \"$QUERY\"" || fail "fetch_page Markdown lacks \"$QUERY\": $fetched"

echo "All checks passed."
