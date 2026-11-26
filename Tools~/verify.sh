#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"

echo "== package layout"
python3 "$ROOT/Tools~/package_check.py"
echo "== example project"
python3 "$ROOT/Tools~/example_check.py"
echo "== iOS plugin"
bash "$ROOT/Tools~/verify-ios.sh"
echo "== C#"
bash "$ROOT/Tools~/verify-dotnet.sh"
echo "== Android library"
bash "$ROOT/Tools~/verify-android.sh"
echo "verify: all steps passed"
