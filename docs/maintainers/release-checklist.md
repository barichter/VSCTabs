# Maintainer Release Checklist

Run this checklist from the repository checkout root. It prepares evidence
only; it does not authorize a GitHub Release, visibility change, repository
setting change, or publication.

## Remaining work for 0.2.11

- [x] Prepare the unsigned candidate, checksum manifest, and historical checksum
      record without rewriting `v0.2.10`.
- [x] Pass `build.cmd`, `test.cmd`, `release.cmd local`, and
      `verify-release.cmd unsigned local`; record that these are local evidence.
- [x] Commit the feature and publication documentation and merge pull
      request #13 to `main`; post-merge Windows CI passed.
- [x] Obtain independent review of the saved real privacy-safe product image,
      including live VS Code Stable comparison.
- [x] Publish the existing unsigned candidate after owner-directed continuation;
      no signing certificate was used.
- [x] Make the repository public after owner-directed continuation; enable and
      verify GitHub private vulnerability reporting immediately.
- [x] Publish after owner-directed continuation and re-download, hash, inspect,
      and launch-check every published asset.

Git history and binary blobs were preserved. The repository is public, and
GitHub reports private vulnerability reporting as enabled. The unsigned
candidate was published; a checksum does not establish publisher trust.

## Owner decisions and external gates

- [x] Publish the existing unsigned binary after owner-directed continuation;
      no signing certificate was used.
- [x] Preserve existing history and binary blobs; no rewrite was performed.
- [x] Enable and verify the external private security-reporting route. The
      owner has administrator access to repository security advisories; no
      synthetic vulnerability report was submitted to test notifications.
- [x] Approve a privacy-reviewed real product capture; the independent file
      and live UI reviews both returned APPROVE.
- [ ] Complete the live Windows 11 Stable/Insiders matrix or record explicit
      residual-risk acceptance.
- [x] Merge the publication-facing changes to `main` before changing
      visibility. PR #13 (`e8c4b59`) added the newer security policy, support,
      issue templates, and visual-asset documentation.
- [x] After publication, re-download every asset, verify its checksum and
      unsigned state, inspect the ZIP, and launch-check the executable.

## Candidate preparation and automated evidence

- [x] Confirm the intended clean commit and exact `v<version>` tag.
- [x] Run `call .\build.cmd`.
- [x] Run `call .\test.cmd`.
- [x] Run `git diff --check`.
- [x] Run `call .\release.cmd` and require strict tag/HEAD provenance to pass.
- [x] Run `call .\verify-release.cmd unsigned` for the published unsigned
      candidate.
- [x] Confirm CI invoked `build.cmd`, `test.cmd`, `release.cmd`, and
      `verify-release.cmd` by explicit checkout-root paths, with strict
      verification at the exact tag.
- [x] Confirm the three-file stage and four-file ZIP allowlists, PE versions,
      source/build/package hashes, Authenticode state, and prohibited-content
      scan all pass.

For local development evidence, use only:

```cmd
call .\release.cmd local
call .\verify-release.cmd unsigned local
```

Label that output **LOCAL evidence only** and never upload or attach it. Local
verification is contractually unavailable when `GITHUB_ACTIONS=true`.

## Draft and post-publication checks

- [x] Confirm no unexpected GitHub Release or assets existed before draft
      preparation.
- [x] Create the private draft after owner-directed continuation.
- [x] Attach the exact executable, versioned ZIP, and `SHA256SUMS.txt`; the
      uploaded assets match the strict workflow hashes and the executable is
      unsigned.
- [x] Confirm README links and release-note facts match the release.
- [x] Keep the release draft until owner-directed publication continuation.
- [x] Re-run the download, checksum/signature, allowlist, and launch checks
      against the published assets.

## Published 0.2.11 evidence

- Release: https://github.com/barichter/VSCTabs/releases/tag/v0.2.11
- Tag commit: `889371eb5dd72264430ea232441e3ff2d6b0e597`.
- Strict package workflow: `50454937190`; tag CI: `50454937256`.
- Executable SHA-256:
  `A7D28E11787F3E86FF2762758FB023919A71A85F9A99A7107FA856FC1BC55F26`.
- ZIP SHA-256:
  `2FCD307A3A1E196A24E733C5525F80FF96449D7AAF3121C707A016C473D02365`.
- Manifest SHA-256:
  `665B435132A46E13F29B24E2D295D2A706BB74338A68D56C8A729A1F82DC9280`.
- Anonymous public downloads matched all hashes; the ZIP allowlist and archived
  executable matched; Authenticode was `NotSigned`; PE version was `0.2.11.0`.
- The downloaded executable launched and cleanly handed off to the already
  running exact candidate with exit code `0`. A fresh-instance SmartScreen
  warning was not exercised.
