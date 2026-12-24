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


### 2026-11-25T13:18:39.806-06:00: Release packaging contract and trust state
**By:** Dallas
**What:** `release.cmd` derives version 0.2.10 from `src\Program.cs`, requires the matching `src\app.manifest` and `docs\release-notes\v0.2.10.md`, and stages exactly `CodeWindowTabs.exe`, `CodeWindowTabs-v0.2.10-windows.zip`, and a two-line `SHA256SUMS.txt` under `artifacts\release\`. The ZIP allowlist is `CodeWindowTabs.exe`, `LICENSE`, `README.md`, and `docs\user-guide.md`; the executable and archive are hashed only after the final selected signature state and bytes are checked. `verify-release.cmd <unsigned|signed>` is strict by default and requires a clean `HEAD`, the exact `v<version>` tag at that commit, and matching GitHub tag context. `verify-release.cmd <unsigned|signed> local` is the sole non-publishable development spelling, is refused in GitHub Actions, and does not replace strict evidence. CI invokes strict verification only for tag packages, while the release workflow remains unable to select local mode and only uploads a workflow artifact.
**Why:** This preserves the dependency-free, no-network, current-user distribution boundary and prevents an untagged local pass from becoming publishable evidence. It gives Lambert, Kane, and CI one exact public package interface. The .NET Framework 4.x compiler has no deterministic switch, so `build.cmd` normalizes the reviewed v0.2.10 PE timestamp and module identifier; any future version or reviewed canonical binary requires an explicit stamp update rather than a silent fallback.

### 2026-11-25: Independent release verification contract
**By:** Kane
**What:** `verify-release.cmd` is a strict, self-contained gate. Its default
release policy is unsigned; `verify-release.cmd signed` is the only explicit
future signed mode and requires a valid Authenticode chain. The script checks
two isolated clean builds, `test.cmd`, source/manifest/version/tag agreement,
the reviewed `dist` executable, the three-file `artifacts\release` contract,
both checksum-manifest entries, the four-entry ZIP allowlist, PE metadata and
canonical PE payload, signature state, and prohibited package-content patterns.
It has no skip or success fallback for missing package output.

Signed mode normalizes only PE checksum and Authenticode certificate-table bytes
when linking the signed payload to the deterministic unsigned build. Raw staged
and reviewed bytes must still match each other, and both must satisfy the
manifest. This avoids treating signing bytes as build nondeterminism while
preserving source provenance.

**Current integration state:** Dallas's completed `release.cmd` now produces the
contractual three-file stage. On 2026-11-25 it completed, after which
`verify-release.cmd` independently passed the fresh package, including two clean
builds, tests, exact directory and ZIP allowlists, checksums, canonical PE
payload, PE versions, default unsigned state, and prohibited-content scan. The
checked-out `HEAD` is newer than the existing release tag, so exact-tag
agreement, positive signed mode, published download verification, and the live
Windows matrix remain outstanding rather than silently assumed.

**Why:** This keeps verification independent from packaging, makes the
unsigned/signed decision explicit, and ensures incomplete release output cannot
produce a release-shaped pass.

### 2026-11-25: Rejected release artifacts revision
**By:** Kane
**What:** Release packaging is now strict by default. `release.cmd` accepts
`local` only as an explicit development mode, forbids it in GitHub Actions, and
otherwise requires a clean checkout with exactly `v<version>` at HEAD. Tag pushes
must match the GitHub tag ref and SHA; manual dispatch must provide an explicit
tag input whose resolved commit is HEAD. The tag-only release workflow uploads a
workflow artifact only after package and independent verification and contains
no publication or repository-setting operation.

Packaged README and user-guide content is now checked for ZIP-local relative
links, while excluded resources use explicit GitHub URLs. Public copy no longer
claims a pending release state or an operational private security-reporting
channel. The real live-UI capture remains a visible, unresolved publication gate;
the SVGs are identified only as original concepts. The security policy and
issue-chooser link now state that private reporting is unavailable pending an
explicit enable/test/approve cycle.

**Evidence:** `build.cmd` and `test.cmd` passed; strict/default `release.cmd`
rejected the current untagged HEAD; `release.cmd local` and
`verify-release.cmd unsigned local` passed. The local package retained exactly
three stage files and four ZIP entries, with executable SHA-256
`AE3B6A954C481CD034B439403EFB440FC4D8240E57874C892A3464301D455758` and ZIP
SHA-256 `14EA7DA294E86A29165B96647080EDAD58E1B59140CDACB2A55338698DCF1978`.
Local verification is explicitly non-publishable. Strict verification also
correctly rejected the current candidate because `v0.2.10` points at the older
tagged commit rather than HEAD.

**Why:** The revision closes the rejected provenance, packaged-document,
security-channel, and media-evidence paths without changing the package
allowlist or claiming unavailable live/publication validation.

### 2026-11-25: Second-revision release interface and reporting path
**By:** Dallas
**What:** `release.cmd` now invokes its sibling `build.cmd` and `test.cmd`
through script-relative absolute paths. The release workflow invokes
`release.cmd` and `verify-release.cmd` by explicit repository-root paths under
PowerShell, with strict tag provenance and unsigned verification unchanged.
Public bug and support guidance directs security reporters to `SECURITY.md`,
states that private reporting is not enabled or verified, and does not advertise
the unavailable advisory URL or a fallback channel.
**Why:** This removes PATH and shell ambiguity without weakening the exact
three-file stage, four-file ZIP, strict/default tag gate, explicit local
development mode, or future signed verification mode. Security details remain
withheld until a maintainer verifies and approves a channel; packaging and
publication gates are still separate, and no release is published or made
public by these files.

### 2026-11-25: Second release-gate revision
**By:** Kane
**What:** CI now invokes the checkout-root `build.cmd`, `test.cmd`,
`release.cmd`, and `verify-release.cmd` explicitly. Tag/package verification
remains strict, while `verify-release.cmd unsigned local` remains an explicit
non-publishable development mode that is forbidden under GitHub Actions.

Unsigned mode validates the current candidate Authenticode state; it is not a
publication approval. The signed-versus-unsigned choice remains unresolved,
along with the public-history decision, external private security route,
real-capture approval, live Windows 11 matrix, and post-publication download
verification.

**Evidence:** A fresh `release.cmd local` plus
`verify-release.cmd unsigned local` chain passed, including both native
test suites, deterministic builds, package hashes/allowlists, PE checks, and
prohibited-content scans. Strict/default verification exited 1 on the
current mismatch between tag
`1801a217865ad8a1b574618190a9542c9c5f1456` and HEAD
`e43097088f590a370f45646cc4bac96a75c60014`; local mode under
`GITHUB_ACTIONS=true` also exited 1. CI YAML passed static YAML lint.

**Why:** Verification mode selection is technical candidate evidence and cannot
substitute for owner approval or the outstanding manual publication gates.

### 2026-11-25: Public launch copy and visual boundary
**By:** Lambert
**What:** User-facing download copy uses the approved
`CodeWindowTabs-v0.2.10-windows.zip` plus `SHA256SUMS.txt` contract, describes the
current binary as unsigned, and treats a matching checksum as byte identity rather
than publisher identity. The repository visuals are original accessible SVG
concepts with synthetic labels, explicitly not captured screenshots. A real
capture remains an unresolved publication gate and must follow the
privacy-safe runbook.

Private vulnerability reporting is not yet enabled or verified. Public
entry points direct users to `SECURITY.md` without soliciting sensitive details.
Issue forms request Windows, VS Code, monitor, and DPI context while prohibiting
credentials, private paths, and sensitive window data. GitHub
description/topics/homepage copy remains local-only in the maintainer checklist.

**Why:** This keeps the first-run experience actionable without pretending that
the tag is already a published release, that an unsigned binary has publisher
authentication, or that staged vector art is a real screenshot.

**Next:** Dallas's final package must preserve the documented exact allowlist
and filenames. Kane must independently verify the final ZIP, hashes, signature
state, and live-download flow before external publication is proposed.

### 2026-12-10: Validate tray startup as an exact independent state
**By:** Dallas
**What:** The `Start with Windows (in tray)` check represents only VSCTabs' exact
current executable command plus `--tray`. The tray-icon preference remains a
separate current-user setting and never silently adds or removes the Run entry.
Stale paths and tray-less commands are displayed as off so enabling the setting
repairs them with the current deterministic command.
**Why:** A non-null Run value did not prove that Windows would launch the current
binary in tray mode. Exact command validation preserves opt-in semantics and
prevents a stale or moved installation from appearing correctly configured.

### 2026-12-10: Preserve project state across display-DPI layout refreshes
**By:** Dallas
**What:** Treat `Project` objects and `ProjectGroup.Projects` order as the stable
group identity while the `TabStrip` derives physical-pixel geometry, font
remeasurement, padding, and drag thresholds from the active window's display DPI.
Reconcile surviving `ToolStripButton` instances instead of recreating them, and
cancel any pending drag when display DPI changes.
**Why:** Recreating visual controls while Windows changes monitor/DPI coordinate
space can orphan input handlers and discard identity. Keeping group state
canonical separates visual re-layout from project ordering and release state.

### 2026-12-23T13:33:36.316-06:00: Distinguish transient startup verification failures
**By:** Dallas and Kane
**What:** Retry only Windows sharing/lock errors 32/33 (four retries; 250/500/1000/2000 ms) when reading the approved executable; keep `FileShare.Read` through process creation. Recognize current and prior generated verifiers; preserve case-insensitive outer PowerShell syntax but compare encoded Base64 case-sensitively. An unreadable matching command is `Unverified` (failed state read), not stale; never silently rewrite an approval or launch a changed executable. Refuse digest mismatches immediately, and recheck the digest captured for approval before writing.
**Why:** An exclusive lock previously looked stale, and case-insensitive whole-command matching could accept altered Base64. The isolated seams are `StartupRegistration.TryGetState`, `TryGetStartupIdentity`, and the in-memory registration store.

### 2026-12-23T13:33:36.316-06:00: Safely migrate exact legacy startup approvals
**By:** Dallas and Kane
**What:** Manual opening, including normal duplicate Show (never `--tray`), upgrades only the exact prior generated verifier when its approved SHA-256 matches the current executable, without reapproval. Recheck the sole text Run value and update the same current/legacy value name and kind in place; serialize same-process writes and do not overwrite concurrent edits or claim failed writes succeeded. Read-only checks and changed, unreadable, missing, tampered, foreign, unsafe, stale, or invalid entries never migrate.
**Why:** Recognition alone left users on the old warning-only wrapper. The fake compare-and-write registry and exact legacy fixture isolate tests without touching real startup entries.
