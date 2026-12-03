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
| `code-window-tabs-live.png` or `code-window-tabs-live.gif` | Expected real capture | **MISSING — unresolved publication gate.** Do not substitute an SVG, staged mockup, or fabricated image. |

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
- Windows 11, Visual Studio Code, and Code Window Tabs versions;
- tested Stable/Insiders or synthetic-window context;
- the captured scenario and any motion shown; and
- privacy, crop, metadata, and independent review results.

If live desktop validation is unavailable, leave the real-capture row as
**MISSING** and do not claim that the illustration is representative product
evidence.
