# Code Window Tabs

Code Window Tabs is a portable Windows 11 utility that gives live Visual Studio
Code project windows a shared tab strip. Each tab represents a standard Visual
Studio Code or Visual Studio Code Insiders window; selecting a tab restores that
project's editors, Explorer, terminals, and agent chat while the other managed
projects remain open and minimized.

**Current version: 0.2.8 (`v0.2.8`)** — an interaction-focused pre-1.0 release
with end-user Help. The version communicates that the app is usable but not yet
mature.

For normal use, see the [end-user guide](docs/user-guide.md).

The application is a dependency-free .NET Framework 4.x WinForms utility that
uses Win32 and DWM APIs. There is no installer, package restore, elevation,
telemetry, or network access. Choosing **Help** opens a built-in end-user guide
without launching a browser.

## Requirements

- Windows 11 in an interactive desktop session.
- .NET Framework 4.x, including its system C# compiler (`csc.exe`), to build
  from source.
- Visual Studio Code or Visual Studio Code Insiders.
- Optional custom or portable VS Code executables can be selected in the app.

This utility manages standard top-level editor windows for the current visible
desktop and current user. It does not manage other users or Windows sessions.

## Quick start

From a repository checkout on Windows:

```cmd
build.cmd
artifacts\CodeWindowTabs.exe
```

Then open two project folders in separate VS Code windows. The utility discovers
eligible windows automatically, normally within about one second. It is safe to
start the utility either before or after opening the projects.

The build has no package downloads. The produced executable is unsigned, so
Windows may warn that its publisher is unknown. Build locally or otherwise use
only a binary whose provenance you trust.

Run the regression harness with:

```cmd
test.cmd
```

The harness is package-free, uses disposable WinForms/Win32 windows plus injected
interaction/launcher boundaries, and deletes its temporary test executables after
the run.

## Controls

| Action | How |
| --- | --- |
| Select or reorder a project | Click a tab to select it. Drag a visible tab until the insertion line appears to reorder it; a short click without roughly 4 pixels of movement still selects normally. Keyboard input goes to that VS Code window. |
| Move the group | Drag the dotted grip at the left of the tabs, drag blank space on the strip, or drag the VS Code title bar. A short click without roughly 4 pixels of movement does not start a drag. |
| Resize | Resize the visible editor. Other projects use that size when selected. |
| Maximize or restore | Double-click the grip, or use the menu at the right of the strip. |
| Open help | Use the three-dot group menu and choose **Help - user guide and troubleshooting**. It opens a non-blocking built-in Help popup, so you can keep switching tabs while it is open. |
| Minimize or bring back | Minimize the visible editor. Restore a project from the Windows taskbar to bring the strip back. |
| Open another project | Click the **+** button after the project tabs, then choose a detected edition and select **New Window** or **Open Folder...**. The same menu can configure a custom or portable executable. |
| Keep a project separate | Right-click its tab and choose **Release this window**. The tab is not selected merely by opening the menu. The group menu retains **Release selected window** as a fallback. Use **Include released windows again** to return a released project. |
| Close a project | Use the VS Code window's close button. VS Code continues to handle its normal save prompts. |
| Exit the utility | Choose **Exit and release all windows** from the strip menu or notification-area icon. |

## Behavior and safety

### Foreground and focus

Code Window Tabs follows a managed, live, non-minimized VS Code window that
Windows reports as foreground. Activation from the taskbar, Alt+Tab, or a direct
click selects that project and minimizes the previously active managed project.

Unrelated foreground windows do not change the selection. The tab strip and
released windows are ignored. A released window remains excluded from discovery
and group minimization until **Include released windows again** is selected.
Releasing an inactive tab leaves the active project unchanged; releasing the
active project selects a remaining managed project.

After a tab-bar action, keyboard focus returns to the active project only when
the strip or one of its own menus still owns the foreground. This covers completed
tab reorders, release menus, and picker cancellation or failure. A successful
launch is handed off without a later focus override, and activating another
application before the deferred focus check prevents the strip from stealing it
back.

