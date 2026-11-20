# Code Window Tabs

Code Window Tabs is a portable Windows 11 utility that gives live Visual Studio
Code project windows a shared tab strip. Each tab represents a standard Visual
Studio Code or Visual Studio Code Insiders window; selecting a tab restores that
project's editors, Explorer, terminals, and agent chat while the other managed
projects remain open and minimized.

**Current version: 0.1.0 (`v0.1.0`)** — an initial prototype release. The
pre-1.0 version communicates that the app is usable but not yet mature.

The application is a dependency-free .NET Framework 4.x WinForms utility that
uses Win32 and DWM APIs. There is no installer, package restore, elevation, or
network access.

## Requirements

- Windows 11 in an interactive desktop session.
- .NET Framework 4.x, including its system C# compiler (`csc.exe`), to build
  from source.
- Visual Studio Code or Visual Studio Code Insiders.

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

The harness is package-free, uses disposable WinForms/Win32 windows, and deletes
its temporary test executable after the run.

## Controls

| Action | How |
| --- | --- |
| Select a project | Click its tab. Keyboard input goes to that VS Code window. |
| Move the group | Drag the dotted grip at the left of the tabs, drag blank space on the strip, or drag the VS Code title bar. A short click without roughly 4 pixels of movement does not start a drag. |
| Resize | Resize the visible editor. Other projects use that size when selected. |
| Maximize or restore | Double-click the grip, or use the menu at the right of the strip. |
| Minimize or bring back | Minimize the visible editor. Restore a project from the Windows taskbar to bring the strip back. |
| Open another project | Open it in a new VS Code window. The utility discovers it automatically. |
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

Group dragging starts only from the dotted grip or blank strip background.
Tab surfaces, the overflow control, and strip menus are excluded so a tab click
or context-menu interaction cannot accidentally move the group.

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
inject into VS Code, modify VS Code settings, or make network requests. VS Code
processes remain independent if Code Window Tabs exits or is interrupted.

## Project layout

```text
src/
  Program.cs       Single-instance startup and WinForms entry point
  Native.cs        Win32 and DWM interop
  ProjectGroup.cs  Enrollment, selection, geometry, recovery, and release state
  DragGesture.cs   Threshold and cancellation state for drag interactions
  TabStrip.cs      Tab strip UI, controls, polling, and notifications
  app.manifest     Privilege and DPI declarations
tests/
  ProjectGroupTests.cs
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
  tab release, release exclusion and warning, group discovery,
  foreground following, switching,
  inactive minimization, release/reinclude, geometry, maximize/restore, drag,
  failed-placement rollback, warning deduplication, and release-all cases.
- `git diff --check` is part of the repository-maintenance validation.

The test harness does not prove live Visual Studio Code integration. The
maintainer has not claimed verification of editor, terminal, Copilot chat, Agents,
auxiliary-window, or VS Code save-prompt behavior from this harness.

Manual validation is still required before a public release for:

- blank-strip group dragging while preserving clicks, menus, and overflow;
- right-click release for active, inactive, and overflowed tabs without changing
  editor focus merely by opening the menu;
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
- Does not elevate, group non-VS Code applications, or manage other sessions.
- Display and window configurations outside the tested scope can still exhibit
  Win32 placement restrictions or focus timing differences.
- Windows taskbar restoration, focus, and z-order behavior ultimately depend on
  Windows and VS Code.

## Troubleshooting and recovery

1. If a project disappears, restore it from the Windows taskbar or use Alt+Tab.
2. If a project should remain independent, select it and choose **Release
   selected window**.
3. If a released project should return, choose **Include released windows again**.
4. After an exit or restoration warning, use the affected window's taskbar menu,
   or press Alt+Space and choose **Move** or **Restore**.
5. If the utility is interrupted, VS Code processes remain independent. Restore
   each project from the taskbar and restart the utility to begin a fresh group.
6. If Windows blocks a focus or placement operation, activate or move the window
   once and retry the action. The next successful operation clears the current
   warning state.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for prerequisites, build and test
commands, testing expectations, and issue/PR guidance.

## Release artifacts

The `v0.1.0` tag identifies the source release; no prebuilt EXE or ZIP download
is included or committed. Build `artifacts\CodeWindowTabs.exe` from reviewed
source using the commands above. CI currently validates the build and
native-window tests but does not publish binaries.

## Licensing

This repository uses the [MIT License](LICENSE).
