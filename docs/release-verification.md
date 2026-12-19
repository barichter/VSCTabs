# Release verification

`verify-release.cmd` is the independent release gate. Its default path is a
release-candidate check, not a development convenience:

```cmd
release.cmd
verify-release.cmd unsigned
```

In strict release-candidate mode, both commands must run from the exact reviewed
commit and `v<version>` tag. The signature argument remains first: use
`unsigned` to validate the current unsigned candidate policy, or `signed` only
for an explicitly signed candidate.
Omitting the signature argument is equivalent to `unsigned` for verification.
Neither mode records or replaces the owner publication decision for signed
versus unsigned binaries. The `0.2.11` release used the unsigned candidate
after owner-directed continuation.

An untagged developer may explicitly request non-publishable local evidence:

```cmd
release.cmd local
verify-release.cmd unsigned local
```

The final `local` argument is the only local-verification spelling. The verifier
rejects local mode when `GITHUB_ACTIONS=true`; no workflow may use it for a
release package or artifact upload. A successful local run is labeled
**LOCAL evidence only** and cannot prove that a candidate is publishable.

The verifier itself never creates or repairs a package. The packaging command
creates the package, and the verifier checks it. It can be called from any
directory because it resolves the repository root from its own location.

## Current checkout remediation evidence

On 2026-12-18, `build.cmd`, `test.cmd`, and `git diff --check` passed for the
`0.2.11` candidate. The unsigned candidate was placed at `dist\VSCTabs.exe`
with its SHA-256 manifest from the deterministic build. `release.cmd local` and
`verify-release.cmd unsigned local` passed, including two byte-identical builds,
native-window tests, exact package contents, and prohibited-content checks.
The executable SHA-256 is
`A7D28E11787F3E86FF2762758FB023919A71A85F9A99A7107FA856FC1BC55F26`; the local
ZIP SHA-256 is `7DA9BB707DE9A1AC0DC2AA591B1232EAFD6F59C8569EC1482ECC942AB9B4A341`.
This is local evidence only: it does not approve a release, replace the
historical `v0.2.10` tag, or satisfy strict provenance. PR #13 (`e8c4b59`)
merged the publication-facing policy and asset documentation into `main`;
post-merge Windows CI passed. The final `v0.2.11` strict tag gate passed
separately; see the published evidence below.

## Published 0.2.11 evidence

- Release: https://github.com/barichter/VSCTabs/releases/tag/v0.2.11
- Reviewed tag commit: `889371eb5dd72264430ea232441e3ff2d6b0e597`.
- Strict package workflow `50454937190` and tag CI `50454937256` passed.
- Executable SHA-256:
  `A7D28E11787F3E86FF2762758FB023919A71A85F9A99A7107FA856FC1BC55F26`.
- Published ZIP SHA-256:
  `2FCD307A3A1E196A24E733C5525F80FF96449D7AAF3121C707A016C473D02365`.
- Manifest SHA-256:
  `665B435132A46E13F29B24E2D295D2A706BB74338A68D56C8A729A1F82DC9280`.
- Anonymous public downloads matched all three hashes. The manifest, exact ZIP
  allowlist, archived executable, unsigned Authenticode state, and `0.2.11.0`
  PE version were verified.
- The downloaded executable launched and cleanly handed off to the already
  running exact candidate with exit code `0`. A fresh-instance SmartScreen
  warning was not exercised.

## Strict release-candidate contract

Strict mode requires all of the following:

1. A clean Git worktree.
2. `AssemblyVersion`, `AssemblyFileVersion`,
   `AssemblyInformationalVersion`, and the application-manifest version to
   agree.
3. Matching `docs\release-notes\v<version>.md`.
4. `HEAD` to point to the exact `v<version>` tag commit. An existing version tag
   on another commit, a branch ref, an untagged `HEAD`, or an additional
   `v<major>.<minor>.<patch>` tag at `HEAD` is rejected.
5. For a tag-triggered GitHub run, `GITHUB_REF_TYPE=tag`, the exact
   `GITHUB_REF_NAME` and `GITHUB_REF`, and `GITHUB_SHA` matching the tagged
   `HEAD`. A manual GitHub run instead must provide exact `RELEASE_TAG`, check
   out that tag as `HEAD`, and pass the same local tag-to-commit checks.
