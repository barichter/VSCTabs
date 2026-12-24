# VSCTabs

> **Visual asset gate:** the real capture below passed independent privacy,
> product, and live VS Code Stable comparison.

![Real VSCTabs 0.2.11 capture with synthetic Demo Web, Demo API, and Demo Docs tabs](https://raw.githubusercontent.com/barichter/VSCTabs/main/docs/assets/code-window-tabs-live.png)

VSCTabs is a portable Windows 11 utility that gives separate Visual
Studio Code project windows one shared tab strip. Click a tab to bring one
project's editor, Explorer, terminal, and chat window to the foreground while
the other managed windows remain open and minimized.

There is no installer, package restore, elevation, telemetry, or network access.
The application is dependency-free, uses the Windows-provided .NET Framework
4.x runtime, and never runs inside or modifies Visual Studio Code.

The current published release is [`v0.2.11`](https://github.com/barichter/VSCTabs/releases/tag/v0.2.11).
Download its official Windows ZIP below, or build from reviewed source.
Do not substitute similarly named third-party files.

## Download availability

Open the [VSCTabs 0.2.11 release](https://github.com/barichter/VSCTabs/releases/tag/v0.2.11).
The Windows ZIP and checksum manifest are available there. If you prefer
not to run a downloaded executable, see [Build from source](#build-from-source)
below.

Download both files from the same release into one folder:

- `VSCTabs-v0.2.11-windows.zip`
- `SHA256SUMS.txt`

The ZIP contains:

```text
VSCTabs.exe
LICENSE
README.md
docs/user-guide.md
```

In PowerShell, verify the ZIP against the matching manifest entry:

```powershell
$asset = 'VSCTabs-v0.2.11-windows.zip'
$entry = Get-Content .\SHA256SUMS.txt |
  Where-Object { $_ -match ('\s+' + [regex]::Escape($asset) + '$') } |
  Select-Object -First 1
if (-not $entry) { throw "No checksum entry for $asset." }
$expected = ($entry -split '\s+', 2)[0]
$actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $asset).Hash
if ($expected -ne $actual) { throw 'SHA-256 mismatch. Do not extract or run this ZIP.' }
"SHA-256 verified: $actual"
```

If the command completes and the hashes match, extract and launch:

```powershell
Expand-Archive -LiteralPath .\VSCTabs-v0.2.11-windows.zip `
  -DestinationPath .\VSCTabs-v0.2.11
& .\VSCTabs-v0.2.11\VSCTabs.exe
```

The `v0.2.11` executable is **unsigned**, so Windows may report an
unknown publisher. A checksum confirms that downloaded bytes match the attached
manifest; it does **not** prove publisher identity. Obtain both files from the
same trusted GitHub release, stop on a mismatch, and do not download a similarly
named ZIP from a third party.
If you cannot trust the download source, build from reviewed source instead.

See the [current online user guide](https://github.com/barichter/VSCTabs/blob/main/docs/user-guide.md)
for controls and recovery steps. The guide packaged in the original `v0.2.11`
ZIP contains older download instructions; use the `v0.2.11` filenames above.

## Product capture evidence

- Capture: `docs/assets/code-window-tabs-live.png`, 1267 by 640 PNG.
- Captured 2026-12-18 by Copilot from the exact `0.2.11` candidate at commit
  `6db4c21688241de710822d41b53c09560b298771`.
- Candidate executable SHA-256:
  `A7D28E11787F3E86FF2762758FB023919A71A85F9A99A7107FA856FC1BC55F26`.
- Capture SHA-256:
  `269FBA15154EDC32CD4F6D334B3B055B84E998CB804A5C1A077592CFD4F3830C`.
- Windows 11 Pro Insider Preview build 26220; Visual Studio Code Stable
  `1.151.0`; capture monitor 1920 by 1200 at 96 DPI (100%).
- Scenario: Demo Web selected in a real VS Code Stable window, with synthetic
  Demo API and Demo Docs tabs. The crop excludes taskbar, desktop, account UI,
  private paths, and real project labels.
- Independent review: **APPROVE** for the saved file and live VS Code Stable
  comparison. Demo Web selection, synthetic text, dark editor, and Demo API/Docs
  tab order matched; no Insiders behavior is claimed.

## Build from source

Use a Windows 11 desktop with Git and the .NET Framework 4.x C# compiler
(`csc.exe`) installed. Then run:

```cmd
git clone https://github.com/barichter/VSCTabs.git
cd VSCTabs
build.cmd
test.cmd
```

`build.cmd` writes `artifacts\VSCTabs.exe`; no NuGet restore or package
download is used. `test.cmd` exercises disposable native windows and interaction
helpers. It must run in an interactive Windows desktop session and is not a
substitute for live Visual Studio Code validation.

Launch the source build with:

```cmd
artifacts\VSCTabs.exe
```

That executable reflects the current checkout, not the frozen `v0.2.10` tag.
Its tray menu can keep the tab strip hidden, and the
**Start with Windows (in tray)** setting is an opt-in current-user startup entry.

## Basic use

1. Open project folders in separate Visual Studio Code or Visual Studio Code
   Insiders windows.
2. Start `VSCTabs.exe` before or after opening those windows.
3. Select a tab to switch projects, drag a visible tab to reorder it, and use the
   dotted grip or blank strip to move the group.
4. Right-click a tab to release one project. Use the three-dot menu for group
   actions, built-in Help, and **Release all windows**.
5. Tray access is off by default. To enable it, open the three-dot menu, choose
   **Settings**, and turn on **Show tray icon**.
   **Show tab strip** is on by default for normal launches.
6. To launch at your next Windows sign-in after sign-out or reboot, choose
   **Start with Windows** from the three-dot menu. Tray access is not required.

The strip follows the active VS Code window in physical screen coordinates. When
the group crosses monitors, VSCTabs remeasures its row, typography, margins, and
drag tolerance for the target display without recreating surviving project tabs.
Normal windows can straddle adjacent monitors without snapping to either one.

The tray icon is optional because not every user wants another notification-area
resident. When enabled, it gives you a restore point for a hidden tab strip.
Hiding the strip clears its screen space and visual distraction without exiting
VSCTabs, releasing windows, or stopping discovery and group tracking.
With tray access enabled, **Release all windows** restores every managed window
and hides the strip while VSCTabs stays in the tray. To quit, right-click the tray
icon and choose **Exit and release all windows**.

A normal second VSCTabs launch asks the existing instance to show its tab strip
instead of opening another process. The internal `--tray` startup invocation is
silent: if VSCTabs is already running, it leaves the current visibility and group
state unchanged.

## Privacy, privileges, and trust boundary

- The utility runs as the current Windows user and requests no elevation.
- It makes no network requests and collects no telemetry.
- It reads Windows process and top-level window state in memory so it can find
  and group eligible VS Code windows. It does not transmit project names,
  window contents, or file contents.
- It does not inject into VS Code, modify VS Code settings, or alter project
  files.
- Custom VS Code executable paths and their SHA-256 identities are stored only
  under the current user's `HKCU\Software\VSCTabs` registry key. VSCTabs verifies
  a custom file immediately before launch; replaced files and old path-only
  settings require an explicit reselection. Custom executables on UNC/network or
  reparse-mediated paths, and files or path components writable by
  unprivileged accounts, are rejected before launch. Detected Stable and
  Insiders executables are not custom identity-bound.
- Existing custom executable and startup settings from the legacy app name are
  read for compatibility. The next successful settings change writes the
  `VSCTabs` name and removes the legacy setting where applicable.
- Current source builds can optionally store the quoted VSCTabs
  executable plus `--tray` in the current user's Windows Run key. The setting is
  off by default, is independent of **Show tray icon**, and is not present in the
  frozen `v0.2.10` release. The checked startup state represents the exact
  current executable command with `--tray`, or its explicitly approved
  hash-verifying launcher; stale and invalid Run values remain visibly distinct
  and can be removed directly without first replacing them.
  Signed copies in protected fixed-local paths can enable startup directly.
  Unsigned or user-writable copies on fixed local, non-reparse paths can opt in
  with explicit approval; Windows PowerShell verifies the exact SHA-256 before
  launch and refuses changed copies. A brief executable-sharing lock is retried;
  a persistent lock or unreadable file is reported without launching. Reapprove
  only a trusted copy after a deliberate change, not to clear a temporary lock.
  Opening VSCTabs normally upgrades an older approved verifier in place when the
  executable hash still matches; no new approval is needed.
- VS Code processes remain independent if VSCTabs exits. A normal exit
  attempts to restore each managed window's original position and state.

These boundaries describe the current source; the historical `v0.2.10` tag is
frozen. The unsigned-binary warning above remains a separate trust decision.

## Requirements and limits

VSCTabs is a pre-1.0, best-effort Windows utility.

- Designed for an interactive Windows 11 desktop with Visual Studio Code or
  Visual Studio Code Insiders.
- Manages eligible current-user, top-level VS Code windows on the visible
  desktop; it does not manage other users, remote sessions, or other
  applications.
- Focus, Snap, z-order, DPI scaling, multi-monitor placement, and taskbar
  restoration ultimately depend on Windows and VS Code.
- Reordering is supported for visible tabs; tabs in the overflow dropdown are
  not draggable.
- Custom launch executables must be accessible Windows `.exe` files. Incompatible
  top-level window implementations may not be discovered.

Live mixed-DPI, multi-monitor, Snap, shutdown/logoff, unresponsive-window, and
other desktop scenarios may remain configuration-dependent. The automated
tests do not prove every live integration case.

## Help, support, and security

- [User guide and troubleshooting](docs/user-guide.md)
- [Support scope](https://github.com/barichter/VSCTabs/blob/main/SUPPORT.md)
- [Security policy and reporting status](https://github.com/barichter/VSCTabs/blob/main/SECURITY.md)
- [v0.2.11 release notes and downloads](https://github.com/barichter/VSCTabs/releases/tag/v0.2.11)
- [Historical v0.2.10 release notes](https://github.com/barichter/VSCTabs/blob/main/docs/release-notes/v0.2.10.md)

For suspected vulnerabilities, **do not open a public issue or send sensitive
details to any other channel**. Use GitHub's
[private vulnerability report](https://github.com/barichter/VSCTabs/security/advisories/new);
GitHub sign-in is required. See the
[security policy](https://github.com/barichter/VSCTabs/blob/main/SECURITY.md)
for safe details to include.

## Contributing

See [CONTRIBUTING.md](https://github.com/barichter/VSCTabs/blob/main/CONTRIBUTING.md).
Maintainers should use the
[release process and checklist](https://github.com/barichter/VSCTabs/blob/main/docs/maintainers/release-process.md); it keeps
signing, package verification, and local GitHub metadata copy out of the user
flow.

## License

[MIT License](LICENSE).
