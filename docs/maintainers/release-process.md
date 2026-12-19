# Maintainer Release Process

This is a local preparation checklist. It does not authorize publishing a GitHub
Release, changing repository visibility, modifying GitHub settings, or applying
repository metadata.

Public copy for users stays in [README.md](../../README.md),
[docs/user-guide.md](../user-guide.md), and
[docs/release-notes/v0.2.11.md](../release-notes/v0.2.11.md).

## Current source contract and the legacy v0.2.10 release

The frozen `v0.2.10` tag contains the historical `CodeWindowTabs.exe` artifact
and must not be rewritten. Current source is named **VSCTabs**. Before preparing
a new release, choose a new version and tag, add matching release notes and a
reviewed `dist\VSCTabs.exe`, and update this process from any
version-specific examples.

The current source candidate is 0.2.11 in:

- `src\Program.cs` (`AssemblyVersion`, `AssemblyFileVersion`, and
  `AssemblyInformationalVersion`);
- `src\app.manifest`.

The next VSCTabs release package interface is:

```text
artifacts\release\
  VSCTabs.exe
  VSCTabs-v<version>-windows.zip
  SHA256SUMS.txt
```

The ZIP may contain only these files, with paths at the ZIP root:

```text
VSCTabs.exe
LICENSE
README.md
docs/user-guide.md
```

`SHA256SUMS.txt` must contain one lowercase or uppercase SHA-256 value and the
final filename for each attached binary/archive:

```text
<sha256>  VSCTabs.exe
<sha256>  VSCTabs-v<version>-windows.zip
```

The executable attached separately and the executable inside the ZIP must be
byte-identical to the reviewed `dist\VSCTabs.exe`. The release manifest is
hashed after packaging and, if signing is approved, after signature
verification. It is not included in the ZIP or hashed as an attached
binary/archive.

## Build and review gate

- [ ] Work from the explicitly approved commit and tag. Do not retag or rewrite
      history without separate approval.
- [ ] Run `build.cmd`.
- [ ] Run `test.cmd`.
- [ ] Require a clean warning result and successful disposable native-window
      tests.
- [ ] Run `git diff --check` and review the entire release diff.
- [ ] Confirm `src\Program.cs`, `src\app.manifest`, release notes, the tag, and
      package filenames all report the same new `v<version>`.
- [ ] Build twice from clean source with the release tooling and require the
      independently verified outputs to match. Record reproducibility only if
      this gate succeeds; do not claim it from an unverified assumption.
- [ ] Confirm `dist\SHA256SUMS.txt` verifies the exact reviewed
      `dist\VSCTabs.exe`.
- [ ] Confirm the release ZIP allowlist exactly; reject extra binaries, paths,
      IDE state, logs, signing material, secrets, or machine-specific files.
- [ ] Complete or explicitly accept residual-risk live Windows checks from
      [README.md](../../README.md): Stable/Insiders, focus and menu cancellation,
      reorder/drag/overflow, launcher paths, mixed DPI, multiple monitors, Snap,
      shutdown/logoff, and unresponsive windows.

For any completed package at the final contract path, review:

```powershell
Get-ChildItem .\artifacts\release -File
Get-FileHash .\artifacts\release\VSCTabs.exe -Algorithm SHA256
Get-FileHash .\artifacts\release\VSCTabs-v<version>-windows.zip -Algorithm SHA256
Get-Content .\artifacts\release\SHA256SUMS.txt
(Get-Item .\artifacts\release\VSCTabs.exe).VersionInfo | `
  Select-Object FileVersion, ProductVersion
Get-AuthenticodeSignature .\artifacts\release\VSCTabs.exe
```

Inspect the ZIP without publishing it:

```powershell
Expand-Archive -LiteralPath `
  .\artifacts\release\VSCTabs-v<version>-windows.zip `
  -DestinationPath .\artifacts\release\inspect
Get-ChildItem .\artifacts\release\inspect -Recurse -File |
  Select-Object FullName, Length
