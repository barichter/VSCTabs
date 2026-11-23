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

## Common controls

| Task | How to do it |
| --- | --- |
| Select a project | Click its tab. |
| Reorder projects | Drag a visible tab until the blue insertion line appears. A short click still selects the tab. |
| Move the group | Drag the dotted grip, or drag blank space on the strip. |
| Resize the group | Resize the visible VS Code window. Other managed projects use that size when selected. |
| Maximize or restore | Double-click the dotted grip, or use the three-dot group menu. |
| Minimize a group | Minimize the visible VS Code window. Restore it from the Windows taskbar to bring the strip back. |
| Open another project | Click the **+** button, or right-click blank strip space, then choose a VS Code edition and select **New Window** or **Open Folder...**. |
| Release one project | Right-click its tab and choose **Release this window**. The window becomes independent. |
| Bring released projects back | Open the three-dot menu and choose **Include released windows again**. |
| Exit the utility | Open the three-dot menu or tray menu and choose **Exit and release all windows**. |
| Open Help | Open the three-dot menu and choose **Help - user guide and troubleshooting**. A built-in popup opens with controls and recovery tips and does not block tab switching. |

The three-dot button contains actions for the whole group. Right-clicking a tab
contains actions for that one project.

## Opening Visual Studio Code

Click the **+** button, or right-click blank space on the strip, to show the
available editions. Each detected edition offers:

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

Code Window Tabs is currently distributed as an unsigned executable. Build from
reviewed source or run only a binary whose origin you trust.

## Limits

- Designed for an interactive Windows 11 desktop.
- Manages Visual Studio Code and Visual Studio Code Insiders windows for the
  current user.
- Does not group other applications or windows owned by other users/sessions.
- Windows focus, Snap, z-order, DPI scaling, and placement remain subject to
  Windows and VS Code behavior.
- Help is contained in the executable and does not open the network or send
  project and window data.