6. Two isolated clean-output `build.cmd` runs to produce identical bytes,
   `test.cmd` to pass without C# warnings, and temporary test executables to be
   removed.
7. The reviewed `dist\VSCTabs.exe`, its checksum manifest, PE/file
   versions, and Authenticode state to match the source build and requested
   candidate signing mode.
8. `artifacts\release` to contain exactly:

   ```text
   VSCTabs.exe
   VSCTabs-v<version>-windows.zip
   SHA256SUMS.txt
   ```

9. `SHA256SUMS.txt` to name the executable and archive by their final
   basenames, contain no extra entries, and match both files' SHA-256 hashes.
10. The ZIP to contain exactly:

    ```text
    VSCTabs.exe
    LICENSE
    README.md
    docs/user-guide.md
    ```

    Its executable must match the staged executable, its supporting files must
    match the reviewed repository files, and staged/archive/PE hashes must
    agree.
11. Staged and archived content to pass the prohibited-content and filename
    checks for private keys, tokens, passwords, credential-bearing URLs, JWTs,
    email addresses, and private Windows profile paths.

Signed mode still performs deterministic build and test checks and compares a
canonical PE payload with the source build. It normalizes only the
Authenticode certificate table and PE checksum fields, then separately requires
a valid signature. This links a future signed executable to the unsigned
deterministic build without expecting signatures to be byte-identical.

Verifier success in either mode is technical candidate evidence only. The
signed-versus-unsigned publication policy remains a separate owner decision
and is a release-blocking approval gate.

## 2026-11-25 independent second-revision evidence

### Strict mode and negative probes

- From the checkout root, `call .\release.cmd` (strict by default) exited
  **1** with:

  ```text
  Strict release provenance requires v0.2.10 to point at HEAD; tag commit 1801a217865ad8a1b574618190a9542c9c5f1456, HEAD e43097088f590a370f45646cc4bac96a75c60014.
  ```

- From the checkout root, `call .\verify-release.cmd` exited **1** on the
  current tag/HEAD mismatch.
  The exact error was:

  ```text
  Candidate tag mismatch: v0.2.10 points to 1801a217865ad8a1b574618190a9542c9c5f1456, but HEAD is candidate commit e43097088f590a370f45646cc4bac96a75c60014.
  ```

  This is a required failure, not release-candidate evidence.
- `set "GITHUB_ACTIONS=true"&& call .\verify-release.cmd unsigned local`
  exited **1** with `Local verification mode is unavailable in GitHub
  Actions`. This proves a workflow cannot silently downgrade the strict gate.
- `verify-release.cmd unsigned /local` exited **2** and printed the usage
  contract. Only the exact trailing `local` spelling is accepted.
- `npx --yes yaml-lint .github/workflows/ci.yml` exited **0** with `YAML Lint
  successful`.

### Local-only positive evidence

The explicit local sequence was run as:

```cmd
call .\release.cmd local
call .\verify-release.cmd unsigned local
```

This section records only local developer evidence. It does **not** satisfy the
strict tag requirement and is not publishable.

- `release.cmd local` exited **0** and labeled the package as a local
  development artifact, not a publishable release candidate.
- `verify-release.cmd unsigned local` exited **0** while also labeling the
  result **LOCAL evidence only**.
- The verifier's two isolated builds were byte-identical with executable
  SHA-256
  `AE3B6A954C481CD034B439403EFB440FC4D8240E57874C892A3464301D455758`.
- `test.cmd` passed both native-window suites and left no temporary executable.
- The reviewed `dist\CodeWindowTabs.exe` matched the build and checksum,
  reported `0.2.10` / `0.2.10.0`, and was unsigned.
- The exact three-file stage and four-entry ZIP allowlists passed. The archive
  SHA-256 was
  `14EA7DA294E86A29165B96647080EDAD58E1B59140CDACB2A55338698DCF1978`.
- Final-name hashes, staged/archive bytes, PE checks, ZIP support-file identity,
  and prohibited-content scans passed. No verification scratch directory
  remained.
- The executable was not launched and no live Windows scenario was exercised.

