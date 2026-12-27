#!/usr/bin/env bash
# Deterministic verification gate for ScreenTask (WinForms, net10.0-windows).
# Mirrors .github/workflows/ci.yml. Runs on Windows (Git Bash), macOS, and Linux.
set -euo pipefail
cd "$(dirname "$0")/.."

SLN="ScreenTask.sln"
IS_WINDOWS=0
case "$(uname -s)" in
  MINGW* | MSYS* | CYGWIN*) IS_WINDOWS=1 ;;
esac

# Non-Windows hosts can build Windows-targeted projects but cannot run them.
if [[ "$IS_WINDOWS" -eq 0 ]]; then
  export EnableWindowsTargeting=true
fi

step() { echo "[verify] $*"; }

step "secret-leak guard"
if git ls-files | grep -E '(^|/)\.env(\.|$)|\.kdbx$|\.p8$|\.p12$|\.pfx$|\.snk$|\.keystore$'; then
  echo "[verify] ERROR: a secret file is tracked in git." >&2
  exit 1
fi
if git grep -nE -e '-----BEGIN [A-Z ]*PRIVATE KEY-----' -e 'gh[pousr]_[A-Za-z0-9]{36}' -e 'github_pat_[A-Za-z0-9_]{60,}' -- ':!scripts/verify.sh'; then
  echo "[verify] ERROR: a private key or GitHub token is in tracked files." >&2
  exit 1
fi

step "dotnet restore"
dotnet restore "$SLN"

step "node -c web viewer scripts and i18n parity"
node -c ScreenTask/WebServer/viewer-i18n.js
node -c ScreenTask/WebServer/viewer.js
node scripts/check-viewer-i18n.mjs

step "dotnet format --verify-no-changes"
dotnet format "$SLN" --verify-no-changes --no-restore

step "dotnet build -c Release (zero warnings)"
dotnet build "$SLN" --no-restore -c Release -warnaserror

if [[ "$IS_WINDOWS" -eq 1 ]]; then
  step "dotnet test -c Release"
  dotnet test "$SLN" --no-build -c Release
else
  echo "[verify] SKIP dotnet test: host $(uname -s) has no Microsoft.WindowsDesktop.App runtime."
  echo "[verify] SKIP The full xUnit suite runs on windows-latest in .github/workflows/ci.yml."
fi

step "All checks passed."
