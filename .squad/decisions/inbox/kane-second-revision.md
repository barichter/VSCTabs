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
