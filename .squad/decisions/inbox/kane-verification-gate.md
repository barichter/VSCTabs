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
