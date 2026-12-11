# VSCTabs Security Review

- **Review date:** 2026-12-11
- **Reviewed commit:** `2b61dd9`

> **Disclaimer:** This report is a point-in-time review of the stated commit. It
> is not a certification or guarantee that VSCTabs, a rebuilt binary, a later
> commit, or any published download is free of vulnerabilities.

## Scope and method

This read-only review covered the current branch at `2b61dd9`: production C#,
native Win32 integration, local IPC, registry persistence, process launch, tray
behavior, tests, build/release/CI, the tracked distribution artifact,
dependencies, and documentation.

The audit used static source and configuration tracing around the trust-relevant
paths, with the threat boundary and residual limitations stated below. Report
preparation did not change application behavior or rerun a build. The pragmatic
remediation path selected for this report was to document the findings rather
than alter security-sensitive behavior without an owner decision.

## Executive summary

No critical- or high-severity application vulnerability was found under the
standard current-user, same-visible-desktop threat boundary. The review
identified **four findings: 2 MEDIUM and 2 LOW**.

The most important release concern is trust in executable identity: persisted
paths are not cryptographically bound to an approved binary, and the tracked
release executable is unsigned. A matching checksum can verify byte identity
against the supplied manifest, but it does not authenticate the publisher.

| # | Severity | Evidence | Finding | Confidence | Remediation |
| --- | --- | --- | --- | --- | --- |
| 1 | 🟡 MEDIUM | src/StartupRegistration.cs lines 202-207,240-257; src/Program.cs lines 42-43; src/VsCodeLauncher.cs lines 40-79,292-309,340-349 | Persisted executable paths are not bound to identity/publisher; replacing configured executable at startup or launch can run attacker-controlled code as the logged-in user. | 8/10 | avoid reparse/UNC/non-local/untrusted auto-start locations or use controlled install path; bind identity to approved Authenticode/hash and reconfirm when changed. |
| 2 | 🟡 MEDIUM | dist/CodeWindowTabs.exe and dist/SHA256SUMS.txt line 1 | Tracked release executable is unsigned; matching hash does not establish publisher identity. | 10/10 | approved managed/hardware-backed signing, timestamping, provenance/signed manifest, pinned signer verification. |
| 3 | ⚪ LOW | src/StartupRegistration.cs lines 240-248; src/TabStrip.cs lines 535-572 | Stale/mismatched Run value is reported as disabled even though Windows can still execute it. | 10/10 | model Missing/Current/Stale/Invalid states, warn and expose remove-stale action, never call “not current” disabled. |
| 4 | ⚪ LOW | verify-release.cmd lines 354-479 | Future signed verification accepts any trusted signer and disables revocation/cache-only checks; current workflow calls unsigned mode. | 9/10 | approved signer identity/issuer/cert/timestamp assertions and fail on revocation/chain uncertainty. |

## Threat boundary