### Not run or not yet applicable

- No strict positive run was possible because current `HEAD`
  `e43097088f590a370f45646cc4bac96a75c60014` is not the commit referenced by
  `v0.2.10`, `1801a217865ad8a1b574618190a9542c9c5f1456`. The release remains
  blocked from a verifier-report perspective.
- A valid signed executable and public-trust certificate chain were not
  available, so the signed-mode positive path remains a future integration
  check. The verifier's unsigned rejection in signed mode remains fail-closed.
- No hosted GitHub Actions run was available locally. Workflow execution must
  occur at the exact tag/ref and must use strict mode.
- No published GitHub Release or re-downloaded public asset was available.

## Manual Windows desktop gate

No live Windows desktop matrix was run in this verification session. The
following rows remain unresolved publication gates:

| Status | Scenario and checklist |
| --- | --- |
| [ ] NOT RUN | Download the intended GitHub Release ZIP and `SHA256SUMS.txt` into the same folder; verify the archive exactly as documented, inspect the extracted allowlist, launch, close cleanly, and record the unsigned Windows warning. |
| [ ] NOT RUN | With two or more **Stable** windows, verify discovery, click switching, taskbar/Alt+Tab foreground following, minimized inactive windows, close/save prompts, release, reinclude, and normal exit restoration. Repeat with **Insiders**, then with Stable and Insiders mixed. |
| [ ] NOT RUN | Open and cancel group menus, right-click tab menus, overflow menus, Help, and launch pickers; after each dismissal return keyboard focus to the active editor only while the strip still owned foreground. Switch to another application before or during dismissal and confirm VSCTabs never steals focus. |
| [ ] NOT RUN | Move the group by the dotted grip, blank strip, and editor title bar. Confirm a short click, tab surfaces, overflow control, and menus do not start a group drag; cancel a lost-capture or off-strip drag without changing geometry. |
| [ ] NOT RUN | Reorder visible active and inactive tabs to first, middle, and last positions; verify short clicks still select, insertion identity is retained, cancellation changes nothing, and overflow tabs can be selected but are not draggable. |
| [ ] NOT RUN | For detected Stable and Insiders launchers, exercise **New Window** and **Open Folder...**. Exercise a custom/portable executable path containing spaces, existing-instance handoff, moved/missing/denied executables, duplicate custom paths, picker cancellation, and launch failure without focus theft. |
| [ ] NOT RUN | Move and resize across mixed-DPI displays and multiple monitors, then maximize/restore and use Snap arrangements. Confirm inactive-window placement, selected-tab geometry, strip tracking, taskbar restoration, and failure recovery. |
| [ ] NOT RUN | Exercise normal exit/release-all, unexpected interruption, active/inactive release, and restoration of every surviving original window state. Confirm warning recovery instructions identify only windows that could not be restored. |
| [ ] NOT RUN | During a real Windows shutdown and logoff, confirm VSCTabs makes restoration attempts without a blocking dialog and that VS Code processes remain otherwise independent. |
| [ ] NOT RUN | Make a live managed VS Code window unresponsive, then switch, release, exit, and recover it from the taskbar. Repeat any polling-warning deduplication and recovery observation needed for the configuration. |

Automated verification does not prove Windows shell focus timing, VS Code save
prompts, display scaling, Snap/z-order, shutdown/logoff, hung-process recovery,
SmartScreen presentation, or launch after a public download.

## Residual blockers

- [x] Obtain and approve a real, privacy-reviewed product screenshot; the
      independent file and live VS Code Stable reviews both returned APPROVE.
- [x] Publish the existing unsigned binary after owner-directed continuation;
      no signing certificate was used.
- [x] Enable and verify the external private security-reporting route; owner
      administrator access to repository advisories was confirmed without
      submitting a synthetic vulnerability.
- [x] Preserve the existing history and binary-blob footprint; no rewrite was
      performed.
- [ ] Complete the live Windows 11 validation matrix in
      [README.md](../README.md), or record an explicit owner-approved residual
      risk.
- [x] After publication, re-download every public asset, verify its
      manifest/signature, inspect the ZIP, launch-check it, and record the
      result.
- [x] Change repository visibility and publish after owner-directed
      continuation.
