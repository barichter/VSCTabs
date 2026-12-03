@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "VERIFY_RELEASE_ROOT=%~dp0"
set "VERIFY_RELEASE_SCRIPT=%~f0"
set "VERIFY_RELEASE_SIGNATURE=unsigned"
set "VERIFY_RELEASE_VERIFICATION_MODE=strict"

if "%~1"=="" goto run
if /I "%~1"=="unsigned" goto validateLocal
if /I "%~1"=="/unsigned" goto validateLocal
if /I "%~1"=="signed" (
  set "VERIFY_RELEASE_SIGNATURE=signed"
  goto validateLocal
)
if /I "%~1"=="/signed" (
  set "VERIFY_RELEASE_SIGNATURE=signed"
  goto validateLocal
)
goto usage

:validateLocal
if "%~2"=="" goto run
if /I not "%~2"=="local" goto usage
if not "%~3"=="" goto usage
set "VERIFY_RELEASE_VERIFICATION_MODE=local"
goto run

:run
where powershell.exe >nul 2>&1
if errorlevel 1 (
  echo VERIFY-RELEASE: ERROR: Windows PowerShell 5.x is required.
  exit /b 1
)
powershell.exe -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "$text=[IO.File]::ReadAllText($env:VERIFY_RELEASE_SCRIPT); $marker=':__VERIFY_RELEASE_POWERSHELL__'; $index=$text.LastIndexOf($marker); if($index -lt 0){Write-Error 'Embedded PowerShell verifier marker is missing.'; exit 1}; $code=$text.Substring($index + $marker.Length); & ([scriptblock]::Create($code))"
set "VERIFY_RELEASE_RESULT=%ERRORLEVEL%"
exit /b %VERIFY_RELEASE_RESULT%

:usage
echo Usage: verify-release.cmd [unsigned^|signed] [local]
echo.
echo   unsigned   Require the unsigned candidate Authenticode policy. This is the default mode under verification.
echo   signed     Require a valid Authenticode signature for a separately approved signed candidate.
echo   local      Allow explicitly non-publishable local evidence; unavailable in GitHub Actions.
echo.
echo The default verification mode is strict and requires the exact version tag at the candidate commit.
exit /b 2

:__VERIFY_RELEASE_POWERSHELL__
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$root = [IO.Path]::GetFullPath($env:VERIFY_RELEASE_ROOT).TrimEnd('\', '/')
$signatureMode = $env:VERIFY_RELEASE_SIGNATURE
$verificationMode = $env:VERIFY_RELEASE_VERIFICATION_MODE
$workRoot = $null

function Fail-Verification
{
    param([Parameter(Mandatory = $true)][string] $Message)
    throw $Message
}

function Write-Check
{
    param([Parameter(Mandatory = $true)][string] $Message)
    Write-Host ("VERIFY-RELEASE: {0}" -f $Message)
}

function Require-File
{
    param(
        [Parameter(Mandatory = $true)][string] $Path,
        [Parameter(Mandatory = $true)][string] $Description
    )

    if (-not [IO.File]::Exists($Path))
    {
        Fail-Verification ("Missing {0}: {1}" -f $Description, $Path)
    }
}

function Get-Sha256
{
    param([Parameter(Mandatory = $true)][string] $Path)

    Require-File $Path 'artifact'
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try
    {
        return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
    }
    finally
    {
        $stream.Dispose()
        $sha.Dispose()
    }
}

function Get-CanonicalPeHash
{
    param([Parameter(Mandatory = $true)][string] $Path)

    Require-File $Path 'PE executable'
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A)
    {
        Fail-Verification ("PE provenance check failed: {0} is not an MZ executable." -f $Path)
    }

    $peOffset = [int][BitConverter]::ToUInt32($bytes, 0x3C)
    if ($peOffset -lt 0 -or $peOffset -gt ($bytes.Length - 24))
    {
        Fail-Verification ("PE provenance check failed: {0} has an invalid PE offset." -f $Path)
    }
    if ($bytes[$peOffset] -ne 0x50 -or $bytes[$peOffset + 1] -ne 0x45 -or $bytes[$peOffset + 2] -ne 0 -or $bytes[$peOffset + 3] -ne 0)
    {
        Fail-Verification ("PE provenance check failed: {0} does not have a PE signature." -f $Path)
    }
    $optionalOffset = $peOffset + 24
    $optionalMagic = [BitConverter]::ToUInt16($bytes, $optionalOffset)
    if ($optionalMagic -eq 0x10B)
    {
        $certificateOffset = $optionalOffset + 128
    }
    elseif ($optionalMagic -eq 0x20B)
    {
        $certificateOffset = $optionalOffset + 144
    }
    else
    {
        Fail-Verification ("PE provenance check failed: {0} is not PE32 or PE32+." -f $Path)
    }

    if (($optionalOffset + 68) -gt $bytes.Length -or ($certificateOffset + 8) -gt $bytes.Length)
    {
        Fail-Verification ("PE provenance check failed: {0} has a truncated optional header." -f $Path)
    }
    $certificateStart = [int][BitConverter]::ToUInt32($bytes, $certificateOffset)
    $certificateLength = [int][BitConverter]::ToUInt32($bytes, $certificateOffset + 4)
    if (($certificateStart -eq 0) -ne ($certificateLength -eq 0))
    {
        Fail-Verification ("PE provenance check failed: {0} has an invalid certificate table." -f $Path)
    }
    if ($certificateStart -ne 0)
    {
        $certificateEnd = [int64]$certificateStart + [int64]$certificateLength
        if ($certificateStart -lt ($peOffset + 24) -or $certificateEnd -ne $bytes.Length)
        {
            Fail-Verification ("PE provenance check failed: {0} has unexpected bytes around the certificate table." -f $Path)
        }
        [Array]::Resize([ref]$bytes, $certificateStart)
    }

    [Array]::Clear($bytes, $optionalOffset + 64, 4)
    [Array]::Clear($bytes, $certificateOffset, 8)
    $sha = [Security.Cryptography.SHA256]::Create()
    try
    {
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '')
    }
    finally
    {
        $sha.Dispose()
    }
}

