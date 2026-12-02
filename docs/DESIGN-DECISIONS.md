# Design decisions

This file records design decisions that must be kept in force, separately from the history of changes. Source code shows the present implementation, not which policies are still valid: old code that remains, or an old test that passes, is never a reason to keep or reintroduce something that was decided against. Changing or withdrawing a decision needs the project owner's explicit approval; after approval, update this file and any related markers.

Status values: `ACTIVE` (in force), `RETIRED_PENDING_REMOVAL` (retired, code still present), `RETIRED` (retired and removed). IDs are `SHELL-DD-nnn` and are never reused.

## SHELL-DD-001: Responsibility split with the Windows Shell; no library-imposed item-count limits

| Item | Value |
|---|---|
| Status | `ACTIVE` |
| Decided | 2026-12-03, approved by the project owner |
| Scope | `ShellInterop.JumpList` |
| Retired item | Library-imposed fixed item-count limits that had no basis in a Microsoft API contract and no technical need: 100 tasks (also applied to category and full fallback lists), 100 destinations per category, 1000 `MatchOnly` entries |
| Retired constants | `ShellInterop.Core.JumpLists.JumpListValidator.MaxTasks`, `MaxDestinations`, `MaxMatchOnly` (all were `public const int`). Status: `RETIRED` (declarations and all code references removed) |
| Target version | Next candidate `0.2.0-preview.5` (project version set for release preparation; not packed or published yet; the published version is `0.2.0-preview.4`, which still has the limits) |
| Work ID | SHELL-JL-COUNT-LIMIT-REMOVE01-REV01 |

### Decision

1. The library validates its inputs, builds the right COM objects, passes the right arguments to the Windows Shell, reports the HRESULT, failure phase and Shell state to the caller, manages COM resources and the transaction, and applies only explicitly documented exclusions and normalization.
2. The Windows Shell decides whether submitted items are accepted, any internal registration limit, Shell-specific constraints, and how many items Explorer shows. The library must not guess or redefine the Shell's maximum.
3. A fixed item-count limit with no basis in the Microsoft API contract and no internal technical need is removed, and must not be replaced by another fixed limit, a limit option, an "unlimited" switch, a measurement-only mode, silent truncation, or splitting one list over several commits. `BeginListSlots` is a minimum slot count reported by the Shell, not a registration limit.
4. Genuine technical limits (.NET collections, native type ranges, memory) and the safe handling of numeric conversion remain separate matters.
5. "Count limit removed" never means "unlimited registration or display is guaranteed".

### Kept (not relaxed by this decision)

Required-field, null, string-length (title, arguments, key, category name), path and Key validation; category and fallback consistency checks; the separator contract; `ExcludedDestinationKeys`; `MatchOnly` matching of removed destinations and `RemovedDestinationsPending`; the complete-replacement `PrivacyFallbackEntries` contract; `WithTaskEntryExclusion` (default `false`, explicit opt-in); Initial / `PrivacyFallbackRetry` adoption; the `BeginListSlots` and planner contract; Abort / Commit / retry control; HRESULT, failure-phase and Shell-state reporting; COM resource release; cancellation and exception handling; the `CommittedTasks` success/failure contract.

### Breaking change and compatibility

The owner approved removing the three public constants even though they were public API, because the library is in preview and keeping retired limits as public constants would invite misuse and a later return of the limits. No compatibility constant, alias, `Obsolete` attribute or re-export is kept. This approval covers only these three constants. It must not be reused for any other public API removal, signature change or enum value change, which still need separate approval. The validation codes `Tasks.TooMany`, `Category.TooMany` and `Tracking.TooManyMatchOnly` are no longer produced (codes are strings; no enum changed).

### Why no search for the Shell's maximum

The library does not need to know the Shell's maximum: it passes every valid item and reports what the Shell returns. Probing the maximum would encode an undocumented, version-dependent Windows internal into the library, which this decision rules out.

### Do not restore

Do not reintroduce these limits or constants, in any form, because of public API compatibility, an old README, an old test, or an old release. The published `0.2.0-preview.4` documents the old limits as released behavior only.

### Implementation and verification state

- Implemented and committed for `0.2.0-preview.5` (commit subject: "feat(jumplist)!: remove library-imposed item count limits"; not packed, pushed or released at the time of recording).
- Verified with the fake Shell and unit tests only (items beyond the former limits, MatchOnly beyond 1000, privacy fallback paths, failure injection). Not verified on a real Windows Shell; the Shell's maximum is not investigated.
