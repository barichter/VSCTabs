# Code Window Tabs User Guide

Code Window Tabs gives your open Visual Studio Code project windows one shared
tab strip. Each tab represents a live VS Code window, so selecting a tab brings
that project's editors, Explorer, terminal, and chat into view without merging or
changing the project itself.

## Before you start

- Use an interactive Windows 11 desktop.
- Open project folders in separate Visual Studio Code or Visual Studio Code
  Insiders windows.
- You can start Code Window Tabs before or after opening VS Code.

New eligible windows normally appear in the strip within about one second.

## Verify and start

The reviewed prebuilt executable is in `dist\CodeWindowTabs.exe`. Before you
launch it, run this from the repository or download root:

```cmd
powershell -NoProfile -Command "$expected=([IO.File]::ReadAllText('dist\SHA256SUMS.txt').Trim() -split '\s+')[0]; $sha=[Security.Cryptography.SHA256]::Create(); $stream=[IO.File]::OpenRead('dist\CodeWindowTabs.exe'); try { $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose(); $sha.Dispose() }; Write-Host ('Expected: {0}' -f $expected); Write-Host ('Actual:   {0}' -f $actual); if ($expected -ne $actual) { Write-Error 'SHA-256 mismatch; do not run this executable.'; exit 1 }"
```

Stop if the command reports an error or the displayed hashes differ. Obtain a
fresh copy of both files from a trusted source. If they match, then launch the
utility:

```cmd
dist\CodeWindowTabs.exe
```

The checksum detects changed bytes; it does not prove publisher identity. The
distribution executable is currently unsigned, so only accept it when the source
of both the executable and checksum is trusted. You can instead build
`artifacts\CodeWindowTabs.exe` from reviewed source with `build.cmd`.

## Common controls

| Task | How to do it |
| --- | --- |
| Select a project | Click its tab. |
| Reorder projects | Drag a visible tab until the blue insertion line appears. A short click still selects the tab. |
| Move the group | Drag the dotted grip, or drag blank space on the strip. |
| Resize the group | Resize the visible VS Code window. Other managed projects use that size when selected. |
| Maximize or restore | Double-click the dotted grip, or use the three-dot group menu. |
| Minimize a group | Minimize the visible VS Code window. Restore it from the Windows taskbar to bring the strip back. |
| Open another project | Click the **+** button after the project tabs, then choose a VS Code edition and select **New Window** or **Open Folder...**. |
| Release one project | Right-click its tab and choose **Release this window**. The window becomes independent. |
| Bring released projects back | Open the three-dot menu and choose **Include released windows again**. |
| Hide the strip | Right-click the tray icon and choose **Hide tab strip**. Managed windows remain grouped. |
| Show the strip | Double-click the tray icon, or choose **Show tab strip** from its menu. |
| Start at Windows sign-in | Choose **Start with Windows (in tray)** from the tray menu. The setting is opt-in and off by default. |
| Exit the utility | Open the three-dot menu or tray menu and choose **Exit and release all windows**. |
| Open Help | Choose Help from the tray menu or **Help - user guide and troubleshooting** from the three-dot menu. The resizable built-in popup does not block tab switching. |

The three-dot button contains actions for the whole group. Right-clicking a tab
contains actions for that one project.

Help opens with **Close** focused. Press **Tab** to move between the guide and
**Close**. You can scroll, select, and copy guide text with the usual Windows
controls and **Ctrl+C**. Press **Enter** or **Escape** to close Help, even while
reading the guide. Opening Help again brings back the same window without
changing your selection or reading position.

## Tray operation and optional Windows startup

Right-click the Code Window Tabs notification-area icon for a dedicated tray menu
with **Show tab strip**, **Hide tab strip**, **Start with Windows (in tray)**,
**Help**, and **Exit and release all windows**. Double-clicking the icon also
restores the strip. Hiding is not exiting: managed group state is retained, window
discovery continues, and the timer keeps processing while the strip remains
hidden. The strip stays hidden until you show it again.

