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
| Target version | `0.2.0-preview.5` (published; `0.2.0-preview.4` and earlier still have the limits) |
| Release | Published on NuGet.org on 2026-12-03 (JST; 2026-12-02T16:55:15Z). Annotated tag `jumplist/v0.2.0-preview.5` (tag object `63df9053676498c5afce34994c3b09d0cd52873a`) points at the pack-source commit `3a97c88a5437ab790388068e3b6f652f8e15e081` (implementation commit `675cc9f128580c4ddb86e04e52d38dd0cb3e627d`). GitHub Prerelease created (no assets). The tag is never moved to a later documentation commit |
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

- Implemented and committed for `0.2.0-preview.5` (commit subject: "feat(jumplist)!: remove library-imposed item count limits"), officially published on NuGet.org, tagged (`jumplist/v0.2.0-preview.5`) and released as a GitHub Prerelease. The official package was verified after publication (signature, content identity, consumer restore and build); the public API difference from `0.2.0-preview.4` is the removal of the three approved constants only.
- Verified with the fake Shell and unit tests only (items beyond the former limits, MatchOnly beyond 1000, privacy fallback paths, failure injection; Release suite of 295 tests passed). Not verified on a real Windows Shell, including with the official nupkg; the Shell's maximum is not investigated.
- Remaining items (not resolved by publication): resource release under large real-COM lists is not verified; the Shell may reject or limit the display of large lists; the scan cost of very large `MatchOnly` input is not measured; the former G07 real-Shell check is NOT_TESTED (Fake PASS); behavior beyond the former limits is confirmed only within the Fake/Unit range; third-party SDK redistribution has not been reviewed legally.
