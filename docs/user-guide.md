# Code Window Tabs User Guide

Code Window Tabs gives your open Visual Studio Code project windows one shared
tab strip. Each tab represents a live VS Code window, so selecting a tab brings
that project's editors, Explorer, terminal, and chat into view without merging or
changing the project itself. You can also pair the current project with one
other tab in a fixed two-pane side-by-side view.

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
| Select a project | Click its tab. While side by side is open, this exits split and leaves only the selected project visible. |
| Open two projects | Right-click a non-active tab and choose **Open side by side**. The current project is on the left and the captured tab is on the right. |
| Reorder projects | Drag a visible tab until the blue insertion line appears. A short click still selects the tab. |
| Move the group | Drag the dotted grip, or drag blank space on the strip. |
| Resize the group | Resize the visible VS Code window. Other managed projects use that size when selected. |
| Maximize or restore | Double-click the dotted grip, or use the three-dot group menu. A split pair maximizes and restores as one shared group. |
| Minimize a group | Minimize the visible VS Code window in single-window mode. Minimizing either split member exits side by side and keeps a valid survivor visible when possible. |
| Open another project | Click the **+** button after the project tabs, then choose a VS Code edition and select **New Window** or **Open Folder...**. |
| Release one project | Right-click its tab and choose **Release this window**. The window becomes independent. |
| Bring released projects back | Open the three-dot menu and choose **Include released windows again**. |
| Exit the utility | Open the three-dot menu or tray menu and choose **Exit and release all windows**. |
| Open Help | Open the three-dot menu and choose **Help - user guide and troubleshooting**. A built-in popup opens with controls and recovery tips and does not block tab switching. |

The three-dot button contains actions for the whole group. Right-clicking a tab
contains actions for that one project.

## Side by side

Right-click a tab other than the active one and choose **Open side by side**. The
active project opens on the left, the captured project opens on the right, and the
two panes occupy equal halves of the shared group body. The tab strip spans both
panes. Both member tabs are checked, and other managed projects remain minimized.

Focusing either pane with Alt+Tab, the taskbar, or a direct click keeps the pair
open and makes that pane the active focus leader. A normal click on either member
or on a third tab exits split and selects only that project. Closing or releasing
either member, or externally minimizing, maximizing, moving, or otherwise
invalidating it, safely returns the group to a single-project state. Releasing a
member keeps the survivor active when possible.

The layout is intentionally fixed: exactly two panes, no divider or ratio control,
no persistence, and no detach. The combined body must be at least 600 pixels wide
and 180 pixels tall to provide two 300-pixel-wide panes. **Open side by side** is
disabled when the group is already split or the target is the active or invalid
tab. A valid target on an undersized body remains actionable so the utility can
explain the width or height problem; resize the group and retry after that warning.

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

- In normal mode, the selected project is visible.
- In side-by-side mode, exactly two managed projects are visible in equal panes
  beneath one shared strip.
- Other managed VS Code project windows stay open and minimized.
- Group members continue to appear separately in the Windows task switcher.
- Activating a managed project from the taskbar or Alt+Tab selects its tab.
- Activating another application does not change the selected VS Code project.
- A released project is excluded from grouping and minimization until it is
  included again.
- Side-by-side move, maximize/restore, and exit operations attempt both windows as
  one transaction and roll both back if a placement cannot complete.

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

### Open side by side is disabled or a pane cannot be placed

- Resize the VS Code group so its shared body is at least 600 pixels wide and
  180 pixels tall, giving each pane at least 300 pixels of width.
- Select a normal managed tab other than the active tab, right-click it, and retry.
- Use a normal tab click to leave split if it is already open.
- If Windows reports a placement or restore problem, bring the affected VS Code
  window forward from the taskbar and retry. The utility attempts to restore both
  panes to their previous state before reporting the failure.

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
- Side by side has exactly two fixed equal panes. It has no divider, adjustable
  ratio, third pane, saved layout, or detach operation.
- Help is contained in the executable and does not open the network or send
  project and window data.
