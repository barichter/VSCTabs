# Decisions

## 2026-11-25T13:18:39.806-06:00 — Public release preparation boundary

Prepare the repository, documentation, metadata, release automation, and downloadable
artifacts for a public GitHub launch. Do not change repository visibility, publish a
GitHub Release, or alter external services without explicit user approval.

## 2026-11-25T13:18:39.806-06:00 — Distribution trust baseline

Preserve the existing dependency-free, current-user, no-network, no-elevation Windows
utility design. Treat reproducible builds, checksums, Windows source builds, and clear
unsigned-binary messaging as release requirements.

## 2026-11-25T13:18:39.806-06:00 — Public release readiness review and implementation split
**By:** Ripley
**What:** Release readiness is **conditional, not publishable yet**. The licensing and core trust baseline are already strong: MIT is present and detected by GitHub, the runtime remains dependency-free/no-network/current-user/no-elevation, the tracked `dist\CodeWindowTabs.exe` reports 0.2.10, and its checked-in SHA-256 matches. README, user guide, contribution guidance, ignored secret/signing formats, source build, native-window tests, and a read-only CI workflow are already present. The local and remote annotated `v0.2.10` tag is at `main`'s tip, but there is no GitHub Release. The repository remains private.

Open release blockers are:

- the repository has blank description/homepage/topics and the default image; `SECURITY.md`, support guidance, contribution templates, release notes, screenshots/brand assets, package automation, release CI, and release verification are absent;
- the executable is unsigned and the release currently has no clean-source reproducibility, version/manifest, package-layout, ZIP, signature-state, or download verification gate;
- the README still describes a future `v0.2.10` even though that tag exists, while its large maintainer signing procedure competes with first-use/download guidance;
- publish preparation is not complete without the live Windows scenarios already listed in README (Stable/Insiders, focus, menus, drag, mixed DPI/monitors, Snap, shutdown/logoff, and unusual/unresponsive sessions);
- reachable text history had no likely credential, email, or private-user-path pattern, but public Git history still exposes historical EXE/ZIP blobs, 74 agent-checkpoint commits, and one non-noreply author-email metadata class. Publication must either explicitly accept that history or approve a history rewrite/retag before visibility changes.

**Dallas — build/package/release automation**

