# Contributing

VSCTabs is intentionally a small, dependency-free Windows utility. Keep
changes focused, preserve its .NET Framework 4.x and Windows 11 behavior, and do
not add NuGet or other runtime dependencies without a clear project-level need.

Before reporting a problem, review the [support scope](SUPPORT.md) and
[user guide](docs/user-guide.md). Suspected vulnerabilities must follow the
current [security reporting status](SECURITY.md) and must not be submitted in
a public issue.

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

`build.cmd` writes `artifacts\VSCTabs.exe`. `test.cmd` compiles and runs
disposable native-window harnesses, then removes their executables. Both scripts
use warning level 4 and preserve older `csc.exe` compatibility.

The test harness does not require a live VS Code process, but it must run in an
interactive Windows desktop session. It is not a substitute for live VS Code
desktop validation.

Launcher and interaction behavior is split into small helpers with injectable
process, file, directory, and current-user settings boundaries. Do not make
launcher tests depend on a contributor's installed VS Code binaries or modify
real user configuration.

## Change expectations

- Preserve the current-user, single-instance, no-elevation, and no-network
  boundary unless the change explicitly intends to alter it.
- Prefer small, directly testable changes over framework, UI, or architecture
  rewrites.
- Keep source language and APIs compatible with the .NET Framework 4.x
  `csc.exe`.
- Add or update focused native-window tests when behavior changes.
- Keep scripts relative to the repository root. Do not commit generated
  executables, tests, ZIP files, IDE state, or files under `artifacts\`. The sole
  reviewed release binaries are `dist\CodeWindowTabs.exe` for the legacy
  `v0.2.10` artifact and `dist\VSCTabs.exe` for a future VSCTabs release, each
  updated together with `dist\SHA256SUMS.txt`. The legacy checksum is also
  preserved separately in `dist\CodeWindowTabs.SHA256SUMS.txt`.
- Remove machine-specific absolute paths and sensitive data from code, docs,
  logs, media, and issue attachments.
- Never commit `.pfx`, `.p12`, `.snk`, `.key`, private keys, passwords, access
  tokens, client secrets, or credential-bearing environment files.

If a change affects discovery, focus, geometry, DPI, monitors, minimize/restore,
or release behavior, validate on Windows 11 with Visual Studio Code and, when
practical, Visual Studio Code Insiders. Report the exact scenarios exercised in
the pull request.

Launcher changes should cover direct-process startup, Stable/Insiders
deduplication and order, quoted paths with spaces, custom `.exe` validation,
current-user-only persistence, existing-instance handoff, and recoverable
missing/denied executable behavior.

Tab interaction changes should keep click selection, tab-specific right-click,
group drag, and overflow navigation distinct. Reorder tests should cover first,
middle, and last destinations, active identity, cancellation, and released
projects.

## Issues and pull requests

Use the repository's issue forms. For a bug report, include:

- VSCTabs, Windows, and VS Code versions;
- Stable or Insiders edition;
- monitor count, arrangement, and display scaling;
- expected and actual behavior; and
- the smallest reproducible steps.

Do not include credentials, tokens, private project names or paths, file
contents, notification text, or unnecessary window contents. Redact or crop
attachments and replace all project labels with synthetic examples.

For pull requests:

1. Explain the behavior and why the change is needed.
2. Keep the diff scoped to that behavior.
3. Run `build.cmd` and `test.cmd`.
4. Report compiler warnings and any live desktop validation performed.
5. Note validation that was not possible.

Do not use a pull request or public issue for an exploitable security detail.
Follow [SECURITY.md](SECURITY.md).

The maintainer-only package, signing, metadata, and publication checks are in
[docs/maintainers/release-process.md](docs/maintainers/release-process.md).

## Licensing

Contributions to this repository are provided under the [MIT License](LICENSE).
