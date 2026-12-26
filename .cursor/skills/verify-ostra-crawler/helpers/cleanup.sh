#!/usr/bin/env bash
# Tear down only the compose project started by helpers/launch.sh.
# Preserves evidence under VERIFY_EVIDENCE_DIR. Never kills by process name.
# Usage:
#   .cursor/skills/verify-ostra-crawler/helpers/cleanup.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
. "$SCRIPT_DIR/common.sh"

require_cmd docker

if [ ! -f "$SESSION_FILE" ]; then
  printf 'no session file at %s — nothing to clean up\n' "$SESSION_FILE"
  exit 0
fi

# shellcheck disable=SC1090
set -a
# shellcheck disable=SC1090
. "$SESSION_FILE"
set +a

EVIDENCE_KEEP="${VERIFY_EVIDENCE_DIR:-}"
PROJECT="${VERIFY_COMPOSE_PROJECT:-$COMPOSE_PROJECT}"

printf 'stopping compose project %s (volumes removed)\n' "$PROJECT"
# Scope teardown to the project name recorded at launch — never docker kill by image/name globally.
compose down -v --remove-orphans

rm -f "$SESSION_FILE" "$ENV_FILE"
# Leave the scratch directory itself; empty is fine.
rmdir "$SCRATCH_DIR" 2>/dev/null || true

if [ -n "$EVIDENCE_KEEP" ] && [ -d "$EVIDENCE_KEEP" ]; then
  printf 'evidence preserved at %s\n' "$EVIDENCE_KEEP"
else
  printf 'warning: evidence directory missing after cleanup\n' >&2
fi

printf 'cleanup ok\n'
