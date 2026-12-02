# ShellInterop.JumpList

Windows-only Jump List Tasks publisher targeting `net10.0-windows`; depends on `ShellInterop.Core >= 0.2.0-preview.2` (a NuGet minimum-version dependency, restored transitively). This is a pre-release (`0.2.0-preview.5`, in release preparation and not yet published; the latest published version is `0.2.0-preview.4`); the minimum Core version stays `0.2.0-preview.2` (the published Core, unchanged). Publishing the package is not a legal clearance, and is separate from distributing an application that uses it. Earlier internal Core builds numbered `0.1.0-preview.1` included the JumpList types and were never published on NuGet.org. Add a reference to this package and rebuild when migrating from that earlier Core code. The namespace remains `ShellInterop.Core.JumpLists`, but binary compatibility is not guaranteed.

Supports Tasks, one or more custom categories (`JumpListDefinition.FromEntriesWithCategories`, `Categories`; `Category` is the single-category view) with removed-destination protection (Fake-tested; real Shell: SHELL-JL-05 single category, SHELL-JL-07 multiple categories, conditional PASS), apply/delete results and safe publisher shutdown. Separators are supported; Recent/Frequent are not implemented. Split-assembly real Shell regression passed without separators (SHELL-SPLIT-02); separators inside `TasksFallback` are real-Shell confirmed (SHELL-JL-07). MIT license; see LICENSE and the repository's rights-review notes.

Packing the JumpList project with the old `0.1.0-preview.1` version remains blocked by a guard (the old Core lacks the split internals); the current source versions (JumpList `0.2.0-preview.5`, Core `0.2.0-preview.2`) pack. For local tests of other versions, pass the same `-p:Version=...` to both projects and do not publish it.

Use `JumpListDefinition.FromEntries(appId, [JumpListEntry.ForTask(taskA), JumpListEntry.Separator(), JumpListEntry.ForTask(taskB)])` for mixed ordered entries. The existing task-only constructor remains valid. `Entries` is authoritative and `Tasks` excludes separators; RequestedTaskCount excludes separators (published `0.2.0-preview.4` also rejects more than 100 tasks; the next candidate `0.2.0-preview.5` has no library-imposed count limit, see "Breaking change" below). Entry-based error indices count all entries. Windows ignores leading/trailing separators and suppresses adjacent duplicates; the library preserves the supplied sequence. BeginList minimum slots exclude separators and headers only up to four, and additional ones can reduce displayed destinations. Real Shell: separators inside `TasksFallback` were confirmed with this library (SHELL-JL-07); a standalone test application using this library's public API also confirmed separator display (SHELL-JL-02). Other layouts are not verified.

## Changes in 0.2.0-preview.2

Compared with `0.2.0-preview.1` (the previously published version):

- **BeginList slot-aware planning.** `ApplyPlannedAsync` with `JumpListPlanner` / `JumpListPlanContext` (`BeginListSlots`, `Phase`: `Initial` / `PrivacyFallbackRetry`); see "Choosing items from the BeginList slot count". New `JumpListApplyStatus.PlanFailed` and `JumpListFailurePhase.PlanGeneration` report a planner that threw or returned null / an unusable definition (nothing is committed).
- **Automatic fallback separators can be turned off.** `JumpListDefinition.AutoSeparateTasksFallback` (default `true`) and `WithAutoSeparateTasksFallback(bool)`. With `false`, the publisher inserts no separator of its own between the fixed Tasks and a `TasksFallback` block (or between fallback blocks); separators you put explicitly in `Entries` or in a fallback list are always kept.
- **Same-command check removed for fallback tasks.** A `TasksFallback` task that has the same path and arguments as an ordinary Task or another fallback task was rejected by validation (`Fallback.Invalid`) in 0.2.0-preview.1; it is now accepted. Passing validation is not a statement about what Explorer displays for duplicate commands; that is separate and not guaranteed.
- **Release build path normalization.** The DLL's CodeView PDB path no longer contains a local absolute path (see the repository's `scripts/Pack-Release.ps1`).

