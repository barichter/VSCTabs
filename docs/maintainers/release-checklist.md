# Maintainer Release Checklist

Run this checklist from the repository checkout root. It prepares evidence
only; it does not authorize a GitHub Release, visibility change, repository
setting change, or publication.

## Remaining work for 0.2.11

- [x] Prepare the unsigned candidate, checksum manifest, and historical checksum
      record without rewriting `v0.2.10`.
- [x] Pass `build.cmd`, `test.cmd`, `release.cmd local`, and
      `verify-release.cmd unsigned local`; record that these are local evidence.
- [x] Commit the feature and publication documentation and open draft pull
      request #13 to `main`; owner review and merge are still pending.
- [ ] Capture a real privacy-safe product image and obtain independent review.
- [ ] Record the owner decision for unsigned versus signed publication.
- [ ] Approve any visibility change; then enable and verify GitHub private
      vulnerability reporting immediately.
- [ ] Obtain final publication approval and re-download, hash, inspect, and
      launch every published asset.

Pragmatic preparation defaults: preserve Git history and binary blobs, keep the
repository private, and treat the unsigned candidate as unapproved until the
owner decides. The custom private-reporting form is prepared locally; GitHub
activation and verification still require the approved public visibility step.

## Owner decisions and external gates

- [ ] Decide and record whether publication uses a signed or unsigned binary.
- [ ] Decide whether to preserve or rewrite existing public history and binary
      blobs.
- [ ] Establish, test, and approve the external private security-reporting
      route. GitHub documents it for public repositories; while this repository
      is private, obtain a separate visibility/administration approval and plan
      to enable and verify it immediately after the approved change.
- [ ] Approve a privacy-reviewed real product capture.
- [ ] Complete the live Windows 11 Stable/Insiders matrix or record explicit
      residual-risk acceptance.
- [ ] Merge the reviewed publication-facing changes to `main` before changing
      visibility. The current default branch does not contain the newer security
      policy, support, issue templates, or visual-asset documentation.
- [ ] After approved publication, re-download every asset, verify its
      checksum/signature state, inspect the ZIP, and launch it.

## Candidate preparation and automated evidence

- [ ] Confirm the intended clean commit and exact `v<version>` tag.
- [ ] Run `call .\build.cmd`.
- [ ] Run `call .\test.cmd`.
- [ ] Run `git diff --check`.
- [ ] Run `call .\release.cmd` and require strict tag/HEAD provenance to pass.
- [ ] Run `call .\verify-release.cmd unsigned` for the current unsigned
      candidate policy, or use `signed` only after an explicitly approved
      signing flow produces the candidate. Successful verification does not
      decide the publication policy.
- [ ] Confirm CI invoked `build.cmd`, `test.cmd`, `release.cmd`, and
      `verify-release.cmd` by explicit checkout-root paths, with strict
      verification only for exact tag events.
- [ ] Confirm the three-file stage and four-file ZIP allowlists, PE versions,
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

- [ ] Confirm no unexpected GitHub Release or assets already exist for the tag.
- [ ] Create a draft only after separate publication-preparation approval.
- [ ] Attach the exact executable, versioned ZIP, and `SHA256SUMS.txt`; record
      the actual signature state without implying publisher trust from a
      checksum.
- [ ] Confirm README links and release-note facts match the draft.
- [ ] Keep the release draft until a separate explicit publication approval.
- [ ] Re-run the download, checksum/signature, allowlist, and launch checks
      against the published assets.
