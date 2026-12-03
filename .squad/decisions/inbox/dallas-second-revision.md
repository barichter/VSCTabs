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
