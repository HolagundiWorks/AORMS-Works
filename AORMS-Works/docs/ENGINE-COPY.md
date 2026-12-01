# The drafting engine copy (`engine/`)

AORMS-Works draws with its own copy of the MynaCAD crates that the C ABI host (`aad_host.dll`) needs. It is a copy, not a reference: AORMS-Works builds
from its own folder (owner decision, 2026-11-30: "independent software, not depending on CAD and Ops"), and a change to MynaCAD does not
change AORMS-Works until it is brought across on purpose.

## What was copied

From MynaWorks `MynaCAD/` at commit `f919b55` (2026-11-30), unchanged except where listed below:

- the crates `aad-host`, `agent`, `auditor`, `color`, `doc`, `dwg`, `dxf`, `engine`, `fonts`, `geodb`, `geom`, `io`, `llm`, `odp`, `param`,
  `render`, `vello` (the dependency closure of `aad-host`; `cargo tree -p aad-host`);
- `assets/` (smart blocks, the specification index, block and furniture libraries, the icon set), which the engine embeds or its tests read;
- `examples/apartment.dxf` and `tools/quality/synthetic.rs` (a test and the benchmarks use them);
- `Cargo.lock`, `rustfmt.toml`, `clippy.toml`, `LICENSE-MIT`, `LICENSE-APACHE`, `NOTICE`, `ATTRIBUTION.md`, `THIRD_PARTY_LICENSES.md`.

Not copied: MynaCAD's egui UI (`ui-egui`), its MCP server (`mcp`), its applications (`aad`, `aad-cli`, `aad-web`, the WinUI shell), `xtask` and
its documentation. AORMS-Works's window is the WinUI app in `app/`; the engine is reached only through `aad_host.dll`.

## Changes made in the copy

| Change | Why |
|---|---|
| `Cargo.toml` is a new workspace file: members `crates/*`, the UI dependencies removed, `repository` points at MynaWorks | The workspace holds only the copied crates |
| `Cargo.lock`: entries for crates outside the copy dropped by Cargo; no version changed | Same dependency versions as MynaCAD at the copy |
| `auditor`: the four tests that check MynaCAD's own source tree (menu catalog, WinUI shell) run that check only when a MynaCAD tree is found (`AAD_REPO_ROOT` or a checkout above); otherwise `finds_this_workspace` checks that the error names `AAD_REPO_ROOT` | The auditor is a MynaCAD development tool; the copy has no MynaCAD source tree. Run against one with `AAD_REPO_ROOT=<MynaCAD>`: all 11 pass |

## Bringing changes across

Both directions are deliberate, reviewed changes, never an automatic sync:

1. Make the change in one tree with its tests.
2. Apply the same change to the other (`git diff` of the crate, applied with `git apply --directory`), run that tree's tests, and record the
   MynaCAD commit it corresponds to in the table above.
3. Keep the rules MynaCAD's engine follows (MynaCAD `CLAUDE.md`): no panics in non-test code, `Result` errors, hostile-input limits,
   clean-room assets, and no AGPL code (MynaWorks `tools/check-layout.sh` fails on an AGPL header under `engine/`).

The project file contract (`.acly`, [ACLY-PROJECT-FILE.md](ACLY-PROJECT-FILE.md)) and the shared configuration fixtures
(`crates/odp/tests/fixtures/config`, the same files as `app/Office.Shared.Tests/Fixtures/config`) must stay the same in AORMS-Works, MynaCAD and
MynaOps, because the three programs open the same files.

## What was run (2026-11-30, Linux)

- `cargo test --workspace --exclude aad-host` in `engine/`: 1,543 passed, 4 failed before the auditor change above, all four in `aad-auditor`
  (no MynaCAD source tree); after it `aad-auditor` passes 11 of 11, with and without `AAD_REPO_ROOT`.
- `cargo check --locked --workspace --exclude aad-host` in a copy of `AORMS-Works/` alone, outside the repository: passes.
- `cargo fmt --all --check` in `engine/`: passes.
- Not run: `aad-host` (builds only on Windows; MynaCAD's `aad-host` does not build on Linux either) and `cargo clippy`.