**Start with Windows (in tray)** is a checked, opt-in setting and is off by
default. Enabling it writes one `Code Window Tabs` value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` for the current Windows
user. The value contains only the quoted current executable path and an internal
tray-start switch. This setting does not use an installer, Task Scheduler,
service, elevation, machine-wide registry key, network access, or another
application's startup entry.

When Windows launches that entry, Code Window Tabs runs normally with its strip
hidden and its notification-area icon visible. This is ordinary optional startup,
not concealment from Windows. To disable it, reopen the tray menu and uncheck
**Start with Windows (in tray)**. If the executable moved, turn the setting off
and on again to replace Code Window Tabs' own command with the new path. Read or
write failures are reported, and a failed operation does not mark the setting as
successfully changed.

## Opening Visual Studio Code

Click the **+** button to show the available editions. Each detected edition
offers:

- **New Window** - starts another window for that edition.
- **Open Folder...** - asks for a folder and opens it in a new window.

Stable Visual Studio Code and Visual Studio Code Insiders are detected
automatically in common installation locations. Use **Choose custom VS Code
executable...** for a portable or nonstandard installation.

The executable is handed to Windows for launching. If that edition is already
running, VS Code may reuse its existing process.

## What grouping does

- The selected project is visible.
- Other managed VS Code project windows stay open and minimized.
- Group members continue to appear separately in the Windows task switcher.
- Activating a managed project from the taskbar or Alt+Tab selects its tab.
- Activating another application does not change the selected VS Code project.
- A released project is excluded from grouping and minimization until it is
  included again.

The utility runs with your current Windows privileges. It does not request
administrator access, install hooks, inject into VS Code, change VS Code
settings, or use telemetry.

## Closing and recovery

Close a project with its normal VS Code close button. VS Code continues to handle
its own save prompts.

If Code Window Tabs exits unexpectedly, your VS Code processes remain
independent. Restore each project from the Windows taskbar and start the utility
again to create a new group.

When the utility exits normally, it attempts to restore every surviving project
to its original position and window state. If Windows cannot confirm restoration,
the utility reports which windows need attention. Use the affected window's
taskbar menu, or press Alt+Space and choose **Move** or **Restore**.

## Troubleshooting

### No tabs appear

1. Open projects in separate VS Code top-level windows.
2. Wait a few seconds for discovery.
3. Confirm that VS Code and Code Window Tabs are running as the same Windows user
   on the current visible desktop.
4. Try restoring any minimized VS Code project once from the taskbar.
5. Restart Code Window Tabs and let it discover a fresh group.

### A VS Code window behaves independently

The window may have been released. Choose **Include released windows again** from
the three-dot menu. Only standard VS Code and VS Code Insiders top-level windows
in supported locations are guaranteed to be discovered.

### The window or tab strip does not move correctly

- Activate the affected VS Code window once.
- Move it slightly, then try the group action again.
- Check unusual display scaling, remote-desktop restrictions, or a window owned
  by a different Windows session.
- If needed, release the affected tab and manage that window independently.

### A launch action fails

- Confirm the selected executable still exists and can be opened.
- For a moved portable or custom build, choose **Choose custom VS Code
  executable...** again.
- Use a detected Stable or Insiders entry to confirm VS Code itself can launch.

### Help does not open

Help is built into Code Window Tabs and does not require a browser or network
connection. If the popup appears behind another window, bring Code Window Tabs or
VS Code forward and try again. If it still does not appear, exit the utility from
the tray and relaunch it.

### Windows warns about an unknown publisher

Code Window Tabs is currently distributed as an unsigned executable. First
verify `dist\CodeWindowTabs.exe` against `dist\SHA256SUMS.txt` as described in
[Verify and start](#verify-and-start); do not launch it on a mismatch. A checksum
does not establish publisher identity. Build from reviewed source if you cannot
obtain both files from a source you trust.

## Limits

- Designed for an interactive Windows 11 desktop.
- Manages Visual Studio Code and Visual Studio Code Insiders windows for the
  current user.
- Does not group other applications or windows owned by other users/sessions.
- Windows focus, Snap, z-order, DPI scaling, and placement remain subject to
  Windows and VS Code behavior.
- Help is contained in the executable and does not open the network or send
  project and window data.