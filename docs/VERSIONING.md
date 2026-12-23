# Versioning policy

ShellInterop uses **independent, per-package versioning**. Each NuGet package carries its own version, and the version numbers are not required to match.

## First-publication versions (published on NuGet.org on 2026-11-15)

| Package | Version |
|---|---|
| `ShellInterop.Core` | `0.2.0-preview.1` |
| `ShellInterop.JumpList` | `0.2.0-preview.1` |
| `ShellInterop.Notifications` | `0.1.0-preview.1` |

Core and JumpList share a version only because they were updated together in this round of development. That is a coincidence of coordinated work, not a permanent same-version constraint. `ShellInterop.Notifications` is an independent package and is deliberately **not** raised to `0.2.0` to make the numbers look alike.

These three versions are published on NuGet.org as preview releases. A published package ID and version is never overwritten (rule 8).

## Rules

1. Each package has its own independent version.
2. A package with no changes keeps its version; do not bump it just because another package changed.
3. A new package normally starts at `0.1.0-preview.1`.
4. The version of a dependency that a package needs is expressed through its NuGet dependency (for example, JumpList `0.2.0-preview.1` depends on `ShellInterop.Core >= 0.2.0-preview.1`, and the published JumpList `0.2.0-preview.2`, `0.2.0-preview.3`, `0.2.0-preview.4` and `0.2.0-preview.5` on `ShellInterop.Core >= 0.2.0-preview.2`; these are minimum-version ranges, not exact pins), not by matching version numbers.
5. When a change affects compatibility, update the affected dependent packages and consumers together, in a coordinated way.
6. Use the ideas of Semantic Versioning: a new feature, a fix and a breaking change are each reflected in the version according to its impact.
7. While packages are in preview, do not over-promise compatibility. Preview versions may contain breaking changes.
8. Never overwrite an already published package ID and version. Fix problems by publishing a new version.
9. Each package can be published independently of the others.
10. If a specific combination of package versions was verified together, record it in a release note when that is useful.

## Updated versions (published)

