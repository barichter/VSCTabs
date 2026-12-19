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
- [ ] Record the owner decision for unsigned versus signed publication.
- [x] Make the repository public after owner-directed continuation; enable and
      verify GitHub private vulnerability reporting immediately.
- [ ] Obtain final publication approval and re-download, hash, inspect, and
      launch every published asset.

Git history and binary blobs were preserved. The repository is public, and
GitHub reports private vulnerability reporting as enabled. The unsigned
candidate remains a separate publication-policy decision.

## Owner decisions and external gates

- [ ] Decide and record whether publication uses a signed or unsigned binary.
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

- [x] Confirm no unexpected GitHub Release or assets existed before draft
      preparation.
- [x] Create the private draft after owner-directed continuation.
- [x] Attach the exact executable, versioned ZIP, and `SHA256SUMS.txt`; the
      uploaded assets match the strict workflow hashes and the executable is
      unsigned.
- [ ] Confirm README links and release-note facts match the draft.
- [ ] Keep the release draft until a separate explicit publication approval.
- [ ] Re-run the download, checksum/signature, allowlist, and launch checks
      against the published assets.
