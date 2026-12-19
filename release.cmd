@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1

set "RELEASE_SIGNATURE=unsigned"
set "RELEASE_MODE=strict"
if "%~1"=="" goto argumentsAccepted
if /i "%~1"=="unsigned" goto selectReleaseMode
if /i "%~1"=="signed" (
  set "RELEASE_SIGNATURE=signed"
  goto selectReleaseMode
)
if /i "%~1"=="strict" goto legacyMode
if /i "%~1"=="local" (
  set "RELEASE_MODE=local"
  goto legacyMode
)
goto usage

:selectReleaseMode
if "%~2"=="" goto argumentsAccepted
if /i "%~2"=="strict" goto argumentsAccepted
if /i "%~2"=="local" (
  set "RELEASE_MODE=local"
  goto argumentsAccepted
)
goto usage

:legacyMode
if not "%~2"=="" goto usage
goto argumentsAccepted

:usage
echo Usage: release.cmd [unsigned^|signed] [strict^|local]
echo.
echo   strict  Default release-candidate mode. Requires an exact version tag at HEAD.
echo   local   Development-only package. Never upload or attach this output.
echo   unsigned  Default signature policy. Existing release behavior is unchanged.
echo   signed    Package an externally signed executable from VSCTABS_SIGNED_INPUT before ZIP and hash creation.
echo.
echo The legacy forms release.cmd [strict^|local] remain equivalent to unsigned [strict^|local].
popd
exit /b 2

:argumentsAccepted
if not "%~3"=="" goto usage

set "RELEASE_PHASE=preflight"
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command ^
  "$lines=[IO.File]::ReadAllLines('%~f0');" ^
  "$marker=[Array]::IndexOf($lines, ':__RELEASE_POWERSHELL__');" ^
  "if ($marker -lt 0) { throw 'The embedded release script was not found.' };" ^
  "$body=$lines[($marker+1)..($lines.Length-1)] -join [Environment]::NewLine;" ^
  "& ([ScriptBlock]::Create($body))"
if errorlevel 1 (
  echo Release provenance preflight failed.
  popd
  exit /b 1
)

if exist "artifacts\release\" rmdir /s /q "artifacts\release"
if errorlevel 1 (
  echo Could not clear the previous release staging directory.
  popd
  exit /b 1
)

if /i "%RELEASE_MODE%"=="local" (
  echo RELEASE-MODE: LOCAL development package; NOT A PUBLISHABLE RELEASE CANDIDATE.
)

call "%~dp0build.cmd"
if errorlevel 1 (
  echo Release failed because the deterministic build did not pass.
  popd
  exit /b 1
)

call "%~dp0test.cmd"
if errorlevel 1 (
  echo Release failed because the native-window tests did not pass.
  popd
  exit /b 1
)

set "RELEASE_PHASE=package"
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command ^
  "$lines=[IO.File]::ReadAllLines('%~f0');" ^
  "$marker=[Array]::IndexOf($lines, ':__RELEASE_POWERSHELL__');" ^
  "if ($marker -lt 0) { throw 'The embedded release script was not found.' };" ^
  "$body=$lines[($marker+1)..($lines.Length-1)] -join [Environment]::NewLine;" ^
  "& ([ScriptBlock]::Create($body))"
if errorlevel 1 (
  echo Release packaging failed.
  popd
  exit /b 1
)

if /i "%RELEASE_MODE%"=="local" (
  echo LOCAL package staged under artifacts\release. Do not upload or attach it.
) else (
  echo Strict release candidate staged successfully under artifacts\release.
)
popd
exit /b 0

:__RELEASE_POWERSHELL__
$ErrorActionPreference = 'Stop'

