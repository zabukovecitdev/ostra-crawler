#!/usr/bin/env bash
# Read-only check that the launched verify instance is worth driving.
# Usage:
#   .cursor/skills/verify-ostra-crawler/helpers/doctor.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
. "$SCRIPT_DIR/common.sh"

require_cmd curl
require_cmd jq
load_session

API="$VERIFY_API_BASE"
pass() { printf '  PASS %s\n' "$1"; }
fail() { printf '  FAIL %s\n' "$1" >&2; exit 1; }

echo "Doctor against $API"

ready="$(curl -sS --fail-with-body "$API/health/ready" || true)"
printf '%s' "$ready" | grep -qi 'Healthy' && pass "/health/ready is Healthy" || fail "/health/ready not Healthy: $ready"

live="$(curl -sS --fail-with-body "$API/health/live" || true)"
printf '%s' "$live" | grep -qi 'Healthy' && pass "/health/live is Healthy" || fail "/health/live not Healthy: $live"

code="$(curl -sS -o /dev/null -w '%{http_code}' "$API/api/v1/crawls/$(cat /proc/sys/kernel/random/uuid)")"
[ "$code" = 401 ] && pass "protected route without key returns 401" || fail "expected 401 without key, got $code"

missing="$(cat /proc/sys/kernel/random/uuid)"
code="$(curl -sS -o /dev/null -w '%{http_code}' -H "X-Api-Key: $DASHBOARD_API_KEY" "$API/api/v1/crawls/$missing")"
[ "$code" = 404 ] && pass "authenticated miss returns 404" || fail "expected 404 with key, got $code"

if ! compose ps --format '{{.Service}} {{.State}}' | grep -q '^worker running'; then
  fail "worker container is not running"
fi
pass "worker container is running"

printf 'doctor ok\n'
