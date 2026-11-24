# Contributing

Code Window Tabs is intentionally a small, dependency-free Windows utility. Keep
changes focused, preserve its .NET Framework 4.x and Windows 11 behavior, and do
not add NuGet or other runtime dependencies without a clear project-level need.

## Prerequisites

- A Windows 11 desktop session.
- The .NET Framework 4.x reference assemblies and C# compiler. The build scripts
  use the `csc.exe` installed with .NET Framework 4.x.
- Git for source control.

The repository does not require Visual Studio, a `.sln` file, package restore, or
an SDK-style project.

## Build and test

Run both commands from the repository root:

```cmd
build.cmd
test.cmd
```

`build.cmd` writes `artifacts\CodeWindowTabs.exe`. `test.cmd` compiles and runs a
temporary native-window harness, then removes its executable. Both scripts use
warning level 4 and preserve older `csc.exe` compatibility.

The test harness creates disposable WinForms/Win32 windows and does not require a
live VS Code process, but it must run in a Windows desktop session. It is not a
substitute for live VS Code desktop validation.

Interaction and launcher behavior is split into small helpers that the package-free
harness exercises with injectable process, file, directory, and current-user
settings boundaries. Do not make launcher tests depend on the contributor's
installed VS Code binaries or modify their real user configuration.

## Change expectations

- Preserve the current single-instance, no-elevation, no-network behavior unless
  the change is explicitly intended to alter it.
- Prefer small, directly testable changes over framework, UI, or architecture
  rewrites.
- Keep source language and APIs compatible with the .NET Framework 4.x `csc.exe`.
- Add or update focused native-window tests when behavior changes.
- Keep scripts relative to the repository root and do not commit generated
  executables, test binaries, ZIP files, IDE state, or other files under
  `artifacts\`. The sole reviewed release-binary exception is
  `dist\CodeWindowTabs.exe`, updated together with `dist\SHA256SUMS.txt`. All
  other executables and signing material remain untracked.
- Remove machine-specific absolute paths and sensitive data from code, docs, logs,
  screenshots, and issue attachments.
- Never commit `.pfx`, `.p12`, `.snk`, `.key`, private keys, passwords, access
  tokens, client secrets, or credential-bearing environment files.

If a change affects window discovery, focus, geometry, DPI, monitors, minimize or
restore behavior, validate it manually on Windows with both Visual Studio Code
and Visual Studio Code Insiders when practical. Include the exact scenarios that
were exercised in the pull request.

Launcher changes should also be checked for direct-process startup (no shell
command), Stable/Insiders deduplication and order, quoted paths with spaces,
custom `.exe` validation, current-user-only persistence, existing-instance
handoff, and recoverable missing or denied-executable behavior.

Tab interaction changes must keep click selection, tab-specific right-click, group
drag, and overflow navigation distinct. Reorder tests should exercise first,
middle, and last destinations, active identity, cancellation, and released
projects without relying on a live VS Code window.

Side-by-side changes must keep the two-member state explicit and bounded. Exercise
entry validation and 300-pixel panes, focus changes, click exit, shared group
drag/maximize/restore, release and close recovery, external invalidation, rollback
after partial placement, UI menu capture, and ReleaseAll restoration. Do not
expand this into a general tiling engine or add persistence.

## Issues and pull requests

For issues, include Windows and VS Code versions, whether VS Code Insiders is in
use, monitor and scaling details, the relevant controls or window state, expected
and actual behavior, and clear reproduction steps. Do not attach credentials,
tokens, private project paths, or unnecessary personal window contents.

For pull requests:

1. Explain the behavior and why the change is needed.
2. Keep the diff scoped to that behavior.
3. Run `build.cmd` and `test.cmd`.
4. Report compiler warnings and any live desktop validation performed.
5. Note validation that was not possible.

For security-sensitive reports, do not include exploitable details or secrets in
a public issue; contact the repository owner through a private channel.

## Licensing

Contributions to this repository are provided under the
[MIT License](LICENSE).
