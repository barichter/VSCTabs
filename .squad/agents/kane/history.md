# Kane — History

## Learnings

- 2026-11-25T13:18:39.806-06:00: The repository uses a package-free native-window regression harness plus manual live VS Code validation for window behavior.
- 2026-11-25T13:30:51.548-06:00: A strict, self-contained release gate can verify deterministic builds, PE provenance, unsigned/signed policy, exact package and ZIP allowlists, hashes, and content patterns; live Windows interaction and published-download checks remain an explicit human gate.
- 2026-11-25T14:17:10.650-06:00: Release candidates must be exact clean tagged-checkout builds by default; development packaging needs an explicit local mode, packaged docs must resolve inside the four-file ZIP, and private reporting plus real-capture claims must remain blocked until independently verified.
- 2026-11-25T17:05:08.020-06:00: A second independent revision confirmed the local package plus unsigned verifier passes, strict default verification fails on the current tag/HEAD mismatch, and `GITHUB_ACTIONS=true` rejects local mode. Passing unsigned validation is candidate evidence only; signing, history, security route, real capture, live Windows matrix, and post-publication download remain unresolved gates.