function Get-OnlyMatch
{
    param(
        [Parameter(Mandatory = $true)][string] $Text,
        [Parameter(Mandatory = $true)][string] $Pattern,
        [Parameter(Mandatory = $true)][string] $Description
    )

    $found = [regex]::Matches($Text, $Pattern, [Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if ($found.Count -ne 1)
    {
        Fail-Verification ("Version mismatch: expected exactly one {0}, found {1}." -f $Description, $found.Count)
    }

    return $found[0].Groups[1].Value
}

function Invoke-CommandScript
{
    param(
        [Parameter(Mandatory = $true)][string] $Path,
        [Parameter(Mandatory = $true)][string] $Description
    )

    Require-File $Path $Description
    Write-Check ("Running {0}..." -f $Description)
    $commandLine = 'call "' + $Path + '"'
    $previousErrorAction = $ErrorActionPreference
    try
    {
        $ErrorActionPreference = 'Continue'
        $output = & $env:ComSpec /d /c $commandLine 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally
    {
        $ErrorActionPreference = $previousErrorAction
    }
    if ($output)
    {
        $output | ForEach-Object { Write-Host $_ }
    }
    if ($exitCode -ne 0)
    {
        Fail-Verification ("{0} failed with exit code {1}." -f $Description, $exitCode)
    }
    if (@($output | Where-Object { $_ -match '(?im)warning CS\d+\s*:' }).Count -ne 0)
    {
        Fail-Verification ("{0} emitted a C# compiler warning." -f $Description)
    }
}

function Read-ChecksumManifest
{
    param([Parameter(Mandatory = $true)][string] $Path)

    Require-File $Path 'SHA-256 manifest'
    $records = @()
    $lineNumber = 0
    foreach ($line in [IO.File]::ReadAllLines($Path))
    {
        $lineNumber++
        if ([string]::IsNullOrWhiteSpace($line))
        {
            Fail-Verification ("Checksum mismatch: {0} has a blank line at line {1}." -f $Path, $lineNumber)
        }

        $match = [regex]::Match($line, '^([0-9A-Fa-f]{64})  (.+)$')
        if (-not $match.Success -or $match.Groups[2].Value.Trim() -ne $match.Groups[2].Value)
        {
            Fail-Verification ("Checksum mismatch: {0} has an invalid entry at line {1}." -f $Path, $lineNumber)
        }

        $name = $match.Groups[2].Value
        if ($name.IndexOfAny([char[]]@('/', '\', ':')) -ge 0 -or $name -eq '.' -or $name -eq '..')
        {
            Fail-Verification ("Checksum mismatch: {0} does not use a final basename at line {1}." -f $Path, $lineNumber)
        }

        if (@($records | Where-Object { $_.Name -ceq $name }).Count -ne 0)
        {
            Fail-Verification ("Checksum mismatch: duplicate filename {0} in {1}." -f $name, $Path)
        }

        $records += [pscustomobject]@{
            Hash = $match.Groups[1].Value.ToUpperInvariant()
            Name = $name
        }
    }

    if ($records.Count -eq 0)
    {
        Fail-Verification ("Checksum mismatch: {0} contains no entries." -f $Path)
    }

    return $records
}

function Assert-Manifest
{
    param(
        [Parameter(Mandatory = $true)][string] $ManifestPath,
        [Parameter(Mandatory = $true)][string[]] $ExpectedNames,
        [Parameter(Mandatory = $true)][string] $ArtifactRoot
    )

    $records = @(Read-ChecksumManifest $ManifestPath)
    $actualNames = @($records | ForEach-Object { $_.Name })
    foreach ($expected in $ExpectedNames)
    {
        if (@($actualNames | Where-Object { $_ -ceq $expected }).Count -ne 1)
        {
            Fail-Verification ("Checksum mismatch: {0} must contain exactly one entry for {1}." -f $ManifestPath, $expected)
        }
    }
    foreach ($actual in $actualNames)
    {
        if (@($ExpectedNames | Where-Object { $_ -ceq $actual }).Count -ne 1)
        {
            Fail-Verification ("Unexpected checksum manifest entry {0} in {1}." -f $actual, $ManifestPath)
        }
    }
    if ($actualNames.Count -ne $ExpectedNames.Count)
    {
        Fail-Verification ("Checksum mismatch: {0} does not contain the exact expected file set." -f $ManifestPath)
    }

    foreach ($record in $records)
    {
        $artifactPath = Join-Path $ArtifactRoot $record.Name
        Require-File $artifactPath ("file named by {0}" -f $ManifestPath)
        $actualHash = Get-Sha256 $artifactPath
        if ($record.Hash -cne $actualHash)
        {
            Fail-Verification ("Checksum mismatch: {0} lists {1} as {2}, actual SHA-256 is {3}." -f $ManifestPath, $record.Name, $record.Hash, $actualHash)
        }
    }
}

function Assert-PeVersion
{
    param(
        [Parameter(Mandatory = $true)][string] $Path,
        [Parameter(Mandatory = $true)][string] $ExpectedFileVersion,
        [Parameter(Mandatory = $true)][string] $ExpectedProductVersion
    )

    Require-File $Path 'PE executable'
    $stream = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
    try
    {
        $header = New-Object byte[] 64
        if ($stream.Read($header, 0, $header.Length) -ne $header.Length -or $header[0] -ne 0x4D -or $header[1] -ne 0x5A)
        {
            Fail-Verification ("PE version check failed: {0} is not an MZ executable." -f $Path)
        }

        $peOffset = [BitConverter]::ToInt32($header, 0x3C)
        if ($peOffset -lt 0 -or $peOffset -gt ($stream.Length - 4))
        {
            Fail-Verification ("PE version check failed: {0} has an invalid PE offset." -f $Path)
        }

        $stream.Position = $peOffset
        $signature = New-Object byte[] 4
        if ($stream.Read($signature, 0, 4) -ne 4 -or $signature[0] -ne 0x50 -or $signature[1] -ne 0x45 -or $signature[2] -ne 0 -or $signature[3] -ne 0)
        {
            Fail-Verification ("PE version check failed: {0} does not have a PE signature." -f $Path)
        }
    }
    finally
    {
        $stream.Dispose()
    }

    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    if ($info.FileVersion -cne $ExpectedFileVersion)
    {
        Fail-Verification ("PE version mismatch: {0} reports file version {1}, expected {2}." -f $Path, $info.FileVersion, $ExpectedFileVersion)
    }
    if ($info.ProductVersion -cne $ExpectedProductVersion)
    {
        Fail-Verification ("PE version mismatch: {0} reports product version {1}, expected {2}." -f $Path, $info.ProductVersion, $ExpectedProductVersion)
    }
}

function Assert-SignatureState
{
    param(
        [Parameter(Mandatory = $true)][string] $Path,
        [Parameter(Mandatory = $true)][string] $Mode
    )

    Require-File $Path 'executable for Authenticode verification'
    if (-not ('CodeWindowTabsReleaseTrust' -as [type]))
    {
        $trustType = @'
using System;
using System.Runtime.InteropServices;

public static class CodeWindowTabsReleaseTrust
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class WinTrustFileInfo
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    private static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid action, IntPtr data);

    public static uint Verify(string path)
    {
        WinTrustFileInfo fileInfo = new WinTrustFileInfo();
        fileInfo.cbStruct = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo));
        fileInfo.pcwszFilePath = path;

        IntPtr fileInfoPointer = Marshal.AllocHGlobal((int)fileInfo.cbStruct);
        IntPtr dataPointer = IntPtr.Zero;
        try
        {
            Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);
            WinTrustData data = new WinTrustData();
            data.cbStruct = (uint)Marshal.SizeOf(typeof(WinTrustData));
            data.dwUIChoice = 2;
            data.fdwRevocationChecks = 0;
            data.dwUnionChoice = 1;
            data.pFile = fileInfoPointer;
            data.dwStateAction = 1;
            data.dwProvFlags = 0x2000;
            dataPointer = Marshal.AllocHGlobal((int)data.cbStruct);
            Marshal.StructureToPtr(data, dataPointer, false);

            Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            uint result = WinVerifyTrust(IntPtr.Zero, ref action, dataPointer);
            WinTrustData verified = (WinTrustData)Marshal.PtrToStructure(dataPointer, typeof(WinTrustData));
            if (verified.hWVTStateData != IntPtr.Zero)
            {
                verified.dwStateAction = 2;
                Marshal.StructureToPtr(verified, dataPointer, true);
                WinVerifyTrust(IntPtr.Zero, ref action, dataPointer);
            }
            return result;
        }
        finally
        {
            if (dataPointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(dataPointer);
            }
            Marshal.DestroyStructure(fileInfoPointer, typeof(WinTrustFileInfo));
            Marshal.FreeHGlobal(fileInfoPointer);
        }
    }
}
'@
        try
        {
            Add-Type -TypeDefinition $trustType -Language CSharp -ErrorAction Stop
        }
        catch
        {
            Fail-Verification ("Authenticode verification setup failed: {0}" -f $_.Exception.Message)
        }
    }

    $result = [uint32][CodeWindowTabsReleaseTrust]::Verify($Path)
    if ($result -eq 0)
    {
        $status = 'Valid'
    }
    elseif ($result -eq [uint32]2148204800)
    {
        $status = 'NotSigned'
    }
    else
    {
        $status = 'Invalid(0x{0:X8})' -f $result
    }
    if ($Mode -ceq 'unsigned')
    {
        if ($status -cne 'NotSigned')
        {
            Fail-Verification ("Unexpected Authenticode state: {0} is {1}; unsigned mode requires NotSigned." -f $Path, $status)
        }
    }
    elseif ($Mode -ceq 'signed')
    {
        if ($status -cne 'Valid')
        {
            Fail-Verification ("Unexpected Authenticode state: {0} is {1}; signed mode requires Valid." -f $Path, $status)
        }
    }
    else
    {
        Fail-Verification ("Unexpected Authenticode mode: {0}." -f $Mode)
    }
}

function Get-ZipEntryBytes
{
    param([Parameter(Mandatory = $true)][IO.Compression.ZipArchiveEntry] $Entry)

    if ($Entry.Length -gt 268435456)
    {
        Fail-Verification ("Prohibited ZIP content: entry {0} exceeds the 256 MiB release limit." -f $Entry.FullName)
    }

    $input = $Entry.Open()
    $memory = New-Object IO.MemoryStream
    try
    {
        $input.CopyTo($memory)
        return $memory.ToArray()
    }
    finally
    {
        $memory.Dispose()
        $input.Dispose()
    }
}

function Assert-SafeContent
{
    param(
        [Parameter(Mandatory = $true)][string] $Name,
        [Parameter(Mandatory = $true)][byte[]] $Bytes
    )

    $texts = @(
        [Text.Encoding]::ASCII.GetString($Bytes),
        [Text.Encoding]::UTF8.GetString($Bytes),
        [Text.Encoding]::Unicode.GetString($Bytes),
        [Text.Encoding]::BigEndianUnicode.GetString($Bytes)
    )

    $patterns = @(
        [pscustomobject]@{ Label = 'private key material'; Pattern = '-----BEGIN (?:[A-Z ]+)?PRIVATE KEY-----' },
        [pscustomobject]@{ Label = 'AWS access key'; Pattern = '\b(?:AKIA|ASIA)[0-9A-Z]{16}\b' },
        [pscustomobject]@{ Label = 'GitHub token'; Pattern = '\b(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})\b' },
        [pscustomobject]@{ Label = 'JWT credential'; Pattern = '\beyJ[A-Za-z0-9_-]{5,}\.eyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\b' },
        [pscustomobject]@{ Label = 'credential-bearing URL'; Pattern = '(?i)(?:postgres(?:ql)?|mysql|mongodb(?:\+srv)?|redis)://[^:@/\s]+:[^@/\s]+@' },
        [pscustomobject]@{ Label = 'credential assignment'; Pattern = '(?im)\b[A-Z][A-Z0-9_]*(?:KEY|TOKEN|SECRET|PASSWORD|PWD)\s*[:=]\s*["'']?[A-Za-z0-9_./+=:@-]{8,}' },
        [pscustomobject]@{ Label = 'email address'; Pattern = '(?i)\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b' },
        [pscustomobject]@{ Label = 'private Windows user path'; Pattern = '(?i)\b[A-Z]:\\Users\\(?!Public\\|Default\\)[^\\\s]+\\' }
    )

    foreach ($pattern in $patterns)
    {
        foreach ($text in $texts)
        {
            if ([regex]::IsMatch($text, $pattern.Pattern))
            {
                Fail-Verification ("Prohibited package content: {0} matched the {1} pattern." -f $Name, $pattern.Label)
            }
        }
    }
}

try
{
    if ($signatureMode -ne 'unsigned' -and $signatureMode -ne 'signed')
    {
        Fail-Verification ("Unsupported signature mode {0}." -f $signatureMode)
    }
    if ($verificationMode -ne 'strict' -and $verificationMode -ne 'local')
    {
        Fail-Verification ("Unsupported verification mode {0}." -f $verificationMode)
    }
    if ($verificationMode -ceq 'local' -and [Environment]::GetEnvironmentVariable('GITHUB_ACTIONS') -ieq 'true')
    {
        Fail-Verification 'Local verification mode is unavailable in GitHub Actions. Workflows must use strict release-candidate verification.'
    }
    if ($verificationMode -ceq 'strict')
    {
        Write-Check ("Mode: strict release-candidate verification ({0} candidate policy; signing choice is not yet publication approval)." -f $signatureMode)
    }
    else
    {
        Write-Check ("Mode: LOCAL evidence only ({0}); this result is not a release candidate and is not publishable." -f $signatureMode)
    }

    $buildScript = Join-Path $root 'build.cmd'
    $testScript = Join-Path $root 'test.cmd'
    $programPath = Join-Path $root 'src\Program.cs'
    $manifestPath = Join-Path $root 'src\app.manifest'
    $licensePath = Join-Path $root 'LICENSE'
    $readmePath = Join-Path $root 'README.md'
    $guidePath = Join-Path $root 'docs\user-guide.md'
    Require-File $buildScript 'build.cmd'
    Require-File $testScript 'test.cmd'
    Require-File $programPath 'src\Program.cs'
    Require-File $manifestPath 'src\app.manifest'
    Require-File $licensePath 'LICENSE'
    Require-File $readmePath 'README.md'
    Require-File $guidePath 'docs\user-guide.md'

    $programText = [IO.File]::ReadAllText($programPath)
    $sourceManifestText = [IO.File]::ReadAllText($manifestPath)
    $assemblyVersion = Get-OnlyMatch $programText '\[assembly:\s*AssemblyVersion\("([^"]+)"\)\]' 'AssemblyVersion'
    $assemblyFileVersion = Get-OnlyMatch $programText '\[assembly:\s*AssemblyFileVersion\("([^"]+)"\)\]' 'AssemblyFileVersion'
    $informationalVersion = Get-OnlyMatch $programText '\[assembly:\s*AssemblyInformationalVersion\("([^"]+)"\)\]' 'AssemblyInformationalVersion'
    $manifestVersion = Get-OnlyMatch $sourceManifestText '<assemblyIdentity\b[^>]*\bversion="([^"]+)"[^>]*>' 'manifest assembly identity version'

    if ($informationalVersion -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$')
    {
        Fail-Verification ("Version mismatch: AssemblyInformationalVersion {0} is not a release x.y.z version." -f $informationalVersion)
    }
    $expectedFileVersion = $informationalVersion + '.0'
    if ($assemblyVersion -cne $expectedFileVersion -or $assemblyFileVersion -cne $expectedFileVersion -or $manifestVersion -cne $expectedFileVersion)
    {
        Fail-Verification ("Version mismatch: informational {0}; AssemblyVersion {1}; AssemblyFileVersion {2}; manifest {3}." -f $informationalVersion, $assemblyVersion, $assemblyFileVersion, $manifestVersion)
    }
    Write-Check ("Source version agreement: {0} ({1})." -f $informationalVersion, $expectedFileVersion)

    $expectedTag = 'v' + $informationalVersion
    $releaseNotesPath = Join-Path $root ('docs\release-notes\' + $expectedTag + '.md')
    Require-File $releaseNotesPath ("release notes named for {0}" -f $expectedTag)
    $candidateCommit = $null

    if ($verificationMode -ceq 'strict')
    {
        $git = Get-Command git.exe -ErrorAction SilentlyContinue
        if (-not $git)
        {
            Fail-Verification 'Strict release-candidate verification requires git.exe.'
        }

        & git.exe -C $root rev-parse --is-inside-work-tree *> $null
        if ($LASTEXITCODE -ne 0)
        {
            Fail-Verification 'Strict release-candidate verification requires a Git checkout.'
        }

        $headOutput = @(& git.exe -C $root rev-parse --verify 'HEAD^{commit}')
        if ($LASTEXITCODE -ne 0 -or $headOutput.Count -ne 1 -or [string]::IsNullOrWhiteSpace($headOutput[0]))
        {
            Fail-Verification 'Candidate commit check failed: git could not resolve HEAD to one commit.'
        }
        $candidateCommit = $headOutput[0].Trim()

        $tagRef = 'refs/tags/' + $expectedTag
        $tagSpec = $tagRef + '^{commit}'
        $tagCommitOutput = @(& git.exe -C $root rev-parse --verify $tagSpec 2>$null)
        if ($LASTEXITCODE -ne 0 -or $tagCommitOutput.Count -ne 1 -or [string]::IsNullOrWhiteSpace($tagCommitOutput[0]))
        {
            Fail-Verification ("Candidate tag check failed: HEAD is {0}, but exact tag {1} does not exist at the candidate commit." -f $candidateCommit, $expectedTag)
        }
        $tagCommit = $tagCommitOutput[0].Trim()
        if ($tagCommit -cne $candidateCommit)
        {
            Fail-Verification ("Candidate tag mismatch: {0} points to {1}, but HEAD is candidate commit {2}." -f $expectedTag, $tagCommit, $candidateCommit)
        }

        $releaseTagsAtHead = @(
            & git.exe -C $root tag --points-at $candidateCommit |
                ForEach-Object { $_.Trim() } |
                Where-Object { $_ -match '^v[0-9]+\.[0-9]+\.[0-9]+$' }
        )
        if ($LASTEXITCODE -ne 0)
        {
            Fail-Verification 'Candidate tag check failed: git could not enumerate release tags at HEAD.'
        }
        if ($releaseTagsAtHead.Count -ne 1 -or $releaseTagsAtHead[0] -cne $expectedTag)
        {
            Fail-Verification ("Candidate tag mismatch: HEAD {0} has release tags [{1}]; required exactly [{2}]." -f $candidateCommit, ($releaseTagsAtHead -join ', '), $expectedTag)
        }

        $githubRefType = [Environment]::GetEnvironmentVariable('GITHUB_REF_TYPE')
        $githubRefName = [Environment]::GetEnvironmentVariable('GITHUB_REF_NAME')
        $githubRef = [Environment]::GetEnvironmentVariable('GITHUB_REF')
        $githubSha = [Environment]::GetEnvironmentVariable('GITHUB_SHA')
        $githubActions = [Environment]::GetEnvironmentVariable('GITHUB_ACTIONS')
        $githubEvent = [Environment]::GetEnvironmentVariable('GITHUB_EVENT_NAME')
        $releaseTag = [Environment]::GetEnvironmentVariable('RELEASE_TAG')
        $hasGitHubRefContext = -not (
            [string]::IsNullOrWhiteSpace($githubRefType) -and
            [string]::IsNullOrWhiteSpace($githubRefName) -and
            [string]::IsNullOrWhiteSpace($githubRef) -and
            [string]::IsNullOrWhiteSpace($githubSha)
        )
        if ($githubActions -ieq 'true' -and $githubEvent -ceq 'workflow_dispatch')
        {
            if ($releaseTag -cne $expectedTag)
            {
                Fail-Verification ("Manual GitHub candidate requires RELEASE_TAG {0}; received [{1}]." -f $expectedTag, $releaseTag)
            }
            Write-Check ("Manual GitHub candidate selected exact RELEASE_TAG {0} at tagged HEAD {1}." -f $expectedTag, $candidateCommit)
        }
        elseif ($githubActions -ieq 'true' -and -not $hasGitHubRefContext)
        {
            Fail-Verification 'GitHub Actions candidate context is missing GITHUB_REF_TYPE, GITHUB_REF_NAME, GITHUB_REF, and GITHUB_SHA.'
        }
        elseif ($githubActions -ieq 'true' -or $hasGitHubRefContext)
        {
            if ($githubRefType -cne 'tag' -or $githubRefName -cne $expectedTag -or $githubRef -cne $tagRef)
            {
                Fail-Verification ("GitHub ref mismatch: ref type [{0}], name [{1}], and ref [{2}] must identify exact tag {3}." -f $githubRefType, $githubRefName, $githubRef, $expectedTag)
            }
            if ([string]::IsNullOrWhiteSpace($githubSha) -or $githubSha.Trim() -cne $candidateCommit)
            {
                Fail-Verification ("GitHub candidate commit mismatch: GITHUB_SHA [{0}] must equal tagged HEAD commit {1}." -f $githubSha, $candidateCommit)
            }
        }

        $sourceStatus = @(& git.exe -C $root status --porcelain=v1 --untracked-files=all)
        if ($LASTEXITCODE -ne 0)
        {
            Fail-Verification 'Candidate commit check failed: git status could not determine checkout cleanliness.'
        }
        if ($sourceStatus.Count -ne 0)
        {
            Fail-Verification ("Candidate commit is not clean; strict verification cannot attest worktree-only content. Changes: {0}" -f ($sourceStatus -join '; '))
        }
        Write-Check ("Strict candidate agreement: HEAD and exact tag {0} point to clean commit {1}." -f $expectedTag, $candidateCommit)
    }
    else
    {
        Write-Check ("Local tag check is intentionally not a release gate. Exact candidate tag evidence is still required for publication.")
    }

    $artifactRoot = Join-Path $root 'artifacts'
    if (-not [IO.Directory]::Exists($artifactRoot))
    {
        [IO.Directory]::CreateDirectory($artifactRoot) | Out-Null
    }
    $workRoot = Join-Path $artifactRoot ('.verify-release-' + [Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($workRoot) | Out-Null

    Copy-Item -LiteralPath $buildScript -Destination $workRoot -Force
    Copy-Item -LiteralPath $testScript -Destination $workRoot -Force
    Copy-Item -LiteralPath (Join-Path $root 'src') -Destination $workRoot -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $root 'tests') -Destination $workRoot -Recurse -Force

    $cleanBuildScript = Join-Path $workRoot 'build.cmd'
    $cleanTestScript = Join-Path $workRoot 'test.cmd'
    $cleanOutputRoot = Join-Path $workRoot 'artifacts'
    $cleanExecutable = Join-Path $cleanOutputRoot 'CodeWindowTabs.exe'

    if ([IO.Directory]::Exists($cleanOutputRoot))
    {
        Remove-Item -LiteralPath $cleanOutputRoot -Recurse -Force
    }
    Invoke-CommandScript $cleanBuildScript 'clean build 1 (build.cmd)'
    $buildHash1 = Get-Sha256 $cleanExecutable
    $canonicalBuildHash1 = Get-CanonicalPeHash $cleanExecutable
    Assert-PeVersion $cleanExecutable $expectedFileVersion $informationalVersion

    Remove-Item -LiteralPath $cleanOutputRoot -Recurse -Force
    Invoke-CommandScript $cleanBuildScript 'clean build 2 (build.cmd)'
    $buildHash2 = Get-Sha256 $cleanExecutable
    $canonicalBuildHash2 = Get-CanonicalPeHash $cleanExecutable
    Assert-PeVersion $cleanExecutable $expectedFileVersion $informationalVersion
    if ($buildHash1 -cne $buildHash2 -or $canonicalBuildHash1 -cne $canonicalBuildHash2)
    {
        Fail-Verification ("Deterministic build mismatch: clean output 1 was {0}, clean output 2 was {1}." -f $buildHash1, $buildHash2)
    }
    Write-Check ("Deterministic clean builds: {0}." -f $buildHash2)

    Invoke-CommandScript $cleanTestScript 'test.cmd'
    $testTemporary1 = Join-Path $cleanOutputRoot 'CodeWindowTabs.Tests.build.exe'
    $testTemporary2 = Join-Path $cleanOutputRoot 'CodeWindowTabs.FeatureTests.build.exe'
    if ([IO.File]::Exists($testTemporary1) -or [IO.File]::Exists($testTemporary2))
    {
        Fail-Verification 'test.cmd left a temporary test executable behind.'
    }
    Write-Check 'Native-window tests passed and temporary executables were removed.'

    $distRoot = Join-Path $root 'dist'
    $distExecutable = Join-Path $distRoot 'CodeWindowTabs.exe'
    $distManifest = Join-Path $distRoot 'SHA256SUMS.txt'
    Assert-Manifest $distManifest @('CodeWindowTabs.exe') $distRoot
    Assert-PeVersion $distExecutable $expectedFileVersion $informationalVersion
    Assert-SignatureState $distExecutable $signatureMode
    $distHash = Get-Sha256 $distExecutable
    $distPayloadHash = Get-CanonicalPeHash $distExecutable
    if (($signatureMode -ceq 'unsigned' -and $distHash -cne $buildHash2) -or $distPayloadHash -cne $canonicalBuildHash2)
    {
        Fail-Verification ("Stale reviewed executable: dist\CodeWindowTabs.exe raw SHA-256 is {0}, canonical PE payload is {1}, clean build payload is {2}." -f $distHash, $distPayloadHash, $canonicalBuildHash2)
    }
    Write-Check ("Reviewed dist executable: version {0}, SHA-256 {1}, Authenticode {2}." -f $informationalVersion, $distHash, $signatureMode)

    $releaseRoot = Join-Path $artifactRoot 'release'
    if (-not [IO.Directory]::Exists($releaseRoot))
    {
        Fail-Verification ("Missing release package directory: {0}. Run the release packaging command, then retry this gate." -f $releaseRoot)
    }

    $archiveName = 'CodeWindowTabs-v{0}-windows.zip' -f $informationalVersion
    $releaseNames = @('CodeWindowTabs.exe', $archiveName, 'SHA256SUMS.txt')
    $releaseItems = @(Get-ChildItem -LiteralPath $releaseRoot -Force)
    foreach ($item in $releaseItems)
    {
        if ($item.PSIsContainer)
        {
            Fail-Verification ("Unexpected package content: directory {0} is not allowed in artifacts\release." -f $item.Name)
        }
    }
    $releaseItemNames = @($releaseItems | ForEach-Object { $_.Name })
    foreach ($expectedName in $releaseNames)
    {
        if (@($releaseItemNames | Where-Object { $_ -ceq $expectedName }).Count -ne 1)
        {
            Fail-Verification ("Missing package artifact: artifacts\release\{0}." -f $expectedName)
        }
    }
    foreach ($actualName in $releaseItemNames)
    {
        if (@($releaseNames | Where-Object { $_ -ceq $actualName }).Count -ne 1)
        {
            Fail-Verification ("Unexpected package content: artifacts\release\{0}." -f $actualName)
        }
    }
    if ($releaseItemNames.Count -ne $releaseNames.Count)
    {
        Fail-Verification 'Package allowlist failed: artifacts\release does not contain the exact three-file release set.'
    }
    Write-Check 'Release directory exact allowlist passed.'

    $releaseExecutable = Join-Path $releaseRoot 'CodeWindowTabs.exe'
    $releaseArchive = Join-Path $releaseRoot $archiveName
    $releaseManifest = Join-Path $releaseRoot 'SHA256SUMS.txt'
    Assert-Manifest $releaseManifest @('CodeWindowTabs.exe', $archiveName) $releaseRoot
    $releaseHash = Get-Sha256 $releaseExecutable
    $archiveHash = Get-Sha256 $releaseArchive
    if ($releaseHash -cne $distHash)
    {
        Fail-Verification ("Stale package executable: staged {0} does not match reviewed dist {1}." -f $releaseHash, $distHash)
    }
    $releasePayloadHash = Get-CanonicalPeHash $releaseExecutable
    if (($signatureMode -ceq 'unsigned' -and $releaseHash -cne $buildHash2) -or $releasePayloadHash -cne $canonicalBuildHash2)
    {
        Fail-Verification ("Stale package executable: staged raw SHA-256 is {0}, canonical PE payload is {1}, clean build payload is {2}." -f $releaseHash, $releasePayloadHash, $canonicalBuildHash2)
    }
    Assert-PeVersion $releaseExecutable $expectedFileVersion $informationalVersion
    Assert-SignatureState $releaseExecutable $signatureMode
    Write-Check ("Release hashes passed: executable {0}; archive {1}." -f $releaseHash, $archiveHash)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $expectedZipNames = @('CodeWindowTabs.exe', 'LICENSE', 'README.md', 'docs/user-guide.md')
    $archive = $null
    $entryBytes = @{}
    try
    {
        try
        {
            $archive = [IO.Compression.ZipFile]::OpenRead($releaseArchive)
        }
        catch
        {
            Fail-Verification ("Invalid ZIP artifact {0}: {1}" -f $releaseArchive, $_.Exception.Message)
        }

        $entryNames = @($archive.Entries | ForEach-Object { $_.FullName })
        if ($entryNames.Count -ne $expectedZipNames.Count)
        {
            Fail-Verification ("ZIP allowlist failed: found {0} entries, expected exactly {1}." -f $entryNames.Count, $expectedZipNames.Count)
        }
        foreach ($expectedZipName in $expectedZipNames)
        {
            $matches = @($archive.Entries | Where-Object { $_.FullName -ceq $expectedZipName })
            if ($matches.Count -ne 1)
            {
                Fail-Verification ("ZIP allowlist failed: expected exactly one entry named {0}." -f $expectedZipName)
            }
            if ($matches[0].FullName.EndsWith('/'))
            {
                Fail-Verification ("Prohibited ZIP content: directory entry {0} is not allowed." -f $expectedZipName)
            }
        }
        foreach ($entry in $archive.Entries)
        {
            if (@($expectedZipNames | Where-Object { $_ -ceq $entry.FullName }).Count -ne 1 -or $entry.FullName.IndexOf('\') -ge 0)
            {
                Fail-Verification ("Unexpected ZIP content: {0}." -f $entry.FullName)
            }
            $bytes = Get-ZipEntryBytes $entry
            $entryBytes[$entry.FullName] = $bytes
            Assert-SafeContent $entry.FullName $bytes
        }
    }
    finally
    {
        if ($archive)
        {
            $archive.Dispose()
        }
    }

    $sha = [Security.Cryptography.SHA256]::Create()
    try
    {
        $zipExecutableHash = [BitConverter]::ToString($sha.ComputeHash($entryBytes['CodeWindowTabs.exe'])).Replace('-', '')
        if ($zipExecutableHash -cne $releaseHash)
        {
            Fail-Verification ("ZIP executable mismatch: archived executable is {0}, staged executable is {1}." -f $zipExecutableHash, $releaseHash)
        }

        $supportComparisons = @(
            [pscustomobject]@{ ZipName = 'LICENSE'; SourcePath = $licensePath },
            [pscustomobject]@{ ZipName = 'README.md'; SourcePath = $readmePath },
            [pscustomobject]@{ ZipName = 'docs/user-guide.md'; SourcePath = $guidePath }
        )
        foreach ($comparison in $supportComparisons)
        {
            $expectedBytes = [IO.File]::ReadAllBytes($comparison.SourcePath)
            $expectedHash = [BitConverter]::ToString($sha.ComputeHash($expectedBytes)).Replace('-', '')
            $actualHash = [BitConverter]::ToString($sha.ComputeHash($entryBytes[$comparison.ZipName])).Replace('-', '')
            if ($actualHash -cne $expectedHash)
            {
                Fail-Verification ("Stale ZIP content: {0} does not match the reviewed repository file." -f $comparison.ZipName)
            }
        }
    }
    finally
    {
        $sha.Dispose()
    }

    $manifestBytes = [IO.File]::ReadAllBytes($releaseManifest)
    Assert-SafeContent 'artifacts/release/SHA256SUMS.txt' $manifestBytes
    Write-Check 'ZIP exact allowlist, archived bytes, and prohibited-content scan passed.'
    if ($verificationMode -ceq 'strict')
    {
        Write-Check ("STRICT release-candidate verification gate passed for tag {0} at commit {1}." -f $expectedTag, $candidateCommit)
    }
    else
    {
        Write-Check 'LOCAL verification evidence passed; this result is not publishable release-candidate evidence.'
    }
}
catch
{
    Write-Host ("VERIFY-RELEASE: ERROR: {0}" -f $_.Exception.Message)
    exit 1
}
finally
{
    if ($workRoot -and [IO.Directory]::Exists($workRoot))
    {
        Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