Notes for planned publication:

- `BeginListSlots` is the value the Shell reports from `BeginList`; it does not guarantee how many items Explorer actually shows.
- The planner runs synchronously on the dedicated STA worker while the COM session is open; keep it fast and do not call the same publisher from it.
- When BeginList is called again (privacy fallback retry), the planner is called again and plans with the new session's information.

### Compatibility notes (0.2.0-preview.1 to 0.2.0-preview.2)

This is a preview and complete backward compatibility is not promised. Specifically:

- `ApplyAsync` is kept; its contract is unchanged.
- The integer values of the published `JumpListApplyStatus` members are fixed explicitly and unchanged; `PlanFailed` is appended with a new value (14). `JumpListFailurePhase.PlanGeneration` is appended after the existing members. Code that stores these enums as integers keeps working.
- `IJumpListPublisher` gained a member, `ApplyPlannedAsync`. External implementations or test doubles of `IJumpListPublisher` must add it, and binaries compiled against `0.2.0-preview.1` that implement the interface need to be rebuilt. No adapter interface or default implementation is provided.
- Fallback tasks that were rejected before (same command as another task) are now accepted.

## Icon location

The library sets each task's icon with `IShellLink::SetIconLocation` (`IconResourcePath` / `IconResourceIndex`). A success HRESULT only means the API accepted the value: it does not guarantee that the resource exists, that the index is right, or that the intended icon is displayed (in verification, `SetIconLocation` returned `S_OK` for a nonexistent path and an empty string). If it returns a failure HRESULT, the current implementation stops creating that link; `ApplyAsync` normally returns `TaskCreationFailed` with `FailurePhase = CreateTask` and the HRESULT, and the update is aborted with `AbortList`. The library does not publish the link without an icon, re-create it, or choose a substitute icon; no evidence was collected that continuing with the failed COM object is safe, so this is a design limitation of the current release. The calling application chooses the icon resource, handles icon-retrieval failures (for example by picking its own substitute), and checks the apply result. By default (`RequireExistingFiles = true`) an empty or nonexistent `IconResourcePath` is rejected before any COM call. See the repository README ("Icon location: what the library does and does not guarantee") for details and Microsoft links.

## Custom category and removed-destination tracking (SHELL-JL-04)

**Real Shell status.** The behaviour below is covered by Fake tests; real-Shell checks cover a single category (SHELL-JL-05) and multiple categories with removed-destination tracking and the privacy-setting `E_ACCESSDENIED` fallback (SHELL-JL-07, conditional PASS). SHELL-JL-08 (conditional PASS) added real-Shell checks of removed destinations after Explorer restart and a later-category `E_ACCESSDENIED` induced by changing the privacy setting mid-transaction. Not verified: a naturally occurring later-category `E_ACCESSDENIED`, empty-Tasks clearing, OS restart, other Windows builds. Fake-test results are not real-Shell results.

Registration success does not mean the Shell displays every destination: it limits the displayed count, and the `JumpListItems_Maximum` registry value changes that count. Put important destinations in the first categories; see the repository README ("Displayed destination count") for the observed behavior and its limits.

`CommitList` discards the Shell's removed-destinations list, even for a Tasks-only Apply. To avoid silently losing a user's "remove from this list", use `JumpListDefinition.FromEntries(appId, entries, category, tracking)`:

