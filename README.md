# Code Window Tabs

Code Window Tabs is a portable Windows 11 utility that gives live Visual Studio
Code project windows a shared tab strip. Each tab represents a standard Visual
Studio Code or Visual Studio Code Insiders window; selecting a tab restores that
project's editors, Explorer, terminals, and agent chat while the other managed
projects remain open and minimized. A tab's **Open side by side** action can
instead place the current project and one other project in two equal panes.

**Current released baseline: 0.2.10.** The source branch containing side-by-side
implements the proposed final v0.3 add-on but does not bump the version, tag, or
replace the reviewed `v0.2.10` distribution executable.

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

From a repository checkout or trusted download, compute the executable's SHA-256
and compare it with the first field in `dist\SHA256SUMS.txt` before running it:

```cmd
powershell -NoProfile -Command "$expected=([IO.File]::ReadAllText('dist\SHA256SUMS.txt').Trim() -split '\s+')[0]; $sha=[Security.Cryptography.SHA256]::Create(); $stream=[IO.File]::OpenRead('dist\CodeWindowTabs.exe'); try { $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose(); $sha.Dispose() }; Write-Host ('Expected: {0}' -f $expected); Write-Host ('Actual:   {0}' -f $actual); if ($expected -ne $actual) { Write-Error 'SHA-256 mismatch; do not run this executable.'; exit 1 }"
```

Do not launch the executable unless the command completes without an error and
the displayed hashes are identical. Only after a match:

```cmd
dist\CodeWindowTabs.exe
```

The checksum establishes byte identity only; obtain `dist\SHA256SUMS.txt` from the
same trusted source as the executable. To build from reviewed source instead, run
`build.cmd`. It writes `artifacts\CodeWindowTabs.exe`, which is not covered by the
`dist\SHA256SUMS.txt` entry.

Then open two project folders in separate VS Code windows. The utility discovers
eligible windows automatically, normally within about one second. It is safe to
start the utility either before or after opening the projects.

The build has no package downloads. The committed executable is unsigned, so
Windows may warn that its publisher is unknown. A matching checksum does not
create publisher identity.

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
| Select or reorder a project | Click a tab to select it. While side by side is open, clicking any managed tab returns to normal single-window mode and selects that project. Drag a visible tab until the insertion line appears to reorder it; a short click without roughly 4 pixels of movement still selects normally. Keyboard input goes to that VS Code window. |
| Open two projects | Right-click a non-active tab and choose **Open side by side**. The active project is the left pane and the captured tab is the right pane. The action is disabled for the active tab, an invalid window, or an existing split; a body must be at least 600 pixels wide and 180 pixels tall. |
| Move the group | Drag the dotted grip at the left of the tabs or drag blank strip space. Drag the VS Code title bar only in single-window mode. A group drag moves both split panes and their shared strip. A short click without roughly 4 pixels of movement does not start a drag. |
| Resize | In single-window mode, resize the visible editor. A side-by-side pair uses the shared group width and height; moving, minimizing, maximizing, or otherwise invalidating either pane exits split mode. |
| Maximize or restore | Double-click the grip, or use the menu at the right of the strip. Both split panes maximize and restore together through the shared group body. |
| Open help | Use the three-dot group menu and choose **Help - user guide and troubleshooting**. It opens a non-blocking built-in Help popup, so you can keep switching tabs while it is open. |
| Minimize or bring back | Minimize a visible editor in single-window mode and restore it from the Windows taskbar. Minimizing either split member ends side-by-side mode and preserves a valid survivor. |
| Open another project | Click the **+** button after the project tabs, then choose a detected edition and select **New Window** or **Open Folder...**. The same menu can configure a custom or portable executable. |
| Keep a project separate | Right-click its tab and choose **Release this window**. The tab is not selected merely by opening the menu. The group menu retains **Release selected window** as a fallback. Use **Include released windows again** to return a released project. |
| Close a project | Use the VS Code window's close button. VS Code continues to handle its normal save prompts. |
| Exit the utility | Choose **Exit and release all windows** from the strip menu or notification-area icon. |

## Behavior and safety

### Foreground and focus

