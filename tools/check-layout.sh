#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-or-later
# The source layout keeps the products and licences apart (docs/LICENSING-REVIEW.md, question 5; AORMS-Works/README.md):
#  - MynaCAD (MIT OR Apache-2.0) and MynaUI (MIT) never carry AGPL code, and no MynaCAD or MynaUI project references a MynaOps project;
#  - AORMS-Works builds from its own folder: none of its project, build or installer files points into MynaCAD, MynaOPS or MynaUI, and its engine
#    copy (MIT OR Apache-2.0, like MynaCAD) carries no AGPL code;
#  - MynaCAD, MynaOPS and MynaUI never point into AORMS-Works.
# Run from the repository root; exits non-zero on a violation.
set -euo pipefail
cd "$(dirname "$0")/.."
fail=0
src=(--include='*.rs' --include='*.cs' --include='*.xaml' --include='*.toml' --include='*.csproj' --include='*.ps1' --include='*.sh')
build=(--include='*.csproj' --include='*.props' --include='*.targets' --include='Cargo.toml' --include='CMakeLists.txt' --include='*.iss' --include='*.ps1' --include='*.sln')

agpl=$(grep -rlE "SPDX-License-Identifier:[[:space:]]*AGPL" MynaCAD MynaUI AORMS-Works/engine "${src[@]}" 2>/dev/null || true)
if [ -n "$agpl" ]; then
  echo "AGPL licence header in a MynaCAD, MynaUI or AORMS-Works engine file:"; echo "$agpl"; fail=1
fi
refs=$(grep -rlE "Include=\"[^\"]*MynaOPS|Include=\"[^\"]*BBSDesktop" MynaCAD MynaUI --include='*.csproj' --include='*.props' --include='*.targets' 2>/dev/null || true)
if [ -n "$refs" ]; then
  echo "A MynaCAD or MynaUI project references MynaOps:"; echo "$refs"; fail=1
fi
deps=$(grep -rlE "path *= *\"[^\"]*MynaOPS" MynaCAD --include='Cargo.toml' 2>/dev/null || true)
if [ -n "$deps" ]; then
  echo "A MynaCAD crate depends on a path under MynaOPS:"; echo "$deps"; fail=1
fi
out=$(grep -rnE "(\.\.[\\/])+(MynaCAD|MynaOPS|MynaUI)([\\/\"]|$)|MynaWorks[\\/](MynaCAD|MynaOPS|MynaUI)" AORMS-Works "${build[@]}" 2>/dev/null || true)
if [ -n "$out" ]; then
  echo "An AORMS-Works project, build or installer file points outside AORMS-Works:"; echo "$out"; fail=1
fi
into=$(grep -rnE "(\.\.[\\/])+AORMS-Works([\\/\"]|$)" MynaCAD MynaOPS MynaUI "${build[@]}" 2>/dev/null || true)
if [ -n "$into" ]; then
  echo "A MynaCAD, MynaOps or MynaUI file points into AORMS-Works:"; echo "$into"; fail=1
fi
if [ "$fail" -eq 0 ]; then
  echo "layout: MynaCAD, MynaUI and the AORMS-Works engine carry no AGPL code; MynaCAD and MynaUI do not reference MynaOps; AORMS-Works stands alone"
fi
exit "$fail"