The standard review boundary is the current Windows user on the same visible
desktop, with no elevation. The application manifest requests `asInvoker`
execution rather than administrator privileges
([`src/app.manifest:5`](src/app.manifest#L5)).

That boundary includes local behavior available to the logged-in user and their
same-user processes. It does not treat those processes as trusted: they can
still cause local denial of service or spoof local UI/state.

## Detailed findings

### 1. Persisted executable paths are not identity-bound

**Severity:** 🟡 MEDIUM — **Confidence:** 8/10

**Evidence:** [`src/StartupRegistration.cs:202-207,240-257`](src/StartupRegistration.cs#L202-L257),
[`src/Program.cs:42-43`](src/Program.cs#L42-L43), and
[`src/VsCodeLauncher.cs:40-79,292-309,340-349`](src/VsCodeLauncher.cs#L40-L349).

**Impact:** If a persisted executable path is replaced or later resolves to a
different binary, VSCTabs can start attacker-controlled code with the logged-in
user's privileges. This does not require elevation beyond the application.

**Preconditions:** The relevant path must be under influence of another
same-user process or otherwise resolve outside a trusted location, and VSCTabs
must later start that configured executable.

**Remediation:** Avoid reparse, UNC, non-local, or otherwise untrusted auto-start
locations, or use a controlled installation path. Bind the executable to an
approved Authenticode identity or hash and reconfirm that identity whenever the
path or expected binary changes.

### 2. The tracked release executable is unsigned

**Severity:** 🟡 MEDIUM — **Confidence:** 10/10

**Evidence:** [`dist/CodeWindowTabs.exe`](dist/CodeWindowTabs.exe) and
[`dist/SHA256SUMS.txt:1`](dist/SHA256SUMS.txt#L1).

**Impact:** Users can compare downloaded bytes with the tracked checksum, but a
matching hash does not establish who produced or approved the executable.
Windows may therefore present an unknown or unverified publisher boundary.

**Preconditions:** A user relies on the unsigned tracked or released binary
rather than reviewing and building source, or relies on the checksum as
publisher authentication.

**Remediation:** Use an approved managed or hardware-backed signing process with
timestamping, preserve release provenance in a signed manifest, and pin the
approved signer during verification.

### 3. A stale Run entry can be shown as disabled

**Severity:** ⚪ LOW — **Confidence:** 10/10

**Evidence:** [`src/StartupRegistration.cs:240-248`](src/StartupRegistration.cs#L240-L248)
and [`src/TabStrip.cs:535-572`](src/TabStrip.cs#L535-L572).

**Impact:** A stale or mismatched current-user Run value can be presented as
disabled while Windows can still execute the stored command. The UI and actual
startup state can therefore disagree.

**Preconditions:** A Run value exists for VSCTabs or its legacy name but does not
exactly match the expected current command.

**Remediation:** Model `Missing`, `Current`, `Stale`, and `Invalid` states. Warn
the user, expose a remove-stale action, and never describe a non-current entry
as simply disabled.

### 4. Future signed verification is not signer-pinned

**Severity:** ⚪ LOW — **Confidence:** 9/10

**Evidence:** [`verify-release.cmd:354-479`](verify-release.cmd#L354-L479).

**Impact:** A future candidate with a chain-trusted signature from an unapproved
signer could satisfy the signed verification mode. The mode also does not
require revocation checks or fail closed on cache-only uncertainty.

**Preconditions:** The future `signed` verification mode is selected for a
signed candidate. The current release workflow calls the unsigned mode, so this
finding does not change the current unsigned posture.

**Remediation:** Assert the approved signer identity, issuer, certificate, and
timestamp, and fail when revocation or chain status is uncertain.

## Reviewed areas with no additional finding

- No production SSRF, web, deserialization, authentication, database, telemetry,
  or network surface was identified.
- IPC uses a fixed local command/event path rather than accepting arbitrary
  commands ([`src/SingleInstance.cs:7-20`](src/SingleInstance.cs#L7-L20),
  [`src/SingleInstance.cs:37-40`](src/SingleInstance.cs#L37-L40)).
- Process launch uses explicit executable and argument fields with shell
  execution disabled; shell metacharacters are not passed to a command shell
  ([`src/VsCodeLauncher.cs:292-309`](src/VsCodeLauncher.cs#L292-L309)).
- Reviewed registry persistence is scoped to the current user's `HKCU`
  locations
  ([`src/StartupRegistration.cs:39-76`](src/StartupRegistration.cs#L39-L76),
  [`src/VsCodeLauncher.cs:36-70`](src/VsCodeLauncher.cs#L36-L70)).
- P/Invoke is constrained to `user32` and `dwmapi`; native window handles are
  rechecked before and after relevant operations
  ([`src/Native.cs:39-65`](src/Native.cs#L39-L65),
  [`src/Native.cs:154-190`](src/Native.cs#L154-L190)).
- Window titles are read into bounded buffers and rendered as text, with tab
  labels truncated; no HTML or serialization sink was identified
  ([`src/Native.cs:74-78`](src/Native.cs#L74-L78),
  [`src/TabStrip.cs:1050-1053`](src/TabStrip.cs#L1050-L1053)).
- GitHub Actions use pinned action SHAs, read-only permissions, and
  `persist-credentials: false`
  ([`.github/workflows/ci.yml:8-21`](.github/workflows/ci.yml#L8-L21),
  [`.github/workflows/release.yml:14-30`](.github/workflows/release.yml#L14-L30)).
- Verification includes deterministic clean builds and exact package allowlists,
  plus prohibited-content scanning
  ([`verify-release.cmd:732-910`](verify-release.cmd#L732-L910)).
- No tracked credential, private key, or credential URL was found. Prohibited
  `.env` files were not inspected.

## Release and trust posture

The frozen legacy artifact in `dist` is unsigned. The source feature build still
reports version `0.2.10`, and locally produced artifacts are not release-
equivalent. Before distribution, prefer a new version and a reviewed signed
artifact rather than treating a source build, local package, or matching
checksum as equivalent to an approved release.

The repository's deterministic-build, checksum, allowlist, and prohibited-
content checks reduce accidental drift and packaging mistakes. They do not by
themselves prove publisher identity, external account security, post-download
authenticity, or that every Windows integration scenario behaves as expected.

## Residual limitations

The following were not dynamically validated:

- live shell startup and actual sign-out/reboot behavior;
- UNC and reparse-point path replacement;
- mixed-DPI recovery and physical multi-monitor interaction;
- SmartScreen behavior;
- unresponsive-window behavior;
- external repository and release-account controls;
- external re-download and publication integrity checks; or
- private vulnerability-reporting availability.

Prohibited `.env` files were not inspected. Same-user processes also remain
capable of local denial or spoofing under the stated threat boundary.

## Ranked next actions

1. **Establish approved signing and publisher pinning.** Use managed or
   hardware-backed signing, timestamp the artifact, publish provenance and a
   signed manifest, and make verification require the approved signer and
   trustworthy revocation/chain results.
2. **Bind executable identity and control launch locations.** Reject or warn on
   untrusted path classes, and verify the expected Authenticode identity or hash
   before automatic startup or configured executable launch.
3. **Make stale Run state explicit.** Distinguish missing, current, stale, and
   invalid entries and provide a safe removal action.
4. **Cut a new reviewed release.** Use a new version and a signed,
   release-equivalent artifact after the checks above; do not promote the
   current local or legacy build by relabeling it.

This review is evidence for one reviewed point in time, not a guarantee of future
behavior or a substitute for release approval, external validation, or ongoing
security maintenance.
