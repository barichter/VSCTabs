# Public Visual Assets

All files in this directory are original to the repository or are instructions
for producing a separately reviewed capture. They do not contain third-party
branding art, real project names, usernames, paths, window contents, or account
data.

## Asset manifest

| Path | Type | Publication status |
| --- | --- |
| `logo.svg` | Original SVG logo candidate | Optional; review before repository metadata use. |
| `social-preview.svg` | Original 1280 by 640 SVG concept | Optional illustration only; not a screenshot or a replacement for the live capture. Export to an approved raster only after separate review. |
| `product-overview.svg` | Original synthetic UI concept | Illustration only; it must never be described as a software screenshot. |
| `capture-runbook.md` | Capture contract and privacy checklist | Active maintainer runbook. |
| `code-window-tabs-live.png` | Real capture | **Captured and independently approved.** It shows synthetic Demo Web, Demo API, and Demo Docs tabs in a real VS Code Stable window. |

The SVG files include titles and descriptions. README alt text identifies the
illustration honestly. Review renderings for contrast, clipping, and privacy
before using them in repository metadata or a release.

## Required real-capture gate

A real representative image or short GIF blocks publication until it has been
captured from a live, reviewed Windows 11 build and completed the
[capture runbook](capture-runbook.md). The capture must be added to this
manifest with:

- exact file name, dimensions, format, byte hash, and capture date;
- the release tag/commit and executable SHA-256 used;
- Windows 11, Visual Studio Code, and VSCTabs versions;
- tested Stable/Insiders or synthetic-window context;
- the captured scenario and any motion shown; and
- privacy, crop, metadata, and independent review results.

If live desktop validation is unavailable, leave the real-capture row as
**MISSING** and do not claim that the illustration is representative product
evidence.

## Capture evidence

- File: `code-window-tabs-live.png`
- Dimensions: 1267 by 640; format: PNG; size: 18,367 bytes.
- Capture date: 2026-12-18; operator: Copilot.
- Candidate commit: `6db4c21688241de710822d41b53c09560b298771`.
- Candidate executable SHA-256:
  `A7D28E11787F3E86FF2762758FB023919A71A85F9A99A7107FA856FC1BC55F26`.
- Capture SHA-256:
  `269FBA15154EDC32CD4F6D334B3B055B84E998CB804A5C1A077592CFD4F3830C`.
- Windows 11 Pro Insider Preview build 26220; VS Code Stable `1.151.0`;
  VSCTabs `0.2.11`; capture monitor 1920 by 1200 at 96 DPI (100%).
- Scenario: Demo Web selected; Demo API and Demo Docs also open in separate
  synthetic Stable windows. The crop removes the prior real tab tail, taskbar,
  desktop, account UI, and private paths.
- Privacy inspection: no username, email, private project name, path, token,
  notification, or sensitive editor content is visible. PNG metadata contains
  only standard color and resolution tags.
- Independent reviewer approval: **APPROVE** for the saved image and live UI
  comparison. The reviewer verified dimensions, file size, SHA-256, privacy,
  crop, metadata, readable synthetic labels, and factual alt text. In live
  VS Code Stable `1.151.1`, Demo Web was selected and its editor text and
  Demo API/Docs tab order matched the saved capture. No Insiders behavior is
  claimed.
