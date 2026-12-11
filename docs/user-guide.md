# VSCTabs User Guide

VSCTabs gives open Visual Studio Code project windows one shared tab
strip. Each tab represents a live VS Code window, so selecting it brings that
project's editor, Explorer, terminal, and chat into view without merging or
changing the project.

This guide documents the current source. The download section below targets the
frozen `v0.2.10` package, which predates the tray and optional Windows startup
controls documented here. Build the current source to exercise those unreleased
changes. If a versioned release and its download links are unavailable, do not
substitute unverified third-party files; build from reviewed source as described
in [README.md](../README.md).

## Before you start

- Use an interactive Windows 11 desktop.
- Open project folders in separate Visual Studio Code or Visual Studio Code
  Insiders windows.
- You can start VSCTabs before or after opening VS Code.

Eligible windows normally appear in the strip within about one second.

## Download, verify, and start

From the versioned release page, download
[CodeWindowTabs-v0.2.10-windows.zip](https://github.com/barichter/VSCTabs/releases/download/v0.2.10/CodeWindowTabs-v0.2.10-windows.zip)
and
[SHA256SUMS.txt](https://github.com/barichter/VSCTabs/releases/download/v0.2.10/SHA256SUMS.txt)
from the same release. Place them in one folder, then verify the ZIP in
PowerShell:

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

Stop if the command reports an error or the hash does not match. Obtain a fresh
copy of both files from the trusted release page. If verification succeeds:

```powershell
Expand-Archive -LiteralPath .\CodeWindowTabs-v0.2.10-windows.zip `
  -DestinationPath .\CodeWindowTabs-v0.2.10
& .\CodeWindowTabs-v0.2.10\CodeWindowTabs.exe
```

The release executable is currently unsigned. Windows may therefore warn that
the publisher is unknown. A matching checksum proves byte identity with the
release manifest, not publisher identity. Build the source if the origin of the
downloaded files is not acceptable.

## Common controls

| Task | How to do it |
| --- | --- |
| Select a project | Click its tab. |
| Reorder projects | Drag a visible tab until the blue insertion line appears. A short click still selects it. |
| Move the group | Drag the dotted grip, or drag blank space on the strip. |
| Resize the group | Resize the visible VS Code window. Other managed projects use that size when selected. |
| Maximize or restore | Double-click the dotted grip, or use the three-dot group menu. |
| Minimize a group | Minimize the visible VS Code window. Restore it from the Windows taskbar to bring the strip back. |
| Open another project | Click **+**, choose a VS Code edition, then select **New Window** or **Open Folder...**. |
| Release one project | Right-click its tab and choose **Release this window**. The window becomes independent. |
| Release all projects | Enable tray access, then choose **Release all windows** from the three-dot menu. The windows become independent and the strip disappears; VSCTabs stays in the tray. |
| Bring released projects back | Open the three-dot menu and choose **Include released windows again**. |
| Enable tray access | Open the three-dot menu, choose **Settings**, and turn on **Show tray icon**. The option is off on first launch. |
| Hide the strip | Right-click the tray icon and choose **Hide tab strip**. Managed windows remain grouped. |
| Show the strip | Double-click the tray icon, or choose **Show tab strip** from its menu. |
| Start at Windows sign-in | Choose **Start with Windows (in tray)** from the tray menu. The setting is opt-in and off by default. |
| Exit the utility | Right-click the tray icon and choose **Exit and release all windows**. |
| Open Help | Choose Help from the tray menu or **Help - user guide and troubleshooting** from the three-dot menu. The resizable built-in popup does not block tab switching. |

The three-dot button contains group actions. Right-clicking a tab contains actions
for that project.

When the active window moves between monitors, VSCTabs updates the strip to that
monitor's DPI and fits group geometry inside the current Windows working area.
An in-progress tab drag is canceled if DPI changes during the gesture so it
cannot commit an old order or retain stale mouse coordinates.

Help opens with **Close** focused. Press **Tab** to move between the guide and
**Close**. You can scroll, select, and copy guide text with the usual Windows
controls and **Ctrl+C**. Press **Enter** or **Escape** to close Help, even while
reading the guide. Opening Help again brings back the same window without
changing your selection or reading position.

## Tray operation and optional Windows startup

The notification-area icon is off on first launch. Open the three-dot menu,
choose **Settings**, and turn on **Show tray icon** to opt in.

Right-click the VSCTabs notification-area icon for a dedicated tray menu
with **Show tab strip**, **Hide tab strip**, **Start with Windows (in tray)**,
**Help**, and **Exit and release all windows**. The right-click tray menu
identifies the current VSCTabs version. Double-clicking the icon also restores
the strip.

Hiding is useful when you want the strip out of the way and prefer a cleaner,
uninterrupted VS Code view. It is not the same as exiting: managed group state is
retained, window discovery continues, and the timer keeps processing. The tray
icon is the route back to **Show tab strip**, so hiding is unavailable while the
icon is disabled. The strip stays hidden until you show it again.

Launching VSCTabs normally a second time does not start another copy. It asks the
existing instance to show the tab strip. The internal `--tray` command used by
Windows startup is deliberately different: it exits immediately when an instance
already owns the session and leaves that instance's visibility unchanged.

To make every managed window independent instead, choose **Release all windows**
from the three-dot menu. This restores the windows and hides the strip without
quitting VSCTabs or removing its tray icon. Released windows stay excluded from
discovery. To regroup them, show the strip from the tray, then choose
**Include released windows again**. Release-all is available only with tray
access enabled so the hidden strip always has a route back. To quit the utility,
use **Exit and release all windows** in the tray menu.

**Start with Windows (in tray)** is a checked, opt-in setting and is off by
default. Enabling it writes one `VSCTabs` value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` for the current Windows
user. The value contains only the quoted current executable path and an internal
tray-start switch. This setting does not use an installer, Task Scheduler,
service, elevation, machine-wide registry key, network access, or another
application's startup entry.

An existing Run entry under the legacy `Code Window Tabs` name is recognized for
compatibility. The setting is shown as enabled only when the command is VSCTabs'
exact current executable path plus `--tray`. A moved, edited, or tray-less command
is therefore stale rather than a valid **Start with Windows (in tray)** state.
Enabling the setting replaces it with the current command; disabling removes
both names.

When Windows launches that entry, VSCTabs runs normally with its strip
hidden and its notification-area icon visible. This is ordinary optional startup,
not concealment from Windows. The tray preference and Windows startup are
independent: enabling the icon alone does not add a Run entry, and enabling
startup alone does not change the icon preference. If you later disable the tray
preference, the same startup entry launches VSCTabs with the strip visible instead
of trapping it in a hidden state. To disable startup, reopen the tray menu and uncheck
**Start with Windows (in tray)**. If the executable moved, the old command is
shown as off; select the setting once to replace it with the new path, then
uncheck it again if automatic startup should remain disabled. Read or
write failures are reported, and a failed operation does not mark the setting as
successfully changed.

## Opening Visual Studio Code

Click **+** to show detected editions. Stable Visual Studio Code and Visual
Studio Code Insiders are detected automatically in common installation
locations. Each edition offers:

- **New Window** - starts another window for that edition.
- **Open Folder...** - selects a folder and opens it in a new window.

Choose **Choose custom VS Code executable...** for a portable or nonstandard
installation. Only an existing, accessible Windows `.exe` is accepted. Selected
custom executable paths are stored in the current user's
`HKCU\Software\VSCTabs` registry key.

VSCTabs also reads `HKCU\Software\CodeWindowTabs` as a legacy fallback. Saving a
custom executable change under VSCTabs removes the legacy value.

The executable is handed directly to Windows for launching. If that VS Code
edition is already running, VS Code may reuse its existing process.

## What grouping does

- The selected project is visible.
- Other managed VS Code project windows stay open and minimized.
- Group members continue to appear separately in the Windows task switcher.
- Activating a managed project from the taskbar or Alt+Tab selects its tab.
- Activating another application does not change the selected VS Code project.
- A released project is excluded from grouping and minimization until it is
  included again.

The utility runs with your current Windows privileges. It does not request
administrator access, inject into VS Code, change VS Code settings, collect
telemetry, or use the network.

## Privacy and stored data

VSCTabs reads current-user process and top-level window state in memory
to identify eligible VS Code windows. It does not transmit window or project
data. If you choose a custom VS Code executable, only that executable's path is
saved in the current-user registry key described above. Project files and
folder contents are not stored by VSCTabs. If you opt into Windows
startup, the current user's Run value stores only the quoted VSCTabs
executable command line described above; nothing is written for startup by
default.

## Closing and recovery

Close a project with its normal VS Code close button. VS Code continues to handle
its save prompts.

If VSCTabs exits unexpectedly, your VS Code processes remain
independent. Restore each project from the Windows taskbar and start the utility
again to create a new group.

On a normal exit, the utility attempts to restore each surviving project to its
original position and window state. If Windows cannot confirm restoration, use
the affected window's taskbar menu, or press Alt+Space and choose **Move** or
**Restore**.

## Troubleshooting

### No tabs appear

1. Open project folders in separate VS Code top-level windows.
2. Wait a few seconds for discovery.
3. Confirm that VS Code and VSCTabs run as the same Windows user on
   the current visible desktop.
4. Restore any minimized VS Code project once from the taskbar.
5. Restart VSCTabs and let it discover a fresh group.

### A VS Code window behaves independently

The window may have been released. Choose **Include released windows again** from
the three-dot menu. Only standard VS Code and Visual Studio Code Insiders
top-level windows in supported locations are guaranteed to be discovered.

### The strip or window does not move correctly

- Activate the affected VS Code window once.
- Move it slightly, then retry.
- If this happened while moving between displays, finish the drag and retry the
  action; VSCTabs cancels mouse capture when the monitor DPI changes.
- Check unusual display scaling, monitor arrangements, remote-desktop
  restrictions, or a window owned by another Windows session.
- Release the tab if that window needs to be managed independently.

### A launch action fails

- Confirm the selected executable still exists and can be opened.
- For a moved custom or portable build, choose **Choose custom VS Code
  executable...** again.
- Use a detected Stable or Insiders entry to confirm VS Code itself can launch.

### Help does not open

Help is built into VSCTabs and does not need a browser or network
connection. If the popup is behind another window, bring VSCTabs or
VS Code forward and retry. If it still does not appear, exit from the tray and
relaunch.

### Windows warns about an unknown publisher

The `v0.2.10` executable is unsigned. Verify the ZIP against
`SHA256SUMS.txt` as described above, and use only files from a source you trust.
A checksum does not establish publisher identity. You may instead build from
reviewed source.

## Limits

- Designed for Windows 11 and an interactive desktop session.
- Manages Visual Studio Code and Visual Studio Code Insiders windows for the
  current user.
- Does not group other applications or windows owned by other users or
  sessions.
- Windows focus, Snap, z-order, DPI scaling, multi-monitor placement, and
  taskbar behavior remain subject to Windows and VS Code.
- Built-in Help does not open the network or send project and window data.
- Automated tests do not establish every live VS Code integration scenario.

## Getting more help

See the
[support scope](https://github.com/barichter/VSCTabs/blob/main/SUPPORT.md) for
the safe details to include in a public bug report. For a suspected
vulnerability, do **not** use a public issue or send sensitive details to any
project channel. Private vulnerability reporting has not yet been enabled and
verified; follow the
[security policy and reporting status](https://github.com/barichter/VSCTabs/blob/main/SECURITY.md)
for the publication gate.