- `JumpRemovedDestinationTracking` (opt-in, independent of the category): `ExcludedDestinationKeys` and `MatchOnly` (identities recognised but not displayed, e.g. hidden groups or previously registered items). With tracking on, the removed list is read on every Apply, with or without a category.
- `JumpCategoryDefinition`: `Name`, `Destinations` (`JumpDestinationDefinition`: stable `Key` + link) and optional `TasksFallback`. **A category without tracking is a validation error (`Tracking.Required`)**; once a category has ever been used, Tasks-only Applies must keep passing tracking (with an empty category or `MatchOnly`), otherwise removals are consumed unnoticed.
- Matching uses only Arguments (Ordinal) and path (OrdinalIgnoreCase), never display names or order. Arguments and Keys must be unique across destinations and `MatchOnly`. A link whose Arguments match but whose path differs is `Ambiguous` (Apply stops) unless the definition sets `PathPolicy = AllowArgumentsOnly`, i.e. the caller asserts the Arguments are a stable identifier unique to its app. The library hard-codes no argument format.
- Classification in `RemovedDestinations`: `Matched`, `Foreign` / `ForeignItem` (reported, do not block), `Unreadable` / `Ambiguous` (block). A readable link that matches nothing is `Foreign`, so register former items in `MatchOnly` if they must be protected.

Flow ("detect -> abort -> caller persists -> apply again"):

1. If a `Matched` removal is not in `ExcludedDestinationKeys`, the library calls `AbortList` and returns `RemovedDestinationsPending`. **Nothing is committed** (`ShellState = Unchanged`, `Succeeded = false`, `Error = null`). Pending is not Success.
2. **Persisting the keys is the caller's responsibility** (the library stores nothing). Save every `Matched` key with `AlreadyExcluded == false`, and only then add them to `ExcludedDestinationKeys`. Never pass unsaved keys.
3. **Apply again** after saving. Excluded destinations are never appended again.
4. `RemovedDestinationUnidentifiable`: an element was unreadable or ambiguous (or the list could not be read); aborted, nothing committed, the removed list is kept.

AppendCategory: only `E_ACCESSDENIED` (privacy setting/policy) is tolerated. With no `TasksFallback` the category is omitted (`CategorySkipped`); with one, the caller's explicit static entries are added to Tasks (`TasksFallback`). Destinations are never converted automatically, keyed fallback entries (`JumpListEntry.ForKeyedTask`) are dropped while excluded, fallback tasks with the same path and arguments as an ordinary or another fallback task are not rejected by the library (Windows display of identical commands is not guaranteed for every Shell version; the separate destination, key, and removal-history validations remain), and separators are trimmed/merged inside the block (one separator is inserted after ordinary tasks). Do not put history-derived items in the fallback; the Windows privacy setting is never changed. Any other failing HRESULT aborts (`CategoryAppendFailed`). Each Apply tries AppendCategory again.

Result fields: `EffectiveDisplayMode` (set on success only: `TasksOnly`, `CategoryAndTasks`, `CategoryEmpty`, `TasksFallback`, `CategorySkipped`), `FallbackReason`, `RemovedDestinations`. They describe COM results, not what Explorer shows.

`JumpListEntry` is an API input model, not a persistence format; persist application data separately and reconstruct entries with the factories.

### Complete privacy-fallback Tasks and committed Tasks (new in 0.2.0-preview.3; not in 0.2.0-preview.2)

`JumpListDefinition.PrivacyFallbackEntries` / `WithPrivacyFallbackEntries(entries)` let the caller supply a complete, ordered replacement for the whole Tasks list that is used only when `AppendCategory` fails with `E_ACCESSDENIED`. `JumpListApplyResult.CommittedTasks` returns the Tasks the library committed. Both are additive; existing signatures, enum values and the behaviour without `PrivacyFallbackEntries` are unchanged.

