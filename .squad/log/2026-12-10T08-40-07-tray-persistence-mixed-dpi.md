# Tray Persistence and Mixed-DPI Session

**Timestamp:** 2026-12-10T08:40:07.753-06:00
**State backend:** worktree

## Report and implementation

The user reported that valid tray-mode startup state was not persisted reliably and that project tabs could be lost during monitor/DPI transitions. Dallas traced the first issue to Run-value validity checks that did not prove the current executable plus `--tray`, and the second to visual-control recreation during DPI layout refresh.

Dallas implemented the fixes in separate commits:

- `a87b60d`: validates, writes, and reads exact current-user tray startup registration while keeping the tray-icon preference independent.
- `86657a3`: preserves project/tab identity and order, derives physical layout and drag metrics from active-window DPI, and cancels stale drags during display-DPI reconciliation.

Focused native tests cover isolated registry read/write behavior, current/legacy mutex ownership, tray persistence, physical DPI geometry, layout transitions, and window movement.

## Audit and commands

Kane completed the startup/mixed-DPI test-gap audit and is reviewing and validating both commits. The relevant repository entry points are `build.cmd` and `test.cmd`; commit inspection used `git show` with explicit commit IDs, and this Scribe pass used `git diff --check`. A complete post-implementation Kane command transcript is not yet available, so validation remains open.

## Manual-only gates

- Real sign-out/reboot confirmation for tray startup persistence.
- Physical movement between monitors with different display DPI, beyond the automated same-DPI and layout-transition coverage.

## State health

- `.squad\decisions.md`: 9,216 bytes before; 19,481 bytes after merge.
- Decision inbox: 9 physical files before; 8 authorized decision entries processed; `.gitkeep` remains.
- Histories: 6 checked; the largest was 2,458 bytes before and 2,665 bytes after. No file required the 15 KB summarization gate, and 0 histories were summarized.
- Decision archive: not required; the 9,216-byte pre-check and 19,683-byte projected merge remained below 20,480 bytes, and the 51,200-byte hard limit was clear.
- Product files and feature commits are untouched by the Scribe state operation.