Own only `build.cmd`, a new `release.cmd`, `.github\workflows\ci.yml`, a new `.github\workflows\release.yml`, and generated content under ignored `artifacts\`. Do not change product behavior, add runtime/package dependencies, edit public prose/assets, or publish.

- Make source builds deterministic and preserve .NET Framework 4.x compiler/WinForms compatibility. `release.cmd` must run `build.cmd` and `test.cmd` at warning level 4, derive and validate one version across `src\Program.cs`, `src\app.manifest`, the release notes name, and the tag, then build from clean source.
- Stage `artifacts\release\` with `CodeWindowTabs.exe`, `CodeWindowTabs-v<version>-windows.zip`, and `SHA256SUMS.txt`. The ZIP must contain only the executable, `LICENSE`, README/quick-start material, and the user guide; the manifest must hash every attached binary/archive by its final filename. The staged executable must be byte-identical to the reviewed `dist\CodeWindowTabs.exe`, and the tracked `dist\SHA256SUMS.txt` must still verify it.
- Extend CI with clean/tag-state, version, checksum, package-allowlist, and Kane verification steps. Keep `actions/checkout` and other actions pinned to immutable revisions. The release workflow may create/upload a draft or workflow artifact only; it must not auto-publish or change repository visibility.
- If signing is approved, use managed/federated authentication or a protected certificate store, never repository secrets, and regenerate hashes only after signature verification. Otherwise explicitly enforce and document the approved unsigned state rather than allowing silent drift.

Acceptance for Dallas: a clean Windows 11 run produces identical outputs twice, all existing native tests pass without new dependencies, package names and contents match the contract, CI proves the reviewed binary came from the tag, and no workflow step can publish without later explicit approval.

**Lambert — README/discovery/assets**

Own `README.md`, `CONTRIBUTING.md`, `docs\user-guide.md`, new `SECURITY.md`, `SUPPORT.md`, release notes (recommended `docs\release-notes\v0.2.10.md`), `.github` issue/PR templates, and `docs\assets\`.

- Reframe README for a first-time visitor: concise purpose, a sanitized product screenshot/demo, direct download and SHA-256/launch steps, source-build option, verified limits, privacy/no-telemetry/no-elevation boundary, and clear pre-1.0 support scope. Move the lengthy Azure/local signing runbook into a maintainer release document and update all future-tense `v0.2.10` language.
- Add an original logo/social-preview candidate, one representative UI screenshot or short GIF, and accessible alt text. Assets must not expose usernames, project paths, window contents, credentials, or real private project names; use synthetic labels and keep generated media reviewable.
- Add actionable public security reporting using an approved private channel, supported-version policy, support/compatibility expectations, issue/PR templates that request Windows/VS Code/monitor details without private data, and links from README/CONTRIBUTING/user guide.
- Proposed GitHub metadata after approval: description “Portable Windows 11 tabs for separate Visual Studio Code project windows, with no install, elevation, telemetry, or network access”; topics `windows`, `windows-11`, `vscode`, `visual-studio-code`, `winforms`, `dotnet-framework`, and `productivity`; custom social preview from the sanitized asset. Keep homepage empty until a deliberate destination exists.

Acceptance for Lambert: a new user can discover the project, understand trust/privacy limits, download, verify, launch, recover, and report safely without reading maintainer implementation detail; every command/link/filename matches Dallas's package contract; assets pass the privacy review; and repository/community metadata is ready but not externally changed before approval.

**Kane — verification/trust checks**

Own a new `verify-release.cmd` (PowerShell implementation permitted as a dependency-free script), verification reports, and post-release checks. Do not alter packaging or public prose.

- Verify two clean deterministic builds, all `build.cmd`/`test.cmd` cases, assembly/manifest/tag agreement, ZIP allowlist, executable/package SHA-256 values, PE version, intended Authenticode state, and absence of prohibited files or likely secrets. Treat mismatched, extra, stale, or unexpectedly signed/unsigned content as failure.
- Execute the README live desktop matrix on Windows 11 with Stable and Insiders, including focus/menu cancellation and focus stealing, group/tab drag and overflow, Stable/Insiders/custom launch, DPI/monitor/Snap, shutdown/logoff, unresponsive windows, and restoration.
- In a fresh checkout, follow the documented download/build/verify commands exactly. After approved publication only, re-download every release asset, verify the manifest/signature, inspect the ZIP, run the binary, and complete the required post-release review; record unresolved manual checks and the reviewer verdict.

Acceptance for Kane: the clean/tagged artifact is reproducible and byte-verified, all automated and required manual scenarios pass or are explicitly accepted as residual risk, no unsafe or unexpected package content is present, and the GitHub draft/download is independently verifiable.

**Cross-team release gate and approval decisions**

Before the readiness ceremony can approve a release: all three briefs must meet their acceptance criteria; Ripley must receive Dallas's package interface, Lambert's docs/asset review, and Kane's verification verdict; no reviewer rejection may be self-revised by its original author; and Kane remains facilitator for the after-publication ceremony.

Explicit user approval is required to decide (1) whether first publication may use an unsigned binary or must be code-signed through an approved account/certificate, (2) whether to preserve or rewrite the existing history, metadata, and old binary blobs, (3) the security-reporting/support channel and confirmation of public copyright attribution, and (4) when to make the repository public, apply GitHub metadata/rules, and publish the existing `v0.2.10` tag as a release. None of those external mutations is authorized by this review.

**Why:** This keeps the dependency-free Windows/.NET Framework 4.x product boundary intact while separating packaging, discovery, and independent trust verification. A signed or unsigned decision, public-history privacy decision, and publication approval cannot be inferred from the request.
