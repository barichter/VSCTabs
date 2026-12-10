# VSCTabs

> **Visual asset gate:** no real, live-validated software capture is included yet.
> The linked artwork is an original concept illustration, not a screenshot, and
> does not satisfy the representative-capture publication requirement.

![Original concept illustration with synthetic project tabs; not a software screenshot](https://raw.githubusercontent.com/barichter/VSCTabs/main/docs/assets/product-overview.svg)

VSCTabs is a portable Windows 11 utility that gives separate Visual
Studio Code project windows one shared tab strip. Click a tab to bring one
project's editor, Explorer, terminal, and chat window to the foreground while
the other managed windows remain open and minimized.

There is no installer, package restore, elevation, telemetry, or network access.
The application is dependency-free, uses the Windows-provided .NET Framework
4.x runtime, and never runs inside or modifies Visual Studio Code.

The download instructions below target the frozen `v0.2.10` package. The current
source may contain unreleased behavior, including tray and optional Windows
startup controls, that is not in that binary. Download release assets only from
the repository's versioned release page; if that page or its files are not
available, do not substitute similarly named third-party files. Build the
current source to exercise unreleased changes.

## Download, verify, and run

Download both files from the same versioned release into one folder:

- [CodeWindowTabs-v0.2.10-windows.zip](https://github.com/barichter/VSCTabs/releases/download/v0.2.10/CodeWindowTabs-v0.2.10-windows.zip)
- [SHA256SUMS.txt](https://github.com/barichter/VSCTabs/releases/download/v0.2.10/SHA256SUMS.txt)

The ZIP contains:

```text
CodeWindowTabs.exe
LICENSE
README.md
docs/user-guide.md
```

In PowerShell, verify the ZIP against the matching manifest entry:

```powershell
$asset = 'CodeWindowTabs-v0.2.10-windows.zip'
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
Expand-Archive -LiteralPath .\CodeWindowTabs-v0.2.10-windows.zip `
  -DestinationPath .\CodeWindowTabs-v0.2.10
& .\CodeWindowTabs-v0.2.10\CodeWindowTabs.exe
```

The `v0.2.10` executable is **unsigned**, so Windows may report an unknown
publisher. A checksum confirms that downloaded bytes match the attached
manifest; it does **not** prove publisher identity. Obtain both files from the
same trusted [v0.2.10 release page](https://github.com/barichter/VSCTabs/releases/tag/v0.2.10),
stop on a mismatch, and do not download a similarly named ZIP from a third party.
If you cannot trust the download source, build from reviewed source instead.

See the [user guide](docs/user-guide.md) for controls and recovery steps.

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

That executable reflects the current checkout, not necessarily the frozen
`v0.2.10` release. Its tray menu can keep the tab strip hidden, and the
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

The strip follows the active VS Code window in physical screen coordinates. When
the group crosses monitors, VSCTabs remeasures its row, typography, margins, and
drag tolerance for the target display without recreating surviving project tabs.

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
- Custom VS Code executable selections are stored only under the current user's
  `HKCU\Software\VSCTabs` registry key.
- Existing custom executable and startup settings from the legacy app name are
  read for compatibility. The next successful settings change writes the
  `VSCTabs` name and removes the legacy setting where applicable.
- Current source builds can optionally store the quoted VSCTabs
  executable plus `--tray` in the current user's Windows Run key. The setting is
  off by default, is independent of **Show tray icon**, and is not present in the
  frozen `v0.2.10` release. The checked startup state represents the exact
  current executable command with `--tray`; stale or tray-less commands are not
  treated as enabled.
- VS Code processes remain independent if VSCTabs exits. A normal exit
  attempts to restore each managed window's original position and state.

These boundaries apply to the reviewed `v0.2.10` source and build. The
unsigned-binary warning above remains a separate trust decision.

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
- [v0.2.10 release notes](https://github.com/barichter/VSCTabs/blob/main/docs/release-notes/v0.2.10.md)

For suspected vulnerabilities, **do not open a public issue or send sensitive
details to any project channel**. Private vulnerability reporting has not yet
been enabled and verified for this repository. Follow the
[security policy and reporting status](https://github.com/barichter/VSCTabs/blob/main/SECURITY.md)
and wait for an explicitly verified private channel.

## Contributing

See [CONTRIBUTING.md](https://github.com/barichter/VSCTabs/blob/main/CONTRIBUTING.md).
Maintainers should use the
[release process and checklist](https://github.com/barichter/VSCTabs/blob/main/docs/maintainers/release-process.md); it keeps
signing, package verification, and local GitHub metadata copy out of the user
flow.

## License

[MIT License](LICENSE).
