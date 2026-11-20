# Code Window Tabs

A portable Windows 11 utility that gives live VS Code projects a shared tab strip. The selected project fills the group area with its own Explorer, editors, terminals, and agent chat.

## Supported scope

This build targets an interactive Windows 11 desktop with the .NET Framework 4.x C# runtime installed. It manages standard Visual Studio Code and Visual Studio Code Insiders top-level windows on the current visible desktop for the current user. It does not elevate privileges and does not manage other Windows users or sessions.

Windows versions before Windows 11, remote/non-interactive sessions, unusual display configurations, and unsupported VS Code window types are not covered by the verification below.

## Run

1. Extract the ZIP to a folder.
2. Open two project folders in separate VS Code windows, or leave your current project windows open.
3. Double-click `CodeWindowTabs.exe`. The strip appears directly above the selected editor. New VS Code windows join within about a second. You can also start the utility first.

The executable is unsigned. Windows may warn that the publisher is unknown. Only run a binary whose source or provenance you trust; to audit it, build from the local source instead. The utility makes no network requests and the build has no package downloads or installer.

## Controls

| Action | How |
| --- | --- |
| Select a project | Click its tab. Keyboard input goes to that VS Code window. |
| Move the group | Drag the dotted grip at the left of the tabs, or drag the VS Code title bar. |
| Resize | Drag the visible editor's border. Other projects use that size when selected. |
| Maximize or restore | Double-click the grip, or use the menu at the right of the strip. |
| Minimize or bring back | Minimize the visible editor. Restore a project from the Windows taskbar to bring the strip back. |
| Open another project | Open it in a new VS Code window. The utility picks it up automatically. |
| Keep a project separate | Select its tab and choose **Release selected window** from the group menu. **Include released windows again** brings it back. |
| Close a project | Use the VS Code window's own close button. VS Code handles its usual save prompts. |
| Exit the utility | Choose **Exit and release all windows** from the strip menu or notification-area icon. Each surviving project is restored to the position and state captured when it joined the group. |

## Foreground and focus contract

Code Window Tabs intentionally follows a managed, live, non-minimized VS Code window that Windows reports as foreground. That includes activation from the taskbar, Alt+Tab, or by clicking a VS Code window directly. The utility selects that project, applies the shared group geometry, and minimizes the previously active managed project.

Unrelated foreground windows do not change the selection. The tab strip and released windows are also ignored. Released windows are excluded from discovery and group minimization until **Include released windows again** is selected. A managed window restored from the taskbar is followed only after it becomes the foreground, visible window.

If Windows rejects a replacement placement, the candidate does not become active, the prior project's valid geometry/active state is retained, and the prior project is not minimized. The utility attempts to restore the candidate's previous state where possible and reports the problem instead of committing mismatched internal state.

## Grouping and window state

The tab strip follows the selected top-level VS Code window. Other managed project windows stay open and minimized. A separate editor or Agents window can qualify if Windows reports it as a standard eligible VS Code top-level window. Tab names come from window titles; with VS Code's default title format, the tab shows the project name. Hover for the full title.

Release restores the selected project independently, removes it from future scans and group minimization, and permits it to move or resize outside the group. Reinclude gives it a new captured original state and places it back under group control. Release-all restores every surviving managed window; closed windows require no restoration. Each launch starts a new group.

## Warnings and failures

Runtime placement, minimize, restore, focus, discovery, and original-state failures appear as notification-area warnings with an action the user can take. Repeated polling deduplicates the same operation and recovery state, so an unchanged failure does not produce repeated notifications.

A user-initiated exit attempts to restore every surviving managed window. If any result cannot be confirmed, the utility shows one concise warning listing the affected windows and recovery guidance. Windows shutdown/logoff is deliberately non-blocking: restoration is still attempted, but no modal dialog is shown.

## Build and test

From this folder:

- Run `build.cmd` to build `CodeWindowTabs.exe`.
- Run `test.cmd` to compile and execute the package-free native-window regression harness.

Both scripts use the existing .NET Framework 4.x compiler selection and the system Win32/Windows Forms references. No NuGet, package restore, or additional tooling is required.

`build.cmd` compiles to `CodeWindowTabs.build.exe`, deletes the temporary file after a compiler failure, and replaces `CodeWindowTabs.exe` only after the build succeeds. If compilation or replacement fails, the command reports that the existing executable was left unchanged.

`test.cmd` creates temporary disposable WinForms/Win32 windows and removes its test executable after the run. It covers injected-handle discovery, managed and unrelated foreground following, switching, inactive-window minimization, release exclusion and independent behavior, reinclude, geometry/maximize/restore/drag placement, failed-placement rollback and warning deduplication, and release-all restoration.

## Verification

Verified in this environment:

- warning-level-4 compilation of all production source with the .NET Framework 4.x compiler;
- the `test.cmd` disposable native-window matrix;
- release and reinclude exclusion behavior;
- failed-placement state rollback and deduplicated warnings; and
- build success without package dependencies.

Not verified:

- a live VS Code desktop project, because the review environment could not launch a project window;
- editor, terminal, Copilot chat, Agents, auxiliary-window, or VS Code save-prompt integration;
- mixed-DPI movement, multi-monitor movement, Snap and z-order combinations;
- a real Windows shutdown/logoff, unresponsive live VS Code process, or unusual remote display session.

Do not treat the native-window harness as proof of those live VS Code or Windows integration cases.

## Recovery

1. If a VS Code project disappears, restore it from the Windows taskbar or use Alt+Tab.
2. If a project should remain independent, select its tab and use **Release selected window**.
3. If a released project should return to the group, use **Include released windows again**.
4. After an exit/restoration warning, use the affected window's taskbar menu, or press Alt+Space and choose **Move** or **Restore** to correct its geometry/state.
5. If the utility is interrupted, all VS Code processes remain independent; restore each project from the taskbar. Reopen the utility to start a fresh group.
