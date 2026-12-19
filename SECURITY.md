# Security Policy

## Reporting availability

Private vulnerability reporting is **not yet enabled and verified** for this
repository. There is therefore no operational project endpoint for sensitive
security details, and no repository-approved fallback contact is currently
advertised.

GitHub documents private vulnerability reporting for **public repositories**.
This repository is currently private, so the feature cannot be verified here.
Do not change visibility merely to try the endpoint: obtain separate owner
approval and an administration plan that enables and verifies the route
immediately after visibility changes. Until then, keep reporting unavailable in
all public copy and do not invent a fallback.

Do **not** open a public issue, pull request, or discussion with vulnerability
details. Do not send a report, credentials, exploit evidence, or private project
data to an assumed contact or an unverified page. If the private channel is not
explicitly announced here as enabled and tested, withhold sensitive details
until a verified channel is available.

When private reporting has been enabled and this policy is updated, a report
should include only the non-secret information needed to reproduce and assess
the issue:

- the affected VSCTabs version or source commit;
- Windows and Visual Studio Code version and edition;
- monitor/DPI setup when relevant;
- the smallest reproduction sequence;
- expected and observed behavior; and
- the impact you believe is possible.

Do not include passwords, access tokens, private keys, credentials, personal
file paths, project names, or sensitive window contents. Replace private labels
with synthetic examples and describe attachments before uploading them.

## Maintainer approval and publication gate

Publication preparation is blocked until a maintainer completes all of these
steps:

- [ ] Enable GitHub private vulnerability reporting in repository settings
      under an approved repository-administration plan.
- [ ] Open and verify the repository-specific private-reporting page without
      entering real vulnerability details.
- [ ] Confirm the repository owner receives the test channel and can route it
      without exposing the report publicly.
- [ ] Record explicit approval to advertise that operational path.
- [ ] Update this policy and all public reporting entry points (`README.md`,
      `SUPPORT.md`, `docs/user-guide.md`, the bug-report template, and
      `.github/ISSUE_TEMPLATE/config.yml`) together with the verified URL, then
      rerun the packaged-document and release gates.

GitHub's [private vulnerability reporting instructions](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/configure-vulnerability-reporting/configure-for-a-repository)
describe the public-repository requirement and the reporting form.
The repository includes a privacy-safe custom form at
`.github/VULNERABILITY_REPORT.yml`; it is prepared but not active while this
repository remains private.

Until every item is complete, documentation and issue templates must describe
private reporting as unavailable and must not provide a guessed or fake
fallback.

## Supported versions

VSCTabs is pre-1.0 and maintained on a best-effort basis. There is no
security-response service-level agreement.

| Version | Support |
| --- | --- |
| `v0.2.11` / current 0.2.11 source candidate | Best-effort assessment and fixes when maintainers have capacity |
| Earlier releases | Not supported |

Windows 11 and the system .NET Framework 4.x runtime are part of the supported
environment. Issues in Windows or Visual Studio Code itself may need to be
reported to those upstream maintainers, but integration concerns affecting this
utility cannot use a private project channel until the gate above is complete.

## Response and disclosure

Only after a private channel is enabled and verified will the maintainer begin
reviewing private reports through it. No response time, fix, bounty, or
coordinated-release date is guaranteed. Keep exploit details private until the
maintainer agrees that disclosure is safe and GitHub shows any advisory as
public.

For ordinary bugs and usage questions, use the
[support scope](https://github.com/barichter/VSCTabs/blob/main/SUPPORT.md)
instead. Public support is not a substitute for the unavailable security
channel.