| Package | Version | NuGet.org | GitHub Prerelease | Reason |
|---|---|---|---|---|
| `ShellInterop.Core` | `0.2.0-preview.2` | [link](https://www.nuget.org/packages/ShellInterop.Core/0.2.0-preview.2) | [`core/v0.2.0-preview.2`](https://github.com/moz65535/ShellInterop.Core/releases/tag/core/v0.2.0-preview.2) | PDB/CodeView local absolute path removed (no API or feature change) |
| `ShellInterop.JumpList` | `0.2.0-preview.2` | [link](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.2) | [`jumplist/v0.2.0-preview.2`](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.2) | New features, enum/compatibility fixes, PDB path fix |
| `ShellInterop.JumpList` | `0.2.0-preview.3` | [link](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.3) | [`jumplist/v0.2.0-preview.3`](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.3) | Complete privacy-fallback Tasks (`PrivacyFallbackEntries` / `WithPrivacyFallbackEntries`) and `JumpListApplyResult.CommittedTasks`; additive |
| `ShellInterop.JumpList` | `0.2.0-preview.4` | [link](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.4) | [`jumplist/v0.2.0-preview.4`](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.4) | Opt-in exclusion of ordinary task entries (`ApplyTaskEntryExclusion` / `WithTaskEntryExclusion(bool)`); additive |
| `ShellInterop.JumpList` | `0.2.0-preview.5` | [link](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.5) | [`jumplist/v0.2.0-preview.5`](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.5) | Library-imposed item-count limits removed; breaking change: the public constants `JumpListValidator.MaxTasks`, `MaxDestinations` and `MaxMatchOnly` are removed (no replacement) |
| `ShellInterop.Notifications` | `0.1.0-preview.2` | [link](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.2) | [`notifications/v0.1.0-preview.2`](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.2) | PDB/CodeView local absolute path removed (no API, dependency or feature change); independent release |
| `ShellInterop.Notifications` | `0.1.0-preview.3` | [link](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.3) | [`notifications/v0.1.0-preview.3`](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.3) | Direct WinRT ABI calls instead of the Windows SDK .NET projection; target framework `net10.0-windows`; no public API change; independent release |

Published versions are never re-packed or replaced. Packages built for local verification (for example by `scripts/Pack-Release.ps1`) are distinct from the packages chosen for publication; a verification pack is never a replacement candidate for an already published version. Use `-Package` to pack only what is being released; the PDB gate always runs for the selected packages.

## Release record: JumpList `0.2.0-preview.5` (published)

| Package | Version | Status |
|---|---|---|
| `ShellInterop.JumpList` | `0.2.0-preview.5` | Published on NuGet.org (2026-12-03 JST) and as a GitHub Prerelease; tag `jumplist/v0.2.0-preview.5`. Removes the library-imposed item-count limits and the public constants `JumpListValidator.MaxTasks` (was 100), `MaxDestinations` (was 100) and `MaxMatchOnly` (was 1000); no replacement constant exists (an approved, limited source-breaking change; see SHELL-DD-001 in [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md)). Depends on `ShellInterop.Core >= 0.2.0-preview.2` (minimum version). The official package was packed from commit `3a97c88a5437ab790388068e3b6f652f8e15e081` (feature implementation commit `675cc9f128580c4ddb86e04e52d38dd0cb3e627d`), which the tag points to. |
| `ShellInterop.JumpList` | `0.2.0-preview.4` | Published on NuGet.org (2026-12-02 JST) and as a GitHub Prerelease; tag `jumplist/v0.2.0-preview.4`. Adds `JumpListDefinition.ApplyTaskEntryExclusion` / `WithTaskEntryExclusion(bool)` (additive; default `false`). Depends on `ShellInterop.Core >= 0.2.0-preview.2` (minimum version). The official package was packed from commit `6891b3d0b56ec6754f880977f761ace7ce2f47e9` (feature implementation commit `0116c8fb92f935f2cf4ccfbc97611d430cdd3a42`), which the tag points to. |
| `ShellInterop.JumpList` | `0.2.0-preview.3` | Published on NuGet.org (2026-12-01 JST) and as a GitHub Prerelease; tag `jumplist/v0.2.0-preview.3`. Depends on `ShellInterop.Core >= 0.2.0-preview.2` (minimum version). The official package was packed from commit `c20fcb780d7868254968c858b63c63919b238646`, which the tag points to. |
| `ShellInterop.Core` | `0.2.0-preview.2` | Unchanged (published). |
| `ShellInterop.Notifications` | `0.1.0-preview.2` | Unchanged at the time of this release (published); released independently. |

The pack-source commit above is distinct from later documentation-only commits on `main` (including the one that recorded this publication). The tag stays on the pack-source commit and is never moved to a later documentation commit.

## Breaking change in JumpList `0.2.0-preview.5`

`0.2.0-preview.5` is not fully backward compatible. Consumers must fix source that references the three removed constants and recompile (the `const` values may be inlined in compiled consumers), and should review their own count checks that copied the old limits; no replacement constant is provided. The GitHub Release notes for `jumplist/v0.2.0-preview.5` list this under "Breaking changes". Do not describe this version as fully backward compatible.

## Most recent release: Notifications `0.1.0-preview.3` (published)

| Package | Version | Status |
|---|---|---|
| `ShellInterop.Notifications` | `0.1.0-preview.3` | Published on [NuGet.org](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.3) (2026-12-23 JST) and as a [GitHub Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.3); tag `notifications/v0.1.0-preview.3` on the pack-source commit `334cc107ab01b9a3101351252e47fbd4d20c9a6a`. Toasts are sent through direct WinRT ABI calls; the Windows SDK .NET projection is no longer used (SHELL-DD-002 in [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md)). Target framework `net10.0-windows` instead of `net10.0-windows10.0.19041.0`. No public API change, no NuGet dependency. A consumer with a versioned Windows TFM still ships the two projection DLLs, and `FailureReason` texts may differ. |

After publication the NuGet repository signature was verified, the internal files matched the pre-publication package (only the signature was added), and a restore using nuget.org only succeeded. No build was run after publication. A real toast with the packed DLL is not confirmed. Core `0.2.0-preview.2` and JumpList `0.2.0-preview.5` have no change and were not released with it.

## Git tags and GitHub Releases

Each published package version gets its own annotated Git tag, named `<package-slug>/v<PackageVersion>`:

- `core/v0.2.0-preview.1`
- `jumplist/v0.2.0-preview.1`
- `notifications/v0.1.0-preview.1`
- `core/v0.2.0-preview.2`
- `jumplist/v0.2.0-preview.2`
- `notifications/v0.1.0-preview.2`
- `notifications/v0.1.0-preview.3`
- `jumplist/v0.2.0-preview.3`
- `jumplist/v0.2.0-preview.4`
- `jumplist/v0.2.0-preview.5`

A GitHub Release is created per updated package, pointing at that package's tag. Preview versions are marked as Prerelease. NuGet.org is the distribution channel for packages, so `.nupkg` files are not attached to GitHub Releases. Packages that did not change get no new tag or Release.

## Future packages

When a package such as `ShellInterop.Tray` is added, it does not need to be mechanically aligned with the versions of existing packages. It follows rule 3 and then evolves independently.

## Equal version numbers are not a compatibility guarantee

Having the same version number does not guarantee that packages work together, and having different version numbers does not imply that they do not. Compatibility is expressed by NuGet dependency ranges and by the verified combinations recorded in release notes.
