# Dallas — Legacy Startup Verifier Migration

**Timestamp:** 2026-12-23T13:33:36.316-06:00
**Execution:** Background (general-purpose)

- **Routing:** Implemented safe auto-migration of exact legacy startup approvals when the fixed app opens manually.
- **Authored scope:** `src/StartupRegistration.cs`, `src/TabStrip.cs`, and documentation; also authored a decision inbox entry and a history update.
- **Outputs:** Manual opening, including normal duplicate Show, conditionally upgrades only the exact prior verifier for the same executable and approved digest; tray startup and read-only checks do not migrate. The current-user store rechecks the sole text Run value and updates the same current/legacy value name and kind in place; same-process writes are serialized, with no unconditional fallback.
- **Outcome:** The coordinator owns final build/test verification for this follow-up; it was not claimed by this state operation.