try {
    $root = (Get-Location).Path
    $mode = $env:RELEASE_MODE
    $signatureMode = $env:RELEASE_SIGNATURE
    $phase = $env:RELEASE_PHASE
    if ($mode -cne 'strict' -and $mode -cne 'local') {
        throw ('Unsupported RELEASE_MODE value: {0}.' -f $mode)
    }
    if ($signatureMode -cne 'unsigned' -and $signatureMode -cne 'signed') {
        throw ('Unsupported RELEASE_SIGNATURE value: {0}.' -f $signatureMode)
    }
    if ($phase -cne 'preflight' -and $phase -cne 'package') {
        throw ('Unsupported RELEASE_PHASE value: {0}.' -f $phase)
    }
    if ($mode -ceq 'local' -and $env:GITHUB_ACTIONS -ceq 'true') {
        throw 'Local release mode is forbidden in GitHub Actions; strict provenance is required.'
    }

    function Read-AssemblyAttribute {
        param([string]$Attribute)

        $text = [IO.File]::ReadAllText((Join-Path $root 'src\Program.cs'))
        $found = [regex]::Matches(
            $text,
            '\[assembly:\s*' + [regex]::Escape($Attribute) + '\(\x22([^\x22]+)\x22\)\]'
        )
        if ($found.Count -ne 1) {
            throw ('Expected exactly one {0} in src\Program.cs; found {1}.' -f $Attribute, $found.Count)
        }
        $found[0].Groups[1].Value
    }

    $version = Read-AssemblyAttribute 'AssemblyInformationalVersion'
    if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
        throw ('AssemblyInformationalVersion {0} must be a three-part numeric release version.' -f $version)
    }

    $assemblyVersion = $version + '.0'
    if ((Read-AssemblyAttribute 'AssemblyVersion') -cne $assemblyVersion) {
        throw ('AssemblyVersion does not equal {0}.' -f $assemblyVersion)
    }
    if ((Read-AssemblyAttribute 'AssemblyFileVersion') -cne $assemblyVersion) {
        throw ('AssemblyFileVersion does not equal {0}.' -f $assemblyVersion)
    }

    $manifestPath = Join-Path $root 'src\app.manifest'
    $xml = New-Object Xml.XmlDocument
    $xml.Load($manifestPath)
    $namespaces = New-Object Xml.XmlNamespaceManager($xml.NameTable)
    $namespaces.AddNamespace('asm', 'urn:schemas-microsoft-com:asm.v1')
    $manifestVersion = $xml.SelectSingleNode('/asm:assembly/asm:assemblyIdentity/@version', $namespaces)
    if ($null -eq $manifestVersion -or $manifestVersion.Value -cne $assemblyVersion) {
        throw ('src\app.manifest does not report {0}.' -f $assemblyVersion)
    }

    $releaseNotes = Join-Path $root ('docs\release-notes\v' + $version + '.md')
    if (-not (Test-Path -LiteralPath $releaseNotes -PathType Leaf)) {
        $relativeNotes = $releaseNotes.Substring($root.Length + 1)
        throw ('Required release notes file is missing: {0}. Lambert owns the release notes; do not invent or substitute fallback content.' -f $relativeNotes)
    }

    function Get-PeCertificateTable {
        param(
            [string]$Path,
            [string]$Description
        )

        if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
            throw ('{0} is missing: {1}.' -f $Description, $Path)
        }
        $bytes = [IO.File]::ReadAllBytes($Path)
        if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
            throw ('{0} is not an MZ executable: {1}.' -f $Description, $Path)
        }

        $peOffset = [int][BitConverter]::ToUInt32($bytes, 0x3C)
        if ($peOffset -lt 0 -or $peOffset -gt ($bytes.Length - 26)) {
            throw ('{0} has an invalid PE offset: {1}.' -f $Description, $Path)
        }
        $optionalOffset = $peOffset + 24
        $optionalMagic = [BitConverter]::ToUInt16($bytes, $optionalOffset)
        $certificateOffset = if ($optionalMagic -eq 0x10B) {
            $optionalOffset + 128
        }
        elseif ($optionalMagic -eq 0x20B) {
            $optionalOffset + 144
        }
        else {
            throw ('{0} is not PE32 or PE32+: {1}.' -f $Description, $Path)
        }
        if (($certificateOffset + 8) -gt $bytes.Length) {
            throw ('{0} has a truncated PE optional header: {1}.' -f $Description, $Path)
        }

        $certificateStart = [int][BitConverter]::ToUInt32($bytes, $certificateOffset)
        $certificateLength = [int][BitConverter]::ToUInt32($bytes, $certificateOffset + 4)
        if (($certificateStart -eq 0) -ne ($certificateLength -eq 0)) {
            throw ('{0} has an invalid Authenticode certificate table: {1}.' -f $Description, $Path)
        }
        if ($certificateStart -ne 0) {
            $certificateEnd = [int64]$certificateStart + [int64]$certificateLength
            if ($certificateStart -lt ($peOffset + 24) -or $certificateEnd -ne $bytes.Length) {
                throw ('{0} has unexpected bytes around the Authenticode certificate table: {1}.' -f $Description, $Path)
            }
        }

        [pscustomobject]@{
            CertificateStart = $certificateStart
            CertificateLength = $certificateLength
            Bytes = $bytes
            OptionalOffset = $optionalOffset
            CertificateOffset = $certificateOffset
        }
    }

    function Assert-Unsigned {
        param(
            [string]$Path,
            [string]$Description = 'release executable'
        )

        $table = Get-PeCertificateTable $Path $Description
        if ($table.CertificateStart -ne 0 -or $table.CertificateLength -ne 0) {
            throw (
                'Expected unsigned {0} {1}, but it contains an Authenticode certificate table.' -f
                $Description,
                $Path
            )
        }
    }

    function Assert-SignedInput {
        param([string]$Path)

        $table = Get-PeCertificateTable $Path 'signed input executable'
        if ($table.CertificateStart -eq 0 -or $table.CertificateLength -eq 0) {
            throw ('Signed input executable has no embedded Authenticode certificate table: {0}.' -f $Path)
        }

        try {
            $signature = Get-AuthenticodeSignature -LiteralPath $Path -ErrorAction Stop
        }
        catch {
            throw ('Signed input Authenticode verification could not run for {0}: {1}' -f $Path, $_.Exception.Message)
        }
        if ($null -eq $signature -or $signature.Status -ne 'Valid') {
            $status = if ($null -eq $signature) { '<none>' } else { [string]$signature.Status }
            $message = if ($null -eq $signature) { '' } else { [string]$signature.StatusMessage }
            throw (
                'Signed input Authenticode status is {0}, not Valid, for {1}: {2}' -f
                $status,
                $Path,
                $message
            )
        }
        if ($null -eq $signature.SignerCertificate) {
            throw ('Signed input has no Authenticode signer certificate: {0}.' -f $Path)
        }
        if ($null -eq $signature.TimeStamperCertificate) {
            throw ('Signed input is missing a trusted timestamp certificate: {0}.' -f $Path)
        }
    }

    function Get-CanonicalPeHash {
        param([string]$Path)

        $table = Get-PeCertificateTable $Path 'PE executable'
        $bytes = [byte[]]$table.Bytes.Clone()
        if ($table.CertificateStart -ne 0) {
            [Array]::Resize([ref]$bytes, $table.CertificateStart)
        }
        [Array]::Clear($bytes, $table.OptionalOffset + 64, 4)
        [Array]::Clear($bytes, $table.CertificateOffset, 8)
        $algorithm = [Security.Cryptography.SHA256]::Create()
        try {
            return [BitConverter]::ToString($algorithm.ComputeHash($bytes)).Replace('-', '')
        }
        finally {
            $algorithm.Dispose()
        }
    }

    $signedInputPath = $null
    if ($signatureMode -ceq 'signed') {
        $configuredSignedInput = $env:VSCTABS_SIGNED_INPUT
        if ([string]::IsNullOrWhiteSpace($configuredSignedInput)) {
            throw 'Signed packaging requires VSCTABS_SIGNED_INPUT to identify an externally signed VSCTabs executable.'
        }
        $configuredSignedInput = $configuredSignedInput.Trim()
        $signedInputPath = if ([IO.Path]::IsPathRooted($configuredSignedInput)) {
            [IO.Path]::GetFullPath($configuredSignedInput)
        }
        else {
            [IO.Path]::GetFullPath((Join-Path $root $configuredSignedInput))
        }
        if (-not (Test-Path -LiteralPath $signedInputPath -PathType Leaf)) {
            throw ('VSCTABS_SIGNED_INPUT does not identify an existing file: {0}.' -f $signedInputPath)
        }

        $releaseDirectory = Join-Path $root 'artifacts\release'
        $releaseDirectoryPrefix = [IO.Path]::GetFullPath($releaseDirectory).TrimEnd('\') + '\'
        $signedInputFullPath = [IO.Path]::GetFullPath($signedInputPath)
        $forbiddenInputs = @(
            [IO.Path]::GetFullPath((Join-Path $root 'artifacts\VSCTabs.exe')),
            [IO.Path]::GetFullPath((Join-Path $root 'dist\VSCTabs.exe'))
        )
        if ($forbiddenInputs -contains $signedInputFullPath -or
            $signedInputFullPath.StartsWith($releaseDirectoryPrefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw (
                'VSCTABS_SIGNED_INPUT must be a separate signed copy outside artifacts\release and must not name the deterministic build or reviewed dist executable: {0}.' -f
                $signedInputPath
            )
        }

        Assert-SignedInput $signedInputPath
    }

    $expectedTag = 'v' + $version
    if ($mode -ceq 'strict') {
        $git = Get-Command git.exe -ErrorAction SilentlyContinue
        if ($null -eq $git) {
            throw 'Strict release provenance requires git.exe.'
        }

        $top = @(& $git.Source -C $root rev-parse --show-toplevel 2>$null)
        if ($LASTEXITCODE -ne 0 -or $top.Count -ne 1) {
            throw 'Strict release provenance could not identify the repository root.'
        }
        if ([IO.Path]::GetFullPath($top[0]).TrimEnd('\') -ine [IO.Path]::GetFullPath($root).TrimEnd('\')) {
            throw 'Strict release provenance must run from the repository root selected by Git.'
        }

        $headCommitLines = @(& $git.Source -C $root rev-parse --verify 'HEAD^{commit}' 2>$null)
        if ($LASTEXITCODE -ne 0 -or $headCommitLines.Count -ne 1) {
            throw 'Strict release provenance could not resolve HEAD.'
        }
        $headCommit = $headCommitLines[0].Trim()

        $tagCommitLines = @(& $git.Source -C $root rev-parse --verify ('refs/tags/' + $expectedTag + '^{commit}') 2>$null)
        if ($LASTEXITCODE -ne 0 -or $tagCommitLines.Count -ne 1) {
            throw ('Strict release provenance requires exact tag {0}; the tag does not exist.' -f $expectedTag)
        }
        $tagCommit = $tagCommitLines[0].Trim()
        if ($tagCommit -cne $headCommit) {
            throw (
                'Strict release provenance requires {0} to point at HEAD; tag commit {1}, HEAD {2}.' -f
                $expectedTag,
                $tagCommit,
                $headCommit
            )
        }

        $headReleaseTags = @(
            & $git.Source -C $root tag --points-at HEAD 2>$null |
                Where-Object { $_ -cmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' }
        )
        if ($LASTEXITCODE -ne 0) {
            throw 'Strict release provenance could not enumerate tags at HEAD.'
        }
        if ($headReleaseTags.Count -ne 1 -or $headReleaseTags[0] -cne $expectedTag) {
            throw (
                'Strict release provenance expected only tag {0} at HEAD; found: {1}.' -f
                $expectedTag,
                $(if ($headReleaseTags.Count -eq 0) { '<none>' } else { $headReleaseTags -join ', ' })
            )
        }

        $requestedTag = $null
        if (-not [string]::IsNullOrWhiteSpace($env:RELEASE_TAG)) {
            $requestedTag = $env:RELEASE_TAG.Trim()
            if ($requestedTag -cne $expectedTag) {
                throw ('RELEASE_TAG {0} disagrees with source version tag {1}.' -f $requestedTag, $expectedTag)
            }
        }

        if ($env:GITHUB_ACTIONS -ceq 'true') {
            if ($env:GITHUB_EVENT_NAME -ceq 'workflow_dispatch') {
                if ([string]::IsNullOrWhiteSpace($requestedTag)) {
                    throw 'Manual release candidates require an explicit version-tag input in RELEASE_TAG.'
                }
            }
            else {
                if ($env:GITHUB_REF_TYPE -cne 'tag') {
                    throw ('Release candidate upload is forbidden for GitHub event {0}; GITHUB_REF_TYPE is {1}.' -f $env:GITHUB_EVENT_NAME, $env:GITHUB_REF_TYPE)
                }
                if ([string]::IsNullOrWhiteSpace($env:GITHUB_REF_NAME) -or $env:GITHUB_REF_NAME.Trim() -cne $expectedTag) {
                    throw ('GITHUB_REF_NAME {0} disagrees with source version tag {1}.' -f $env:GITHUB_REF_NAME, $expectedTag)
                }
                if ([string]::IsNullOrWhiteSpace($env:GITHUB_SHA) -or $env:GITHUB_SHA.Trim() -cne $headCommit) {
                    throw ('GITHUB_SHA {0} does not point at the verified HEAD/tag commit {1}.' -f $env:GITHUB_SHA, $headCommit)
                }
            }
        }

        $status = @(& $git.Source -C $root status --porcelain --untracked-files=all)
        if ($LASTEXITCODE -ne 0) {
            throw 'Strict release provenance could not inspect the working tree.'
        }
        if ($status.Count -ne 0) {
            throw ('Strict release provenance requires a clean tagged checkout; working-tree changes: {0}.' -f ($status -join '; '))
        }
        Write-Host (
            'Verified strict release provenance: {0} -> HEAD {1}{2}.' -f
            $expectedTag,
            $headCommit,
            $(if ([string]::IsNullOrWhiteSpace($requestedTag)) { '' } else { ' (explicit request accepted)' })
        )
    }
    else {
        Write-Warning ('LOCAL development package for version {0}; not a publishable release candidate.' -f $version)
    }

    if ($phase -ceq 'preflight') {
        exit 0
    }

    $required = @(
        'LICENSE',
        'README.md',
        'docs\user-guide.md',
        'dist\VSCTabs.exe',
        'dist\SHA256SUMS.txt',
        'artifacts\VSCTabs.exe'
    )
    foreach ($relative in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $root $relative) -PathType Leaf)) {
            throw ('Required packaging input is missing: {0}.' -f $relative)
        }
    }

    function Assert-SameBytes {
        param(
            [string]$LeftPath,
            [string]$RightPath
        )

        $left = [IO.File]::ReadAllBytes($LeftPath)
        $right = [IO.File]::ReadAllBytes($RightPath)
        if ($left.Length -ne $right.Length) {
            throw ('Binary length differs: {0} and {1}.' -f $LeftPath, $RightPath)
        }
        for ($i = 0; $i -lt $left.Length; $i++) {
            if ($left[$i] -ne $right[$i]) {
                throw ('Binary bytes differ at offset {0}: {1} and {2}.' -f $i, $LeftPath, $RightPath)
            }
        }
    }

    function Get-Sha256 {
        param([string]$Path)

        $algorithm = [Security.Cryptography.SHA256]::Create()
        $stream = [IO.File]::OpenRead($Path)
        try {
            [BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-', '')
        }
        finally {
            $stream.Dispose()
            $algorithm.Dispose()
        }
    }

    function Assert-SelfContainedMarkdown {
        param(
            [string]$ArchiveName,
            [string]$Path,
            [string[]]$AllowedNames
        )

        $text = [IO.File]::ReadAllText($Path)
        $links = [regex]::Matches($text, '\!?\[[^\]]*\]\((?<target>[^)]+)\)')
        foreach ($link in $links) {
            $targetText = $link.Groups['target'].Value.Trim()
            $token = [regex]::Match($targetText, '^(?<url><[^>]+>|[^\s]+)')
            if (-not $token.Success) {
                throw ('Markdown link could not be parsed in packaged {0}: {1}.' -f $ArchiveName, $targetText)
            }
            $target = $token.Groups['url'].Value.TrimStart('<').TrimEnd('>')
            if ($target.StartsWith('#')) {
                continue
            }

            $uri = $null
            if ([Uri]::TryCreate($target, [UriKind]::Absolute, [ref]$uri)) {
                if ($uri.Scheme -notin @('http', 'https') -or
                    $uri.Host -cnotin @('github.com', 'raw.githubusercontent.com')) {
                    throw ('Packaged {0} contains an unsupported external link: {1}.' -f $ArchiveName, $target)
                }
                continue
            }

            $relative = $target -replace '[?#].*$'
            if ([string]::IsNullOrWhiteSpace($relative) -or $relative.StartsWith('/')) {
                throw ('Packaged {0} contains an invalid relative link: {1}.' -f $ArchiveName, $target)
            }
            $relative = [Uri]::UnescapeDataString($relative.Replace('\', '/'))
            $archiveDirectory = [IO.Path]::GetDirectoryName($ArchiveName).Replace('\', '/')
            $joined = if ([string]::IsNullOrEmpty($archiveDirectory)) {
                $relative
            }
            else {
                $archiveDirectory + '/' + $relative
            }
            $resolvedUri = New-Object Uri(('https://archive.invalid/' + $joined), [UriKind]::Absolute)
            $resolved = $resolvedUri.AbsolutePath.TrimStart('/')
            $resolved = [Uri]::UnescapeDataString($resolved)
            if ($AllowedNames -cnotcontains $resolved) {
                throw (
                    'Packaged {0} has a relative link outside the four-file ZIP allowlist: {1} -> {2}.' -f
                    $ArchiveName,
                    $target,
                    $resolved
                )
            }
        }
    }

    $distExe = Join-Path $root 'dist\VSCTabs.exe'
    $distManifest = Join-Path $root 'dist\SHA256SUMS.txt'
    $builtExe = Join-Path $root 'artifacts\VSCTabs.exe'
    $manifestEntries = @(
        Get-Content -LiteralPath $distManifest |
            Where-Object { $_ -match '^[0-9A-Fa-f]{64}\s+\*?VSCTabs\.exe\s*$' }
    )
    if ($manifestEntries.Count -ne 1) {
        throw 'dist\SHA256SUMS.txt must contain exactly one checksum entry for VSCTabs.exe.'
    }

    $expectedDistHash = ($manifestEntries[0] -split '\s+', 2)[0].ToUpperInvariant()
    $actualDistHash = Get-Sha256 $distExe
    if ($actualDistHash -cne $expectedDistHash) {
        throw (
            'dist\VSCTabs.exe does not match dist\SHA256SUMS.txt: expected {0}, got {1}.' -f
            $expectedDistHash,
            $actualDistHash
        )
    }

    Assert-SameBytes $builtExe $distExe
    Assert-Unsigned $builtExe 'deterministic build executable'
    Assert-Unsigned $distExe 'reviewed dist executable'

    $packageInput = $builtExe
    if ($signatureMode -ceq 'signed') {
        Assert-SignedInput $signedInputPath
        $builtPayloadHash = Get-CanonicalPeHash $builtExe
        $signedPayloadHash = Get-CanonicalPeHash $signedInputPath
        if ($signedPayloadHash -cne $builtPayloadHash) {
            throw (
                'Signed input canonical PE payload does not match the deterministic unsigned build: signed {0}, build {1}, input {2}.' -f
                $signedPayloadHash,
                $builtPayloadHash,
                $signedInputPath
            )
        }
        $packageInput = $signedInputPath
    }

    $releaseDirectory = Join-Path $root 'artifacts\release'
    New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
    $stagedExe = Join-Path $releaseDirectory 'VSCTabs.exe'
    [IO.File]::Copy($packageInput, $stagedExe, $true)
    if ($signatureMode -ceq 'unsigned') {
        Assert-SameBytes $stagedExe $distExe
        Assert-Unsigned $stagedExe 'staged release executable'
    }
    else {
        Assert-SignedInput $stagedExe
        if ((Get-CanonicalPeHash $stagedExe) -cne $builtPayloadHash) {
            throw 'Staged signed executable canonical PE payload changed during packaging.'
        }
        if ((Get-Sha256 $stagedExe) -cne (Get-Sha256 $packageInput)) {
            throw 'Staged signed executable does not contain the externally signed input bytes.'
        }
    }

    $archivePath = Join-Path $releaseDirectory ('VSCTabs-v' + $version + '-windows.zip')
    Add-Type -AssemblyName System.IO.Compression
    $zipEntries = @(
        [pscustomobject]@{ Name = 'VSCTabs.exe'; Path = $stagedExe },
        [pscustomobject]@{ Name = 'LICENSE'; Path = (Join-Path $root 'LICENSE') },
        [pscustomobject]@{ Name = 'README.md'; Path = (Join-Path $root 'README.md') },
        [pscustomobject]@{ Name = 'docs/user-guide.md'; Path = (Join-Path $root 'docs\user-guide.md') }
    )
    $zipEntryNames = @($zipEntries | ForEach-Object { $_.Name })
    foreach ($spec in $zipEntries) {
        if ($spec.Name.EndsWith('.md')) {
            Assert-SelfContainedMarkdown $spec.Name $spec.Path $zipEntryNames
        }
    }

    $zipStream = [IO.File]::Open(
        $archivePath,
        [IO.FileMode]::Create,
        [IO.FileAccess]::Write,
        [IO.FileShare]::None
    )
    try {
        $archive = New-Object IO.Compression.ZipArchive(
            $zipStream,
            [IO.Compression.ZipArchiveMode]::Create,
            $false
        )
        try {
            foreach ($spec in $zipEntries) {
                $entry = $archive.CreateEntry(
                    $spec.Name,
                    [IO.Compression.CompressionLevel]::Optimal
                )
                $entry.LastWriteTime = New-Object DateTimeOffset(
                    1980,
                    1,
                    1,
                    0,
                    0,
                    0,
                    [TimeSpan]::Zero
                )
                $entry.ExternalAttributes = 0
                $destination = $entry.Open()
                try {
                    $source = [IO.File]::OpenRead($spec.Path)
                    try {
                        $source.CopyTo($destination)
                    }
                    finally {
                        $source.Dispose()
                    }
                }
                finally {
                    $destination.Dispose()
                }
            }
        }
        finally {
            $archive.Dispose()
        }
    }
    finally {
        $zipStream.Dispose()
    }

    $readStream = [IO.File]::OpenRead($archivePath)
    try {
        $readArchive = New-Object IO.Compression.ZipArchive(
            $readStream,
            [IO.Compression.ZipArchiveMode]::Read,
            $false
        )
        try {
            $actualNames = @($readArchive.Entries | ForEach-Object { $_.FullName })
        }
        finally {
            $readArchive.Dispose()
        }
    }
    finally {
        $readStream.Dispose()
    }

    $expectedNames = @($zipEntries | ForEach-Object { $_.Name })
    if (($actualNames -join [char]10) -cne ($expectedNames -join [char]10)) {
        throw (
            'ZIP allowlist failed. Expected: {0}; found: {1}.' -f
            ($expectedNames -join ', '),
            ($actualNames -join ', ')
        )
    }

    $hashLines = @(
        ((Get-Sha256 $stagedExe) + '  VSCTabs.exe'),
        (
            (Get-Sha256 $archivePath) + '  ' +
            [IO.Path]::GetFileName($archivePath)
        )
    )
    $checksumPath = Join-Path $releaseDirectory 'SHA256SUMS.txt'
    [IO.File]::WriteAllLines(
        $checksumPath,
        $hashLines,
        [Text.UTF8Encoding]::new($false)
    )

    $stagedFiles = @(
        Get-ChildItem -LiteralPath $releaseDirectory -File |
            Sort-Object Name |
            ForEach-Object { $_.Name }
    )
    $expectedFiles = @(
        ('VSCTabs-v' + $version + '-windows.zip'),
        'VSCTabs.exe',
        'SHA256SUMS.txt'
    ) | Sort-Object
    if (($stagedFiles -join [char]10) -cne ($expectedFiles -join [char]10)) {
        throw ('Release staging contains unexpected files: {0}.' -f ($stagedFiles -join ', '))
    }

    Write-Host (
        'Staged {0} release {1} at artifacts\release.' -f
        $signatureMode,
        $version
    )
    Write-Host (
        'SHA256 ' +
        (Get-Sha256 $stagedExe) +
        '  VSCTabs.exe'
    )
    Write-Host (
        'SHA256 ' +
        (Get-Sha256 $archivePath) +
        '  ' +
        [IO.Path]::GetFileName($archivePath)
    )
}
catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
