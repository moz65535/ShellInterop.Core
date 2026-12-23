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

## SHELL-DD-002: Toasts are sent through direct WinRT ABI calls, not through the Windows SDK .NET projection

| Item | Value |
|---|---|
| Status | `ACTIVE` |
| Decided | 2026-12-23, by the project owner's instruction to implement method C of the proof of concept |
| Scope | `ShellInterop.Notifications` |
| Retired item | Use of the Windows SDK .NET projection (`Microsoft.Windows.SDK.NET.dll`, `WinRT.Runtime.dll`) and of a versioned Windows TFM by this library. Status: `RETIRED` in the source |
| Release | Published as `0.1.0-preview.3` on [NuGet.org](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.3) on 2026-12-23 (JST), with tag `notifications/v0.1.0-preview.3` on commit `334cc107ab01b9a3101351252e47fbd4d20c9a6a` and a [GitHub Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.3). The earlier `0.1.0-preview.2` and `0.1.0-preview.1` still use the projection |
| Work IDs | AUT-WINDOWS-SDK-ELIMINATION-POC-01 (proof of concept), SHELL-NOTIFICATIONS-WINRT-ABI-IMPL-01 (implementation), SHELL-NOTIFICATIONS-WINRT-ABI-REVIEW-01 (independent review), SHELL-NOTIFICATIONS-PREVIEW3-RELEASE-PREPARE-01 (release preparation), AUT-SHELL-PREVIEW3-PUBLIC-VERIFY-01 (checks after publication) |

### Decision

1. `ShellInterop.Notifications` calls the WinRT ABI itself: six documented exports of `combase.dll` and the vtables of five public Windows Runtime interfaces. IIDs, class names, slots, P/Invoke declarations and the signatures of `QueryInterface` and `Release` are in `WinRtAbi.cs`. The signatures of the five interface methods are at their calls in `WinRtToastBackend.cs`, so a review has to cover both files.
2. The library targets `net10.0-windows`, like Core and JumpList, and has no NuGet dependency, no native helper DLL and no undocumented API.
3. The public API and its behavior stay as they were: sending, setting read-out, AUMID handling, registration inspection, `Silent`, `LaunchUri`, HRESULTs, and "OS failures are returned, not thrown".

### Why

The projection made every consuming application ship two extra DLLs (about 25 MB) with their own redistribution conditions, for a library that calls five WinRT methods, and forced consumers onto a versioned Windows TFM. Removing the dependency removes both effects at the source. This is a technical decision. It does not establish that any past or future distribution is legally compliant.

### Rules for maintaining the ABI code

A mistake here is not an exception but memory corruption or a process crash, and `catch` does not help. Therefore:

- Take every IID, slot and signature from the SDK IDL or headers, record it in [COM-PROVENANCE.md](COM-PROVENANCE.md), and extend the metadata test in `WinRtAbiTests.cs`. That test checks IIDs, method order and parameter counts, but **not** parameter types; those need a review against the IDL. See "Limits of the tests" below.
- Everything a call acquires is owned by one `WinRtScope` on the calling thread and released in reverse order. Check the HRESULT before taking ownership, and treat success without an object as `E_POINTER`.
- `RoInitialize` is balanced only when it succeeded (`S_OK` or `S_FALSE`). On `RPC_E_CHANGED_MODE` the thread keeps its apartment and there is no `RoUninitialize`.
- Do not cache interface pointers or factories across calls or threads.
- Before a release, compare the packed DLL with the last reviewed DLL over the whole metadata (IL, `calli` and local signatures, P/Invoke definitions, type layout, constants, string literals, references, attributes). Equal IL alone is not enough: IL holds tokens, so a different IID or `calli` signature can hide behind identical IL.
- If the library needs many more WinRT members, or events and callbacks, reconsider embedding a generated projection (CsWinRT) instead of extending the hand-written code. Going back to shipping the projection DLLs needs the owner's approval.

### Basis and verified range

