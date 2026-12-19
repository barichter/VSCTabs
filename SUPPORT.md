# Support

VSCTabs is a pre-1.0 utility maintained on a best-effort basis. There is
no paid support, uptime commitment, response-time target, or guarantee that a
configuration will be covered.

## Supported environment

Best-effort support is intended for:

- Windows 11 in an interactive desktop session;
- the Windows-provided .NET Framework 4.x runtime;
- current-user Visual Studio Code or Visual Studio Code Insiders top-level
  windows; and
- the current `v0.2.11` source candidate.

Other Windows releases, elevated or cross-user sessions, remote desktops, other
applications, and unusual window managers are outside the guaranteed scope.
Mixed-DPI, multi-monitor, Snap, shutdown/logoff, and unresponsive-window
behavior can depend on Windows and VS Code. The project may ask for
configuration-specific testing rather than promise a fix.

## Before opening an issue

1. Read the [user guide](docs/user-guide.md) and recovery steps.
2. If you used a published ZIP, confirm that it passed the
   `SHA256SUMS.txt` verification procedure. If no GitHub Release is published,
   build from reviewed source and report the checkout commit instead.
3. Restart VSCTabs and reproduce the problem with two synthetic or
   non-sensitive VS Code windows.
4. Check whether the affected window was intentionally released.

Use the
[issue chooser](https://github.com/barichter/VSCTabs/issues/new/choose) for a
reproducible bug or product proposal. Public issues are suitable for behavior
that does not expose credentials or sensitive project information.

## Safe details to include

- VSCTabs version;
- Windows 11 version and build;
- Visual Studio Code version and Stable/Insiders edition;
- monitor count, arrangement, resolution, and scaling percentages;
- whether the session is local, remote, elevated, or using an unusual window
  manager;
- the smallest steps to reproduce; and
- expected and actual behavior, using synthetic project labels.

Do not include credentials, tokens, secrets, private paths, source code, project
names, file contents, notifications, or uncropped screenshots. Crop taskbars,
title bars, address bars, dialogs, and terminal/editor content unless they are
specifically needed and privacy-safe.

## Out-of-scope requests

The project does not provide:

- administrator-side management or cross-user window control;
- grouping for applications other than supported VS Code windows;
- Visual Studio Code extensions or project migration;
- custom enterprise deployment, signing, or incident response;
- a guarantee for every Windows/VS Code preview build; or
- a guarantee of release timing or compatibility with future Windows updates.

For suspected security vulnerabilities, read [SECURITY.md](SECURITY.md) first
and do **not** submit sensitive details in a public issue or to an unverified
channel. Use GitHub's
[private vulnerability report](https://github.com/barichter/VSCTabs/security/advisories/new);
GitHub sign-in is required.