```

The current candidate executable is **unsigned**. That is a candidate policy
presently under verification, not an owner approval to publish unsigned
binaries. While validating the unsigned candidate, `Get-AuthenticodeSignature`
must report `NotSigned`. A checksum mismatch, extra ZIP member, unexpected
signature state, stale version, or filename mismatch blocks publication.

## Signing decision

The signed-versus-unsigned publication choice is unresolved. Do not treat a
successful `verify-release.cmd unsigned` run as approval. Do not assume that a
signing certificate is available or approved. Public copy must describe the
actual candidate state without implying that a checksum authenticates a
publisher.

If signing is later approved:

1. Use an approved protected certificate store or managed signing service,
   with hardware-backed or managed credentials when available.
2. Prefer managed identity, workload identity, federated authentication, or an
   interactive protected-store certificate. Never put a certificate, private
   key, client secret, token, or credential-bearing metadata in the repository.
3. For Microsoft Artifact Signing, the service account, region endpoint,
   validated identity, certificate profile, RBAC, and client/Dlib belong in the
   approved external environment. Keep real metadata outside the repository.
4. Build the reviewed unsigned payload, then have the approved signing service
   sign a separate copy with SHA-256 and an RFC 3161 timestamp:

   ```cmd
   call .\build.cmd
   copy /y .\artifacts\VSCTabs.exe C:\Approved\VSCTabs-signed.exe
   rem Invoke the approved managed signing service on VSCTabs-signed.exe here.
   ```

   The exact signing-service options are deliberately external to the
   repository. `release.cmd` never signs, creates a certificate, or accepts
   private signing material. Keep the resulting copy outside `dist` and
   `artifacts\release`; do not sign in place over `artifacts\VSCTabs.exe`.

5. Point packaging at that already signed copy:

   ```cmd
   set "VSCTABS_SIGNED_INPUT=C:\Approved\VSCTabs-signed.exe"
   ```

   `VSCTABS_SIGNED_INPUT` must name an embedded-signed executable with a valid
   Authenticode chain and timestamp certificate. The signed file cannot be the
   deterministic build, the reviewed `dist\VSCTabs.exe`, or any file under
   `artifacts\release`. `release.cmd signed` rebuilds the reviewed unsigned
   payload and requires the signed input's canonical PE payload, including its
   version resources, to match it. It then copies those exact signed bytes into
   the staged package **before** creating the ZIP or `SHA256SUMS.txt`.

6. Before signed verification, obtain the exact SHA-256 certificate
   thumbprints from the approved signing identity and approved timestamping
   identity, outside this repository. Configure these non-secret pins in the
   verifier environment:

   - `VSCTABS_APPROVED_SIGNER_SHA256` — the approved Authenticode signer
     certificate's 64-hex SHA-256 thumbprint;
   - `VSCTABS_APPROVED_TIMESTAMPER_SHA256` — the approved RFC 3161 timestamp
     certificate's 64-hex SHA-256 thumbprint.

   Signed verification has no built-in, example, or fallback pin. It fails
   before package verification when either value is absent or malformed.
   Values are matched exactly after case normalization. An exact certificate
   thumbprint pins the certificate, including its subject, issuer, public key,
   and validity data. Record the values in the approved release configuration
   rather than deriving them from the candidate being checked.

   `Get-AuthenticodeSignature` can display the candidate identities for
   comparison:

   ```powershell
   $signature = Get-AuthenticodeSignature .\artifacts\release\VSCTabs.exe
   $signature.SignerCertificate.GetCertHashString('SHA256')
   $signature.TimeStamperCertificate.GetCertHashString('SHA256')
   $signature.SignerCertificate | Select-Object Subject, Issuer
   $signature.TimeStamperCertificate | Select-Object Subject, Issuer
   ```

7. Create the signed package:

   ```cmd
   call .\release.cmd signed
   ```

   Strict provenance is the default. For non-publishable development evidence,
   use `release.cmd signed local` and `verify-release.cmd signed local`; never
   upload that output. The subsequent verifier requires both pins. The existing
   no-argument `release.cmd`, `release.cmd local`, and explicit
   `release.cmd unsigned ...` forms retain the current unsigned behavior and
   do not require signing variables.

   The release verifier keeps `dist\VSCTabs.exe` as the reviewed unsigned
   source-build baseline. In signed mode, it requires the staged executable to
   be signed, linked to that baseline through its canonical PE payload, and
   represented by identical bytes in the ZIP and final manifest.

8. Run `verify-release.cmd signed` only with both approved pins present:

   ```cmd
   call .\verify-release.cmd signed
   ```

   The verifier extracts the actual signer and timestamp certificates from the
   Authenticode signature, requires an RFC 3161 timestamp attribute, and rejects
   a missing or unexpected signer/timestamper. Its `WinVerifyTrust` call checks
   the whole certificate chain and revocation online, with timestamp lifetime
   semantics and no cache-only behavior; revocation, CRL/OCSP, chain, or trust
   uncertainty is a hard failure. This verifier-only network use does not
   change the application's no-network design. The current release workflow
   still intentionally invokes unsigned verification and requires no pin.

9. Treat `SHA256SUMS.txt` as final only after it hashes the staged signed
   executable and the ZIP that already contains those signed bytes. Do not
   re-sign or replace either artifact after this step.
10. Have an independent verifier repeat signature, hash, version, ZIP, and
   clean-download checks.

Do not promise reproducibility, publisher trust, or signature longevity beyond
what the signing service and independent verification actually establish.
Microsoft's current references are the
[Artifact Signing quickstart](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart),
[signing integrations guide](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-signing-integrations),
and [SignTool documentation](https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-sign-a-file).

## Outstanding approval and manual gates

- [ ] Record the owner decision for signed versus unsigned publication.
- [ ] Record the owner decision to preserve or rewrite existing public history
      and binary blobs.
- [ ] Establish, test, and approve the external private security-reporting
      route. GitHub documents this feature for public repositories; plan and
      approve the visibility/enablement sequence before using it.
- [ ] Obtain an approved, privacy-reviewed real product capture; concept SVGs
      do not satisfy the real-capture gate.
- [ ] Merge publication-facing policy and assets to `main` before changing
      visibility; the current default branch does not contain them.
- [ ] Complete the live Windows 11 Stable/Insiders matrix, including focus,
      menus, drag/reorder, launchers, displays/Snap, shutdown/logoff, and
      unresponsive-window recovery, or record an explicit residual-risk
      acceptance.
- [ ] After approved publication, re-download and independently verify every
      public asset, inspect the ZIP, and launch the downloaded executable.

## Local-only GitHub metadata copy

Prepare this copy for review; do not apply it to GitHub in this task.

- **Description:** `Portable Windows 11 tabs for separate Visual Studio Code project windows, with no install, elevation, telemetry, or network access`
- **Topics:** `windows`, `windows-11`, `vscode`, `visual-studio-code`, `winforms`, `dotnet-framework`, `productivity`
- **Homepage:** leave blank until an intentional destination exists
- **Social preview candidate:** `docs\assets\social-preview.svg` (original
  reviewable source). GitHub social previews require an accepted raster format;
  export only an approved rendering and inspect it before upload.
- **Repository image:** no change until privacy and brand review approve the
  candidate.

## Legacy v0.2.10 draft release

- [ ] Confirm that the `v0.2.10` tag exists at the reviewed commit.
- [ ] Confirm there is no unexpected existing GitHub Release or asset with that
      tag.
- [ ] Create a **draft only** from the tag after the user approves publication
      preparation.
- [ ] Use the body in
      `docs\release-notes\v0.2.10.md`, updating only facts verified at that time.
- [ ] Attach `CodeWindowTabs.exe`,
      `CodeWindowTabs-v0.2.10-windows.zip`, and `SHA256SUMS.txt`.
- [ ] Confirm the draft lists the actual signed/unsigned state.
- [ ] Confirm README direct asset links and every filename exactly match the
      draft.
- [ ] Have an independent reviewer download every attachment, run the documented
      checksum command, inspect the ZIP, and launch in a disposable Windows
      desktop.
- [ ] Leave the release as a draft until a separate explicit approval to
      publish.

## After approved publication

- [ ] Re-check the live direct download links.
- [ ] Re-download, hash, inspect, and launch the published assets in a clean
      location.
- [ ] Re-check the rendered repository description, topic list, homepage, and
      social image if and only if those external changes were separately
      approved.
- [ ] Record any difference between draft and published assets before declaring
      the release complete.
- [ ] Do not silently replace or overwrite an asset after publication without
      reviewing the trust and checksum consequences.