Group dragging starts only from the dotted grip or blank strip background.
Tab surfaces, the overflow control, and strip menus are excluded so a tab click
or context-menu interaction cannot accidentally move the group.

Tab reordering is limited to the managed strip order. It moves the tab around an
insertion line, preserves the same active project and window state, and does not
detach a window or create another group. Leaving the strip or losing capture
cancels the gesture without changing the order.

The launch menu opened by the **+** button reports detected Visual Studio Code
and Visual Studio Code Insiders installations in that order, followed by
configured custom or portable executables. Standard per-user installations are
discovered under
`%LOCALAPPDATA%\Programs`, with the legacy current-user and Program Files roots
retained as fallbacks. Every edition provides **New Window** and **Open Folder...**.
Launching invokes the executable directly with an explicit `--new-window`
argument; Code Window Tabs does not use a shell command or assume that a successful
start identifies a new window. Normal window discovery owns later enrollment.

Custom executable paths are stored only in the current user's
`HKCU\Software\CodeWindowTabs` registry key. Only existing `.exe` paths are
accepted, duplicate paths are ignored, and paths that no longer exist are
removed from that list when the launch menu is refreshed. No secrets or folder
contents are stored.

If Windows rejects a requested placement, the candidate does not become active.
The previous project retains its valid geometry and active state, and the utility
attempts to restore the candidate's prior state.

### Grouping and restoration

The strip follows the selected top-level VS Code window. Other managed project
windows stay open and minimized. Eligible separate editor or Agents windows may
be included if Windows exposes them as standard VS Code top-level windows.
Window titles supply tab labels; hover over a tab for the full title.

Each launch starts a new group and captures each enrolled window's original state.
Release restores only the selected project and lets it move or resize
independently. Release-all restores every surviving managed window; windows that
were closed do not require restoration. On a normal user-initiated exit, any
restoration Windows cannot confirm is reported with concise recovery guidance.
Shutdown and logoff restoration is attempted without displaying a modal dialog.

### Runtime failures

Placement, minimize, restore, focus, discovery, and original-state failures appear
as notification-area warnings. Repeated polling deduplicates an unchanged
operation and recovery state so it does not produce the same notification
continuously.

### Process and privilege boundary

The executable runs with the current user's privileges and requests `asInvoker`
through its manifest. It does not request administrator access, install hooks,
inject into VS Code, modify VS Code settings, or make network requests. Help is
contained in the executable. VS Code processes remain independent if Code Window
Tabs exits or is interrupted.

## Project layout

```text
src/
  Program.cs       Single-instance startup and WinForms entry point
  Native.cs        Win32 and DWM interop
  ProjectGroup.cs  Enrollment, selection, geometry, recovery, and release state
  DragGesture.cs   Threshold and cancellation state for drag interactions
  VsCodeLauncher.cs  Edition discovery, custom path storage, arguments, and direct launch
  HelpDialog.cs    Built-in end-user controls and troubleshooting popup
  TabStrip.cs      Tab strip UI, controls, polling, and notifications
  app.manifest     Privilege and DPI declarations
tests/
  ProjectGroupTests.cs
  InteractionTests.cs
docs/
  user-guide.md    End-user controls, recovery, troubleshooting, and privacy
build.cmd
test.cmd
```

