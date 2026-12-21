#!/usr/bin/env bash
# Shared paths and helpers for verify-ostra-crawler. Source from the other scripts.
set -euo pipefail

SKILL_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
REPO_ROOT="$(cd "$SKILL_DIR/../../.." && pwd)"
SCRATCH_DIR="${VERIFY_SCRATCH_DIR:-$SKILL_DIR/.scratch}"
SESSION_FILE="$SCRATCH_DIR/session.env"
ENV_FILE="$SCRATCH_DIR/compose.env"
COMPOSE_PROJECT="${VERIFY_COMPOSE_PROJECT:-ostra-verify}"
API_BASE="${VERIFY_API_BASE:-http://127.0.0.1:5080}"
EVIDENCE_ROOT="${VERIFY_EVIDENCE_DIR:-/tmp/ostra-crawler-verify-evidence}"

require_cmd() {
  command -v "$1" >/dev/null 2>&1 || {
    printf 'missing required command: %s\n' "$1" >&2
    exit 1
  }
}

load_session() {
  [ -f "$SESSION_FILE" ] || {
    printf 'no active verify session at %s (run helpers/launch.sh first)\n' "$SESSION_FILE" >&2
    exit 1
  }
  # shellcheck disable=SC1090
  set -a
  # shellcheck disable=SC1090
  . "$SESSION_FILE"
  set +a
}

compose() {
  docker compose \
    --project-directory "$REPO_ROOT" \
    --env-file "$ENV_FILE" \
    -p "$COMPOSE_PROJECT" \
    "$@"
}

api_key() {
  [ -n "${DASHBOARD_API_KEY:-}" ] || {
    printf 'DASHBOARD_API_KEY is unset\n' >&2
    exit 1
  }
  printf '%s' "$DASHBOARD_API_KEY"
}

curl_api() {
  curl -sS --fail-with-body -H "X-Api-Key: $(api_key)" "$@"
}