- Proof of concept on one real Windows 11 Pro build 26300 x64 VM, standard user, compared side by side with `0.1.0-preview.2`: all items passed. For the setting read-out this means that both versions returned the same value in every step and that turning the user-wide switch off and on was followed. It does **not** show that the read-out follows the per-app switch: right after that switch was turned off (through its registry value) both versions still returned `Enabled`, and `DisabledForApplication` appeared only in later reads. See "Verification status" in the [README](../README.md).
- This implementation: Release build, 320 tests (295 earlier, 25 new), package validation against `0.1.0-preview.2` (no breaking change), consumer builds. The implementation work found the compiled method bodies identical to the proof-of-concept DLL (IL, exception regions, method signatures and attributes, names of references). The 25 new tests also passed in a 32-bit (x86) process, with a fake notification manager.
- Independent review (separate from the implementation work): all seven function-pointer signatures, six P/Invoke declarations and four IIDs match the SDK files, and the metadata that the comparison above did not cover (`calli` signatures, locals, string literals including the IIDs, P/Invoke entry points and flags, type and field layout, constants, reference versions, custom attributes) is identical too, except for the assembly description and version attributes. On this basis the real-Windows results of the proof of concept are used as evidence; nothing was run again on a real Shell.
- Published package (AUT-SHELL-PREVIEW3-PUBLIC-VERIFY-01): repository signature verified, internal files identical to the pre-publication package except the added signature, and a restore using nuget.org only succeeded (no build). This is not a real-Shell result.
- One known difference: for a payload that is too large, `FailureReason` now contains the system's message text instead of an empty one. The HRESULT (`0x803E0115`) is unchanged. The text is now always derived from the HRESULT (the thread's error-info object is not read), so it may differ from the projection for other failures too. `FailureReason` is diagnostic text, not a contract.

### Limits of the tests

Passing tests do not prove these points. The current values were checked against the SDK files by hand:

- The fake notification manager compares IIDs and class names with the library's own constants, so a wrong constant would not be noticed there. The IIDs are covered by the metadata test. The class name `Windows.UI.Notifications.ToastNotificationManager` is covered by no test.
- Parameter types of `Show`, `get_Setting` and `CreateToastNotifierWithId` are exercised only against the fake.
- The fake's slot 6 always takes three parameters, although `LoadXml` and `Show` pass two. The x86 run still passed, so it does not prove that the argument counts match.
- The concurrency test gives every call its own backend. One shared instance was exercised only in the proof of concept (8 threads).

### Open points

- Microsoft's documentation is inconsistent about `Windows.Data.Xml.Dom.XmlDocument`: [one page](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/winrt-api-desktop-app-support) lists it among the classes that need package identity (and says the list might not be comprehensive), while the [Win32 instructions for desktop toasts](https://learn.microsoft.com/en-us/windows/win32/shell/quickstart-sending-desktop-toast) use it with only a Start menu shortcut and an AUMID (both read on 2026-12-23). It works without package identity in every check so far. The same class was used through the projection, so this is not a new condition. Which page is authoritative is not settled.
- That `RPC_E_CHANGED_MODE` must not be balanced follows from its being a failure code. The [documentation](https://learn.microsoft.com/en-us/windows/win32/api/roapi/nf-roapi-roinitialize) asks to balance each *successful* call, and `RoInitializeWrapper` in the SDK's WRL (`corewrappers.h`) uninitializes only on success; no explicit statement about this code was found.
- After a failed call, the error information that WinRT stored on the thread is neither read nor cleared; other code on that thread could later pick it up. If memory runs out between receiving a reference and recording it, that one reference leaks. Both were reviewed and accepted as they are.
- Not verified: Windows 10 and other Windows 11 builds, ARM64, x86 with the real notification platform, whether the read-out follows the per-app switch, settings disabled by group policy or manifest, use over several days, and a real toast sent with the DLL of the package itself. The minimum OS version is still undecided (README, "OS support").
- Banners stopped appearing for some time after thousands of rapid sends. This also happened with `0.1.0-preview.2`; the cause is unknown and outside this decision.
- The rights status of hand-written declarations is unsettled, as described in [COM-PROVENANCE.md](COM-PROVENANCE.md).
