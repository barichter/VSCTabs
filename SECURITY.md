# Security Policy

## Reporting availability

Private vulnerability reporting is **enabled** for this public repository. Use
[Report a vulnerability](https://github.com/barichter/VSCTabs/security/advisories/new).
GitHub requires sign-in. The repository owner has administrator access to the
repository's security advisories; no synthetic vulnerability report was
submitted to test notifications.

Do **not** open a public issue, pull request, or discussion with vulnerability
details. Do not send a report, credentials, exploit evidence, or private project
data to an assumed contact or any other page.

Include only the non-secret information needed to reproduce and assess the
issue:

- the affected VSCTabs version or source commit;
- Windows and Visual Studio Code version and edition;
- monitor/DPI setup when relevant;
- the smallest reproduction sequence;
- expected and observed behavior; and
- the impact you believe is possible.

Do not include passwords, access tokens, private keys, credentials, personal
file paths, project names, or sensitive window contents. Replace private labels
with synthetic examples and describe attachments before uploading them.

## Maintainer verification

The operational route was verified without submitting a synthetic vulnerability:

- [x] Enable GitHub private vulnerability reporting and verify that GitHub
      reports it as enabled.
- [x] Verify the repository-specific reporting URL and owner administrator
      access to security advisories without entering vulnerability details.
- [ ] Exercise notification delivery separately if a maintainer needs to
      confirm notification preferences; no test report was submitted here.

GitHub's [private vulnerability reporting instructions](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/configure-vulnerability-reporting/configure-for-a-repository)
describe the public-repository requirement and the reporting form.
The repository includes a privacy-safe custom form at
`.github/VULNERABILITY_REPORT.yml`.

## Supported versions

VSCTabs is pre-1.0 and maintained on a best-effort basis. There is no
security-response service-level agreement.

| Version | Support |
| --- | --- |
| `v0.2.11` / current 0.2.11 source candidate | Best-effort assessment and fixes when maintainers have capacity |
| Earlier releases | Not supported |

Windows 11 and the system .NET Framework 4.x runtime are part of the supported
environment. Issues in Windows or Visual Studio Code itself may need to be
reported to those upstream maintainers; integration concerns affecting this
utility can use the private project channel above.

## Response and disclosure

The maintainer can review private reports through the verified channel. No
response time, fix, bounty, or coordinated-release date is guaranteed. Keep
exploit details private until the maintainer agrees that disclosure is safe and
GitHub shows any advisory as public.

For ordinary bugs and usage questions, use the
[support scope](https://github.com/barichter/VSCTabs/blob/main/SUPPORT.md)
instead. Public support is not a substitute for private vulnerability
reporting.