Code Window Tabs follows a managed, live, non-minimized VS Code window that
Windows reports as foreground. Activation from the taskbar, Alt+Tab, or a direct
click selects that project and minimizes the previously active managed project.
In side-by-side mode, activating either paired window changes only the internal
active focus leader; the other pane remains visible and the shared split stays
open. Activating a different managed tab through the strip exits split.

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

### Side-by-side workspace

Side-by-side entry is deliberately narrow: right-click one managed tab and choose
**Open side by side**. The current active project becomes the left pane and the
captured tab becomes the right pane. There are exactly two equal, contiguous
visible panes; other managed projects stay minimized. Both member tabs are
checked, while foreground focus selects the internal active member without
hiding its partner.

The existing strip remains above the combined body. Group drag and maximize or
restore apply to that body, then recompute both panes transactionally. The layout
has no divider, ratio, third pane, detach operation, or persisted state. A shared
body must be at least 600 pixels wide and 180 pixels tall so each pane receives
at least 300 pixels of width; otherwise entry is rejected with a warning.

A normal click on any managed tab exits side-by-side and uses normal single-window
selection. Closing, releasing, externally minimizing, maximizing, moving, or
otherwise invalidating either member also exits into a valid single-project
state. Releasing a member keeps the surviving member active when possible.
Placement-sensitive entry, movement, maximize/restore, and normal-click exit
capture affected states first and restore both members if a transaction cannot
complete.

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

The strip follows the selected top-level VS Code window, or the combined
side-by-side body when a pair is open. Other managed project windows stay open
and minimized. Eligible separate editor or Agents windows may be included if
Windows exposes them as standard VS Code top-level windows. Window titles supply
tab labels; hover over a tab for the full title.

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
  ProjectGroup.cs  Enrollment, selection, split state, geometry, recovery, and release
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
dist/
  CodeWindowTabs.exe
  SHA256SUMS.txt
