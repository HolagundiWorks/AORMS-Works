#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-or-later
# The source layout keeps the licences apart (docs/LICENSING-REVIEW.md, question 5): MynaCAD (MIT OR Apache-2.0) and MynaUI (MIT) never carry
# AGPL code, and no MynaCAD or MynaUI project references a MynaOps project. Run from the repository root; exits non-zero on a violation.
set -euo pipefail
cd "$(dirname "$0")/.."
fail=0
agpl=$(grep -rlE "SPDX-License-Identifier:[[:space:]]*AGPL" MynaCAD MynaUI --include='*.rs' --include='*.cs' --include='*.xaml' --include='*.toml' --include='*.csproj' --include='*.ps1' --include='*.sh' 2>/dev/null || true)
if [ -n "$agpl" ]; then
  echo "AGPL licence header in a MynaCAD or MynaUI file:"; echo "$agpl"; fail=1
fi
refs=$(grep -rlE "Include=\"[^\"]*MynaOPS|Include=\"[^\"]*BBSDesktop" MynaCAD MynaUI --include='*.csproj' --include='*.props' --include='*.targets' 2>/dev/null || true)
if [ -n "$refs" ]; then
  echo "A MynaCAD or MynaUI project references MynaOps:"; echo "$refs"; fail=1
fi
deps=$(grep -rlE "path *= *\"[^\"]*MynaOPS" MynaCAD --include='Cargo.toml' 2>/dev/null || true)
if [ -n "$deps" ]; then
  echo "A MynaCAD crate depends on a path under MynaOPS:"; echo "$deps"; fail=1
fi
if [ "$fail" -eq 0 ]; then echo "layout: MynaCAD and MynaUI carry no AGPL code and no MynaOps references"; fi
exit "$fail"