| `PrivacyFallbackEntries` | Meaning on E_ACCESSDENIED |
| --- | --- |
| `null` (default) | Unspecified: the existing fallback (ordinary `Entries`, then each category's `TasksFallback`, with `AutoSeparateTasksFallback`). |
| non-empty | Specified: this list alone is published; ordinary `Entries` and category `TasksFallback` are not added. Combining it with a category `TasksFallback` is a validation error (`FullFallback.CategoryFallbackConflict`). |
| empty | Explicitly empty: no Tasks are created, `CommitList` still runs and clears the Tasks (`CategorySkipped`). Never treated as unspecified; ordinary entries are not revived. |

- **Normal publication** (no E_ACCESSDENIED) ignores it entirely: same entries, order and COM calls; it is never merged into ordinary Tasks and never switches the call to Tasks-only.
- **First category denied**: the current session is reused (no `AbortList`, no second `BeginList`, no retry planner call); the removed list already read is applied. **A later category denied**: `AbortList` must succeed, then `BeginList` again, the removed list is re-read and re-classified, and the planner is called with `JumpListPlanPhase.PrivacyFallbackRetry`. Categories are not re-appended and nothing is committed in between.
- **Re-planning**: the definition adopted for that session decides. A retry planner that returns a definition without `PrivacyFallbackEntries` gets the existing (unspecified) behaviour; the initial plan's list is not reused. With `ApplyAsync` (no planner) the definition's own value is used in both paths.
- **Exclusion and separators**: keyed entries (`JumpListEntry.ForKeyedTask`, Key of a destination or `MatchOnly`) whose Key is excluded are dropped from a complete or per-category fallback list (also keys that exist only in the full fallback; ordinary `Entries` only with `ApplyTaskEntryExclusion`, new in `0.2.0-preview.4`, see below); then leading, trailing and consecutive separators are removed. Order is kept, nothing is added or reordered, and `AutoSeparateTasksFallback` does not apply. Duplicate commands are not newly restricted; the count is not limited by the library in the next candidate `0.2.0-preview.5` (published `0.2.0-preview.4` accepts at most 100 tasks, separators excluded, as for ordinary Tasks).
- **`CommittedTasks`** (`IReadOnlyList<JumpListEntry>?`): non-null only when `Status == Success`, i.e. `CommitList` succeeded. It is the list given to `AddUserTasks` after planning, exclusion, normalization and fallback (separators included). A non-null empty list means a successful commit with no Tasks. `null` means not determined (validation/begin/plan/add-tasks failure, `AbortFailed`, pending removals, `CommitFailed`, unknown state, cancellation): do not treat it as the Shell's content. It is an immutable snapshot, never the requested `Entries`. It is what the library committed, **not** proof of what Explorer displays: `VisuallyConfirmed` stays `false`. `RequestedTaskCount` is unchanged. After a failed or unknown commit the library never re-issues or commits again.

```csharp
var open = new JumpTaskDefinition { Title = "Open", ApplicationPath = exe, Arguments = "--open", IconResourcePath = exe };
var settings = new JumpTaskDefinition { Title = "Settings", ApplicationPath = exe, Arguments = "--settings", IconResourcePath = exe };
var common = JumpListEntry.ForTask(new JumpTaskDefinition { Title = "Common", ApplicationPath = exe, Arguments = "--common", IconResourcePath = exe });

var definition = JumpListDefinition.FromEntriesWithCategories(appId,
        [JumpListEntry.ForTask(open), common],                     // normal Tasks: ..., Common
        [category], tracking)
    .WithPrivacyFallbackEntries([
        JumpListEntry.ForKeyedTask("item-1", item1Link), JumpListEntry.Separator(),
        JumpListEntry.ForTask(settings), common]);                  // fallback Tasks: ..., Common

var result = await publisher.ApplyAsync(definition);               // or ApplyPlannedAsync(definition, planner)
if (result.Succeeded)
{
    foreach (var e in result.CommittedTasks!) { /* e.IsSeparator, e.Task */ }
}
```

**Real Shell observations (Windows 11, development build of this source, not the nupkg itself; the packed package has not been used for a real-Shell check):**

- Verified on a real Shell: normal publication with two categories plus Tasks; a real `E_ACCESSDENIED` on the first `AppendCategory` followed by the complete fallback in the same session; common commands at the end of both normal and fallback Tasks; exclusion of deleted entries and separator normalization; returning to normal publication (representative items launched); and the legacy fallback (`PrivacyFallbackEntries == null`). `CommittedTasks` matched what Explorer showed in these runs, which is an observation and not a guarantee.
- **Not tested on a real Shell:** denial on a later category (the `AbortList` / re-`BeginList` / `PrivacyFallbackRetry` path). It is covered by Fake tests only.
- **Empty list:** `CommitList` succeeded without calling `AddUserTasks`; `CommittedTasks` was non-null with `Count == 0`; the app-defined Tasks disappeared from Explorer while OS-provided items remained. `Display` was `CategorySkipped`, which matches the current implementation (the category was omitted after `E_ACCESSDENIED`); it is recorded as observed behaviour, not as a promise about future values.
- **Removal tracking:** while the privacy setting was restricting the list, `ReadRemoved` returned 0 in this environment. Deleted entries stayed excluded from the fallback because the application had persisted the exclusion keys read **before** the restriction. Do not assume the OS returns removal history while restricted; keep the existing removal tracking and persistence contract. With `BeginListSlots = 10`, a 12-entry list including separators was displayed; this is an observation, not a general Tasks display limit.

**Compatibility note:** the changes described in this section (made in `0.2.0-preview.3`) removed or changed no existing public signature relative to the published `0.2.0-preview.2`. This package (`0.2.0-preview.5`) is not fully backward compatible: it removes three public constants, see "Breaking change: item-count limits removed" below. `JumpListApplyResult` is a `record` with compiler-generated members, so `CommittedTasks` also takes part in value equality, `GetHashCode` and `ToString` (like the other collection properties, list members compare by reference). Additive API compatibility is not the same as an unchanged result type.

### Breaking change: item-count limits removed (included in this package, 0.2.0-preview.5; NOT in the published 0.2.0-preview.4)

Breaking change: The legacy item-count limit constants `ShellInterop.Core.JumpLists.JumpListValidator.MaxTasks`, `MaxDestinations`, and `MaxMatchOnly` (all `public const int`) have been removed along with the library-imposed count limits. Consumers referencing these constants must update their source code and remove any obsolete assumptions about library-imposed item-count limits. Code compiled against `0.2.0-preview.4` may have the old constant values embedded (they were `const`) and must be recompiled.

Windows Shell remains responsible for accepting or rejecting submitted entries and determining what is displayed. This change does not guarantee unlimited registration or display capacity; the maximum the Shell accepts has not been investigated. `BeginListSlots` is not a registration limit. The validation codes `Tasks.TooMany`, `Category.TooMany` and `Tracking.TooManyMatchOnly` are no longer produced. String-length limits and the other input checks are unchanged. Verified with a fake Shell only (no real Shell check). See SHELL-DD-001 in the repository's `docs/DESIGN-DECISIONS.md`.

### Re-publishing committed Tasks as ordinary entries (new in 0.2.0-preview.4; not in 0.2.0-preview.3)

**Included in this package (`0.2.0-preview.4`); not in the published `0.2.0-preview.3`.** `JumpListDefinition.ApplyTaskEntryExclusion` (default `false`) and `WithTaskEntryExclusion(bool)` are additive.

- **Default `false`** keeps the `0.2.0-preview.3` behaviour exactly: ordinary `Entries` are published as given. Keys are kept (and reported in `CommittedTasks`) but do not exclude anything; separators are not changed.
- **`true`** applies to the ordinary entries that are actually published the same two steps a complete fallback list already gets: entries made with `JumpListEntry.ForKeyedTask` whose Key is in `ExcludedDestinationKeys` are dropped, then leading, trailing and consecutive separators are removed. Keyless entries are never dropped; order and launch attributes are kept. With no excluded Keys (or no tracking) only the separator normalization applies. It does not relax any validation.
- **Scope:** Tasks-only publication, ordinary Tasks of a normally published category list, and the ordinary part of the existing per-category `TasksFallback` session. A selected `PrivacyFallbackEntries` list is published as before (always excluded and normalized) whatever this flag says, and ordinary entries are never mixed into it. A planner's returned definition decides for its own session (`Initial` and `PrivacyFallbackRetry` independently).
- **Keys are logical identifiers owned by your application.** The library does not store them in the Shell. This option adds **no** removal tracking for ordinary Tasks: Windows may not report removals of Tasks, and the removed-destination list is still matched only against category destinations and `MatchOnly` (existing rules, `RemovedDestinationsPending` contract unchanged: persist, then Apply again; nothing is committed while pending). Persisting `ExcludedDestinationKeys` is the application's responsibility.
- **All excluded:** the transaction still commits without `AddUserTasks`; `CommittedTasks` is a non-null empty list.
- `CommittedTasks` is what the library committed, not what Explorer shows (`VisuallyConfirmed` stays `false`).
- **Verification scope:** the Release suite of 286 automated tests passed. A development build of the source (not the nupkg) was checked on a real Shell for: a complete replacement list, saving and restoring it after a restart, stored exclusion Keys with separator normalization, an empty list when everything is excluded, unchanged behaviour with the flag `false`, and `MatchOnly` / `RemovedDestinationsPending` with real Windows removal information. A later-category denial and retry (G07) was not tested on a real Shell (Fake tests only), the `AddUserTasks` input was measured independently by count only, and no packed nupkg has been used for a real-Shell check. Windows is not guaranteed to report removals of ordinary Tasks.

```csharp
// 1-2. a complete fallback list succeeded; keep what was committed
var committed = firstResult.CommittedTasks!;
// 3. the application saves it (its own format) and reads it back as ordered items: separator | key? + JumpTaskDefinition
// 4. rebuild ordinary entries without a category, using only public factories
var rebuilt = saved.Select(i => i.IsSeparator ? JumpListEntry.Separator()
    : i.Key is { } k ? JumpListEntry.ForKeyedTask(k, i.Task) : JumpListEntry.ForTask(i.Task)).ToArray();
// 5-6. opt in; persisted exclusion keys and the former identities (MatchOnly) that Windows may still report
var tracking = new JumpRemovedDestinationTracking { ExcludedDestinationKeys = persistedKeys, MatchOnly = formerIdentities };
var replay = JumpListDefinition.FromEntries(appId, rebuilt, category: null, tracking).WithTaskEntryExclusion(true);
// 7. ApplyAsync(replay), or ApplyPlannedAsync(candidates, ctx => replay)
var result = await publisher.ApplyAsync(replay);
// 8. Pending: persist the Matched keys (not AlreadyExcluded), add them to persistedKeys, rebuild and Apply again
if (result.Status == JumpListApplyStatus.RemovedDestinationsPending) { /* persist, then repeat 6-7 */ }
// 9. on success the new snapshot
else if (result.Succeeded) { var now = result.CommittedTasks!; }
```

### Choosing items from the BeginList slot count

`ApplyPlannedAsync(candidates, planner)` runs the usual BeginList..CommitList transaction, but calls `planner(JumpListPlanContext)` after BeginList succeeded, so the caller can choose what to publish from `context.BeginListSlots` (the `pcMinSlots` value returned by `ICustomDestinationList::BeginList`, passed through unchanged; 0 stays 0). The value is reported by the Shell; it is not a guaranteed number of displayed rows (pins, Tasks, categories, display state and settings also matter) and it can differ between sessions. The library subtracts or reserves nothing; reserving control tasks, ordering and selection are the caller's decisions.

`candidates` supplies the AppUserModelId, the removed-destination tracking and all identities that may show up in the removed list (include every destination the planner may choose from). The planner returns the definition to publish, or null / throws to abort without committing (`PlanFailed`). If AppendCategory fails with E_ACCESSDENIED after an earlier category succeeded, the session is aborted, BeginList is called again and the planner is called again (`Phase = PrivacyFallbackRetry`) with the new session's slot count. The planner runs on the STA worker while the COM session is open: keep it synchronous and fast, and do not call the same publisher from it. `JumpListApplyResult.BeginListSlots` records the value of the last successful BeginList (null if none).

```csharp
var result = await publisher.ApplyPlannedAsync(allCandidates, ctx =>
{
    int budget = (int)Math.Max(0, (long)ctx.BeginListSlots - reservedByCaller);
    return BuildDefinitionFor(budget, ctx.Phase);   // caller-owned selection logic
});
```