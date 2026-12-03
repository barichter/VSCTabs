# Dallas — History

## Learnings

- 2026-11-25T13:18:39.806-06:00: Code Window Tabs is a dependency-free .NET Framework 4.x WinForms utility. `build.cmd` and `test.cmd` are the primary local validation commands.
- 2026-11-25T13:18:39.806-06:00: Release v0.2.10 uses the .NET Framework compiler's reviewed output name, canonical PE timestamp, and canonical module identifier so Windows source builds reproduce the tracked unsigned `dist\CodeWindowTabs.exe`; `release.cmd` requires Lambert's versioned release notes, stages an exact allowlisted ZIP and two-line SHA-256 manifest, and Kane's `verify-release.cmd unsigned` is the independent gate.
- 2026-11-25T13:18:39.806-06:00: The verifier is strict by default: it accepts an untagged run only as explicit `verify-release.cmd <unsigned|signed> local`, labels that result non-publishable, rejects local mode in GitHub Actions, and otherwise requires a clean exact `v<version>` tag at `HEAD` plus matching GitHub ref and commit before all deterministic, PE, signature, checksum, and package checks can attest release-candidate evidence.
- 2026-11-25T17:05:08.118-06:00: Windows release orchestration must invoke sibling scripts through absolute `%~dp0` paths and the release workflow must use PowerShell with `$env:GITHUB_WORKSPACE` paths; this avoids PATH and shell-syntax ambiguity while preserving default strict tag provenance and explicit non-publishable `local` mode. Security-reporting entry points point to `SECURITY.md`, withhold sensitive details, and state that private reporting is not yet enabled or verified.
