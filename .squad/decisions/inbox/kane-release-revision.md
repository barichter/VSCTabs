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
