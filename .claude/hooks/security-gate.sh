#!/usr/bin/env bash
# Guardrail: bloquea git commit/push y creación de PR si hay hallazgos
# CRITICAL/HIGH con status "open" en .claude/security/findings.json.
# Hook PreToolUse (matcher: Bash). Exit 2 = bloquear y devolver stderr a Claude.
set -euo pipefail

input=$(cat)
cmd=$(printf '%s' "$input" | jq -r '.tool_input.command // empty')

# Solo actuar en operaciones que publican código
if ! printf '%s' "$cmd" | grep -Eq '(^|[;&|[:space:]])(git[[:space:]]+(-C[[:space:]]+[^[:space:]]+[[:space:]]+)?(commit|push)|gh[[:space:]]+pr[[:space:]]+create)\b'; then
  exit 0
fi

root="${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null || pwd)}"
file="$root/.claude/security/findings.json"

if [ ! -f "$file" ]; then
  echo "BLOQUEADO: no hay escaneo de seguridad. Ejecuta el agente security-auditor antes de commit/push." >&2
  exit 2
fi

blocking=$(jq -r '[.findings[]? | select((.severity=="CRITICAL" or .severity=="HIGH") and .status=="open")]
  | .[] | "  - [\(.severity)] \(.id): \(.title) (\(.file // "?"))"' "$file")

if [ -n "$blocking" ]; then
  {
    echo "BLOQUEADO por security-gate: hay hallazgos CRITICAL/HIGH abiertos."
    echo "$blocking"
    echo "Corrígelos primero y vuelve a lanzar el agente security-auditor para actualizar findings.json."
  } >&2
  exit 2
fi
exit 0
