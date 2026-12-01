# Licensing

AORMS-Works is open source and dual-licensed by **Human Centric Works, Hospet**. You may use it under **either**:

1. the **GNU Affero General Public License v3.0 or later** ([LICENSE](LICENSE)), or
2. a **commercial licence** from Human Centric Works that lifts the AGPL's copyleft and network-source obligations, on the same terms as the
   one offered for MynaOps. Contact: support@hcworks.in · https://hcworks.in

The AGPL applies because AORMS-Works contains the MynaOps operations code (AGPL-3.0-or-later). Parts of it keep their own, permissive licences, and
may be used on their own under them:

| Part | Licence | Text |
|---|---|---|
| `engine/` (the drafting engine crates, `aad_host.dll`) | MIT OR Apache-2.0 | [engine/LICENSE-MIT](engine/LICENSE-MIT), [engine/LICENSE-APACHE](engine/LICENSE-APACHE), [engine/NOTICE](engine/NOTICE) |
| `app/O.Ui/` (shared WinUI controls) | MIT | [app/O.Ui/LICENSE](app/O.Ui/LICENSE) |
| everything else in this folder | AGPL-3.0-or-later or commercial | [LICENSE](LICENSE) |

Rules that keep this true (checked by MynaWorks `tools/check-layout.sh`): no AGPL-licensed file is added under `engine/`, and the engine never
links AGPL code. Third-party licences: [engine/THIRD_PARTY_LICENSES.md](engine/THIRD_PARTY_LICENSES.md) for the Rust dependencies,
[engine/ATTRIBUTION.md](engine/ATTRIBUTION.md) for the engine's assets, [NOTICE](NOTICE) for the application's .NET dependencies.