build.cmd
test.cmd
```

Build and test output belongs in ignored `artifacts\`. The reviewed
`dist\CodeWindowTabs.exe` is the only tracked executable exception in the
repository; its checksum is recorded in `dist\SHA256SUMS.txt`.

## Verification status

The repository's dependency-free build and disposable native-window test matrix
were run successfully on a Windows desktop after the root-layout refactor:

- `build.cmd` completed with `csc.exe` at warning level 4 with no reported
  warnings.
- `test.cmd` passed the drag-threshold/cancellation/exclusion, inactive/active
  tab release, release exclusion and warning, launcher edition detection/dedup,
  custom-path persistence, argument quoting, launch failure, tab reorder first/
  last/middle order and cancellation, group discovery, foreground following,
  switching, inactive minimization, release/reinclude, geometry, maximize/restore,
  drag, failed-placement rollback, warning deduplication, release-all, and the
  side-by-side matrix. The split cases cover target validation, 300-pixel minimum
  pane width, 180-pixel body height, equal geometry, both visible members, focus
  changes, click exit, group drag, maximize/restore, active and inactive release,
  close/scan repair, external minimize/maximize/move repair, partial-placement
  rollback, the captured tab-menu command, checked member tabs, and original-state
  restoration.
- `git diff --check` is part of the repository-maintenance validation.

The test harness uses disposable WinForms windows and does not prove live Visual
Studio Code integration. Side-by-side live VS Code behavior has **not** been
validated by this harness or claimed complete. Editor, terminal, Copilot chat,
Agents, auxiliary-window, and VS Code save-prompt behavior still require desktop
validation.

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
- side by side with Stable+Stable, Stable+Insiders, and custom/portable windows:
  verify the right-click entry and disabled states, two 50/50 panes, checked tabs,
  normal-click exit on either member and a third tab, repeated pair/exit cycles,
  Alt+Tab/taskbar activation, and both-pane group drag/maximize/restore;
- split recovery from closing, releasing, minimizing, maximizing, moving, or
  Snap-ing either member, plus a narrow group warning and rollback after a
  placement failure;
- side-by-side ReleaseAll restoration and Windows shutdown/logoff while split;
- split behavior on mixed DPI, single- and multi-monitor desktops, and an
  unresponsive live VS Code member;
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
- Side by side supports exactly two fixed 50/50 panes. There is no divider, ratio
  adjustment, third pane, persistence, or detach, and entry requires a combined
  body at least 600 pixels wide and 180 pixels tall (300 pixels per pane).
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
7. If **Open side by side** is disabled, choose a different valid, non-active tab
   and leave any existing split first. If its size warning appears, resize the
   group to at least 600 usable pixels wide and 180 pixels tall and retry. Use a
   normal tab click to leave split. If Windows reports a pane placement problem,
   restore the affected pane from the taskbar; the utility attempts to roll both
   panes back first.
8. If a custom launch fails, confirm that its executable still exists and can run.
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

The `v0.2.10` release baseline contains:

- `dist\CodeWindowTabs.exe` — reviewed prebuilt Windows executable;
- `dist\SHA256SUMS.txt` — SHA-256 checksum for the exact committed bytes.

`artifacts\CodeWindowTabs.exe` remains the local, ignored build output. The
tracked `dist` executable intentionally remains the `v0.2.10` binary and does not
contain this unversioned side-by-side work. CI validates source builds and
native-window tests. A future v0.3 release must separately pass live desktop
validation, versioning, distribution, signing review, and release publication
steps; none of those steps is part of this feature branch.

## Code signing

The committed `dist\CodeWindowTabs.exe` is currently unsigned. Before wider
distribution, use either a code-signing certificate in a protected certificate
store or Microsoft Azure Artifact Signing (the service formerly named Azure
Trusted Signing). Artifact Signing and signing-tool details below follow
Microsoft's current
[Artifact Signing integration guide](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-signing-integrations).

### Azure Artifact Signing prerequisites

For a publicly distributed Windows executable:

- Use a Microsoft Entra tenant and a paid Azure subscription. Register the
  `Microsoft.CodeSigning` resource provider in the subscription, then create an
  Artifact Signing account in a
  [supported region](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart).
- Complete organization or individual identity validation in the Azure portal
  and create a certificate profile associated with that validated identity. A
  completed identity validation is required before a profile can be created; use
  a **Public Trust** profile for normal public distribution. Private Trust and
  test profiles have different trust guarantees.
- Assign the signing identity **Artifact Signing Certificate Profile Signer**,
  preferably at the individual certificate-profile scope. Provisioning an
  account/profile requires at least Contributor. Managing identity validation
  requires **Artifact Signing Identity Verifier** (and at least Reader at
  subscription scope). See
  [Artifact Signing resources and roles](https://learn.microsoft.com/en-us/azure/artifact-signing/concept-resources-roles)
  and [Assign roles in Artifact Signing](https://learn.microsoft.com/en-us/azure/artifact-signing/tutorial-assign-roles).
- Install a supported Windows SDK `signtool.exe` and the current Artifact Signing
  client tools. Microsoft currently documents minimum SignTool file version
  `10.0.2261.755` and does not support SDK version 20348 with this Dlib. The
  supported integration also requires the .NET runtime and Visual C++
  redistributable used by the Dlib. The all-in-one installer obtains the
  coordinated dependencies:

  ```powershell
  winget install -e --id Microsoft.Azure.ArtifactSigningClientTools
  ```

- The Dlib authenticates with `DefaultAzureCredential`. For interactive local
  signing, sign in with `az login`, select the subscription with `az account set`,
  and ensure that Entra identity has the profile Signer role. Automation may use
  a managed identity, workload identity, or environment/service-principal
  credential; prefer federated or managed identity over a stored client secret.
  The metadata file can use `ExcludeCredentials` to omit unwanted credential
  types from the default chain. Credential values do not belong in source
  control.

The manual Dlib is available in the Microsoft
[`Microsoft.ArtifactSigning.Client`](https://www.nuget.org/packages/Microsoft.ArtifactSigning.Client)
NuGet package (or download/extract the package from that page). For example:

```powershell
nuget.exe install Microsoft.ArtifactSigning.Client -x
```

Use the package's `bin\x64\Azure.CodeSigning.Dlib.dll` with x64 SignTool, or the
matching x86 file with x86 SignTool. The package retains that Dlib filename even
though the service is now named Artifact Signing.

Create a real `metadata.json` outside the repository. It must contain:

```json
{
  "Endpoint": "https://<region>.codesigning.azure.net",
  "CodeSigningAccountName": "<Artifact Signing account name>",
  "CertificateProfileName": "<certificate profile name>",
  "CorrelationId": "<optional build or workflow identifier>"
}
```

`Endpoint` is required and must match the region of the account and profile;
`CodeSigningAccountName` and `CertificateProfileName` are required.
`CorrelationId` is optional and is only an opaque request-correlation value.
The optional `ExcludeCredentials` array can restrict the Dlib's
`DefaultAzureCredential` chain to intended credential types. Its values are the
credential class names from the selected Azure Identity client, such as
`EnvironmentCredential`, `ManagedIdentityCredential`, `WorkloadIdentityCredential`,
`VisualStudioCredential`, `VisualStudioCodeCredential`, `AzureCliCredential`,
`AzurePowerShellCredential`, `AzureDeveloperCliCredential`, and
`InteractiveBrowserCredential`. Keep account data, tenant/service-principal
configuration, and the metadata file outside the repository unless your
organization's review process has explicitly approved them; never place
credential values in the JSON.

After authentication is available, sign the executable with matching
architectures for SignTool and the Dlib:

```cmd
"<Windows SDK bin>\x64\signtool.exe" sign /v /debug /fd SHA256 /tr "http://timestamp.acs.microsoft.com" /td SHA256 /dlib "<Artifact Signing package>\bin\x64\Azure.CodeSigning.Dlib.dll" /dmdf "<metadata directory>\metadata.json" "dist\CodeWindowTabs.exe"
```

`/tr` is the RFC 3161 timestamp service and `/td SHA256` selects the timestamp
digest. Timestamping is critical because Artifact Signing certificates have
short validity (currently three days); without a valid timestamp, a signature
will not continue to verify after the certificate expires. The command above uses
Microsoft's recommended public RSA timestamp authority.

Verify the signed executable under the Authenticode policy, and then re-hash the
modified bytes:

```cmd
"<Windows SDK bin>\x64\signtool.exe" verify /pa /v "dist\CodeWindowTabs.exe"
powershell -NoProfile -Command "$sha=[Security.Cryptography.SHA256]::Create(); $stream=[IO.File]::OpenRead('dist\CodeWindowTabs.exe'); try { $hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose(); $sha.Dispose() }; [IO.File]::WriteAllText('dist\SHA256SUMS.txt',$hash + '  CodeWindowTabs.exe' + [Environment]::NewLine,[Text.Encoding]::ASCII); Write-Host $hash"
```

Signing changes the executable, so the checksum must be regenerated only after a
successful signature verification and must be updated in the same release change
as the signed executable.

### Local certificate-store signing

For a certificate already installed in the current user's protected `My`
certificate store, retain the standard Windows SignTool workflow:

```cmd
signtool sign /sha1 %SIGN_CERT_THUMBPRINT% /fd SHA256 /tr "%SIGN_TIMESTAMP_URL%" /td SHA256 "dist\CodeWindowTabs.exe"
signtool verify /pa /v "dist\CodeWindowTabs.exe"
powershell -NoProfile -Command "$sha=[Security.Cryptography.SHA256]::Create(); $stream=[IO.File]::OpenRead('dist\CodeWindowTabs.exe'); try { $hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose(); $sha.Dispose() }; [IO.File]::WriteAllText('dist\SHA256SUMS.txt',$hash + '  CodeWindowTabs.exe' + [Environment]::NewLine,[Text.Encoding]::ASCII); Write-Host $hash"
```

`SIGN_CERT_THUMBPRINT` identifies the selected store certificate;
`SIGN_TIMESTAMP_URL` is the RFC 3161 endpoint supplied by its CA. Add `/sm` when
the selected certificate is intentionally in the local-computer store. See
[Microsoft's SignTool guidance](https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-sign-a-file).

Never commit `.pfx`, `.p12`, `.snk`, `.key`, private keys, passwords, access tokens,
client secrets, or credential-bearing environment files. Prefer a protected
certificate store, hardware-backed key, Artifact Signing, or another managed
signing service over a repository file. Generated signing clients, metadata with
real organization details, and temporary signing artifacts stay outside the
repository.

## Licensing

This repository uses the [MIT License](LICENSE).
