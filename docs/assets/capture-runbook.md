# Privacy-Safe Product Capture Runbook

The current repository uses original SVG illustrations rather than a captured
desktop. The real representative capture is **missing**, and that omission is an
explicit publication gate. If a maintainer captures a real product image or
short demo, use this runbook and commit the result only after live-UI and
privacy review. Never relabel an SVG illustration or staged mockup as a
screenshot.

## Capture contract

The accepted deliverable is one `code-window-tabs-live.png` or
`code-window-tabs-live.gif` created from an actual running, reviewed
`CodeWindowTabs.exe`. It must show at least one visibly selected project tab and
a real Visual Studio Code window. A short GIF may also show tab selection or
release/reinclude, but every frame must pass the same privacy checks.

Required evidence recorded in `README.md`:

- release tag/commit and executable SHA-256;
- capture date and operator;
- Windows 11 and VS Code Stable/Insiders versions;
- display scaling and monitor arrangement;
- exact scenario, start/end state, and any simulated input;
- dimensions, format, file size, and final asset SHA-256;
- privacy review, metadata review, and independent reviewer approval.

If any capture evidence or live behavior cannot be established, stop and leave
the asset status as **MISSING**. Do not create a synthetic software screenshot,
trace an illustration over a live frame, or edit a concept SVG until it resembles
the captured product.

## Create a synthetic demo

1. On a clean Windows 11 user profile, create three empty workspaces named
   **Demo Web**, **Demo API**, and **Demo Docs**.
2. In each workspace, create only synthetic text with no company, customer,
   account, repository, or machine information. Do not open the maintainer's
   real project or home directory.
3. Use separate Visual Studio Code Stable windows. Use simple, non-sensitive
   README content and no terminal, extension account, chat history,
   notification, secrets panel, or recent-files list.
4. Start the reviewed build and allow all three windows to enroll. Select
   **Demo Web** for the default composition.
5. Use one capture at 100% display scaling for discovery copy. Record any
   mixed-DPI or multi-monitor example as a separate, specifically labeled
   validation asset rather than as the default product image.

## Compose and capture

- Capture only the Code Window Tabs strip and enough of the generic editor to
  show what selecting a project controls.
- Keep project labels synthetic and readable.
- Exclude the Windows taskbar, notification area, account avatar, desktop
  wallpaper, clock, chat, terminal, Explorer path, title-bar path, and browser
  chrome whenever possible.
- Prefer a 1280 by 640 or 1600 by 900 PNG with a neutral background and no
  transparent desktop fragments.
- For a short motion demo, stage tab selection, release/reinclude, and a single
  launch action in that order. Stop the demo before any file picker or account
  control appears.

## Privacy review

Before committing any captured media:

- Inspect the entire frame, including corners and antialiasing around clipped
  text.
- Confirm that no username, email, computer name, private project path, real
  project title, notification, source, token, key, or customer content appears.
- Crop or obscure with an opaque replacement; do not rely only on blur or
  low-resolution redaction.
- Use synthetic labels if replacing text, and make the replacement visually
  consistent without implying an unobserved state.
- Review the file metadata and remove comments, thumbnails, GPS/location data,
  author names, or tool-specific private fields.
- Keep the editable source or reproducible capture notes with the asset.

## Publication acceptance checklist

- [ ] The capture was made from a real reviewed executable, with its version and
      checksum recorded.
- [ ] Stable or Insiders and every shown control were exercised successfully in a
      live interactive Windows 11 session.
- [ ] Every still frame or GIF frame shows only synthetic, privacy-reviewed
      content.
- [ ] The complete-frame, crop, and metadata review passed.
- [ ] `docs/assets/README.md` records the evidence and hashes above.
- [ ] An independent reviewer compared the media with the actual live UI and
      approved its factual alt text.
- [ ] No unverified SVG, mockup, or concept illustration is labeled or implied to
      be the real-capture evidence.

## Publish safely

Write factual alt text that identifies a real capture as a capture and lists its
synthetic content. Do not call a vector illustration or staged concept a
screenshot. GitHub social previews require an approved raster image; inspect the
rendered file after export and before any separately approved upload.

Until every checklist item passes, the real representative-capture gate remains
open. `product-overview.svg` and `social-preview.svg` are only original visual
concepts and cannot close it.