Build and test output belongs in ignored `artifacts\`; source control contains no
executables or release ZIP files.

## Verification status

The repository's dependency-free build and disposable native-window test matrix
were run successfully on a Windows desktop after the root-layout refactor:

- `build.cmd` completed with `csc.exe` at warning level 4 with no reported
  warnings.
- `test.cmd` passed the drag-threshold/cancellation/exclusion, inactive/active
  tab release, release exclusion and warning, launcher edition detection/dedup,
  custom-path persistence, argument quoting, launch failure, tab reorder first/
  last/middle order and cancellation, group discovery,
  foreground following, switching,
  inactive minimization, release/reinclude, geometry, maximize/restore, drag,
  failed-placement rollback, warning deduplication, and release-all cases.
- `git diff --check` is part of the repository-maintenance validation.

The test harness does not prove live Visual Studio Code integration. The
maintainer has not claimed verification of editor, terminal, Copilot chat, Agents,
auxiliary-window, or VS Code save-prompt behavior from this harness.

Manual validation is still required before a public release for:

- blank-strip group dragging while preserving clicks, menus, and overflow;
- group-menu and overflow-dropdown cancellation and actions, including **Include
  released windows again** and selecting an overflowed tab; after each close,
  verify keyboard focus returns to the active editor only if the strip still owns
  the foreground, including when another application is activated before or
  during dismissal;
- right-click release for active, inactive, and overflowed tabs without changing
  editor focus merely by opening the menu; cancel the menu, release active and
  inactive tabs, and switch to another application before dismissal to verify
  focus is restored only when the strip still owns the foreground;
- Stable, Insiders, and custom/portable **New Window** and **Open Folder**
  actions, including paths with spaces, existing-instance handoff, and missing,
  moved, or denied executables; verify picker cancellation, launch failure, and
  custom-picker completion return to the active project without overriding a
  successful launch handoff or stealing focus after an application switch;
- tab reordering for normal clicks, active and inactive tabs, cancellation, and
  visible overflow boundaries; after reorder completion, verify keyboard focus
  returns to the active project unless another application gained foreground;
- live stable VS Code and VS Code Insiders projects;
- mixed-DPI and multi-monitor movement;
- Snap and complex z-order combinations;
- real Windows shutdown or logoff;
- unresponsive live VS Code processes; and
- unusual or remote desktop sessions.

The Windows GitHub Actions workflow runs the same build and test commands. It is
supplemental automation, not a substitute for that live desktop validation.

## Limitations

- Designed for an interactive Windows 11 desktop.
- Targets current-user Visual Studio Code and Visual Studio Code Insiders
  processes with supported standard top-level windows.
- Custom launch executables are limited to accessible Windows `.exe` files;
  applications with incompatible top-level window behavior may not be enrolled.
- Drag reorder starts on tabs in the main strip; advanced reorder within an
  overflow dropdown is not supported.
- Does not elevate, group non-VS Code applications, or manage other sessions.
- Display and window configurations outside the tested scope can still exhibit
  Win32 placement restrictions or focus timing differences.
- Windows taskbar restoration, focus, and z-order behavior ultimately depend on
  Windows and VS Code.

## Troubleshooting and recovery

1. If a project disappears, restore it from the Windows taskbar or use Alt+Tab.
2. If a project should remain independent, select it and choose **Release
   selected window**, or right-click that project's tab and choose **Release this
   window**.
3. If a released project should return, choose **Include released windows again**.
4. After an exit or restoration warning, use the affected window's taskbar menu,
   or press Alt+Space and choose **Move** or **Restore**.
5. If the utility is interrupted, VS Code processes remain independent. Restore
   each project from the taskbar and restart the utility to begin a fresh group.
6. If Windows blocks a focus or placement operation, activate or move the window
   once and retry the action. The next successful operation clears the current
   warning state.
7. If a custom launch fails, confirm that its executable still exists and can run.
   Choose the custom executable again after it is moved, or use a detected Stable
   or Insiders entry.

## Future enhancements

These are backlog ideas, not current behavior:

- Add a **Settings** section to the three-dot group menu for persistent preferences.
- Add an optional blank-strip right-click launcher, controlled by a setting in that
  future Settings section.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for prerequisites, build and test
commands, testing expectations, and issue/PR guidance.

## Release artifacts

The `v0.2.8` tag identifies the source release; no prebuilt EXE or ZIP download
is included or committed. Build `artifacts\CodeWindowTabs.exe` from reviewed
source using the commands above. CI currently validates the build and
native-window tests but does not publish binaries.

## Licensing

This repository uses the [MIT License](LICENSE).
