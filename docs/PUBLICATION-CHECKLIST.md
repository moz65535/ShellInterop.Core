# Publication checklist

A working checklist for three separate publication actions. Nothing here is a legal clearance, and completing a list does not settle the open rights questions. Current status: the GitHub repository is public. `ShellInterop.Core` 0.2.0-preview.1, `ShellInterop.JumpList` 0.2.0-preview.1 and `ShellInterop.Notifications` 0.1.0-preview.1 were published on NuGet.org on 2026-11-15, and GitHub Prereleases exist for the tags `core/v0.2.0-preview.1`, `jumplist/v0.2.0-preview.1` and `notifications/v0.1.0-preview.1`. `ShellInterop.Core` 0.2.0-preview.2 ([NuGet](https://www.nuget.org/packages/ShellInterop.Core/0.2.0-preview.2), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/core/v0.2.0-preview.2)) and `ShellInterop.JumpList` 0.2.0-preview.2 ([NuGet](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.2), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.2)) are also published, with official-package verification, tags and GitHub Prereleases completed. `ShellInterop.Notifications` 0.1.0-preview.2 ([NuGet](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.2), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.2)) is published as well: the official pack, the PDB safety gate, the NuGet publication, the signature check of the official nupkg, the before/after internal-file identity check, the official-feed consumer restore and Release build, the tag creation and push, and the GitHub Prerelease are all done. Real Toast and real COM checks were not performed for it, and the third-party SDK redistribution conditions remain without legal review. `ShellInterop.JumpList` 0.2.0-preview.3 ([NuGet](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.3), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.3)) is published as well (NuGet 2026-12-01 JST; tag `jumplist/v0.2.0-preview.3` on the pack-source commit `c20fcb78`); see the record in section B. `ShellInterop.JumpList` 0.2.0-preview.4 ([NuGet](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.4), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.4)) is published as well (NuGet 2026-12-02 JST; tag `jumplist/v0.2.0-preview.4` on the pack-source commit `6891b3d0`); see the record in section B. `ShellInterop.JumpList` 0.2.0-preview.5 ([NuGet](https://www.nuget.org/packages/ShellInterop.JumpList/0.2.0-preview.5), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/jumplist/v0.2.0-preview.5)) is published as the latest JumpList (NuGet 2026-12-03 JST; tag `jumplist/v0.2.0-preview.5` on the pack-source commit `3a97c88a`); it removes the library-imposed item-count limits and the public constants `JumpListValidator.MaxTasks`, `MaxDestinations` and `MaxMatchOnly` (breaking change, no replacement constant); see the record in section B. `ShellInterop.Notifications` 0.1.0-preview.3 ([NuGet](https://www.nuget.org/packages/ShellInterop.Notifications/0.1.0-preview.3), [Prerelease](https://github.com/moz65535/ShellInterop.Core/releases/tag/notifications/v0.1.0-preview.3)) is published as the latest Notifications (NuGet 2026-12-23 JST; tag `notifications/v0.1.0-preview.3` on the pack-source commit `334cc107`); see the record in section B. A real toast sent with its DLL is not confirmed. These releases do not settle the open items: a real-Shell check of a later-category denial (G07) was not performed (Fake tests only), no real-Shell check was run with the official nupkg, and the third-party SDK redistribution conditions remain without legal review. The Tracker ZIP has not been published. The checklist items below were written before publication and are kept as a record.

Three questions are kept apart on purpose:

- **A.** Is a separate inquiry to Microsoft required? Not as a blanket precondition. It is an optional step when evidence is unclear or more certainty is wanted.
- **B.** Do Microsoft's license terms apply? Yes, wherever Microsoft files are redistributed. Microsoft's Windows SDK redistribution list (<https://learn.microsoft.com/en-us/legal/windows-sdk/redist>) names `Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll` and allows redistribution of unmodified files under conditions.
- **C.** Are those conditions actually met? That is decided per action below. For the Tracker ZIP it is still open.

## A. GitHub source publication

**Confirmed technical facts**
- The tracked tree contains no Microsoft DLLs, nupkg, ZIP, exe, SDK headers, IDL or winmd files.
- `LICENSE` is MIT, "Copyright (c) 2026 moz". The names moz and moz65535 are the same developer (maintainer statement).
- COM declaration sources are recorded in [COM-PROVENANCE.md](COM-PROVENANCE.md).
- AI-assisted development is disclosed in the README.

**Current state**
- The GitHub repository is already public, so no visibility change is needed.
- The `main` history is published (the checked-out `main` equalled `origin/main` at the time of the first NuGet publication).
- Annotated tags and GitHub Prereleases exist for the three package versions (see `VERSIONING.md`); no `.nupkg` is attached to them.

**Not done**
- Nothing further for this section at present.

**Final checks before publishing**
- `git ls-files` still shows no `dll`, `nupkg`, `zip`, `exe`, `h`, `idl`, `winmd`.
- Do not attach Microsoft DLLs, nupkg or ZIP files to GitHub Releases.
- README and README.ja.md agree with COM-PROVENANCE.md.
- No machine-specific paths or secrets in tracked files.

**Remaining license notes**
- The rights status of the COM declarations (identifiers, vtable order, names) is not settled; see COM-PROVENANCE.md.
- Rights review of AI-assisted code is not settled.
- The DLL redistribution conditions are not triggered by source publication, since no Microsoft DLL is included. That is a reading of the redistribution list, not a confirmed legal conclusion.

## B. NuGet package publication

**Confirmed technical facts**
- `ShellInterop.Core` and `ShellInterop.JumpList` pack as `0.2.0-preview.1`; `ShellInterop.Notifications` packs as `0.1.0-preview.1` (SHELL-PACK-01 to 03, local isolated pack).
- The packages do not contain `Microsoft.Windows.SDK.NET.dll` or `WinRT.Runtime.dll` and have no NuGet dependency on them. A consuming application's publish adds both files through the .NET SDK (`Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57 in the verified consumer). This describes Core, JumpList and Notifications up to `0.1.0-preview.2`.
- Notifications `0.1.0-preview.3` (published; SHELL-DD-002): the assembly no longer references either DLL, and the publish output of a `net10.0-windows` consumer contains neither (self-contained and framework-dependent, local package). A consumer whose own TFM is versioned (for example `net10.0-windows10.0.19041.0`) still gets both from the .NET SDK.
- A minimal consumer restored and built the packages from a local feed.
- No `ShellInterop.*` package ID was found on NuGet.org as of SHELL-PACK-02.

**Done**
- The three packages were uploaded to NuGet.org and published on 2026-11-15; a restore from the official feed and a minimal consumer Release build succeeded (SHELL-NUGET-05).

**Not done**
- Nothing further for this section at present. Published versions are never overwritten.

**Final checks before publishing**
- Re-check the package IDs and versions on NuGet.org immediately before pushing; do not overwrite or reuse an existing version.
- Re-pack from the committed HEAD that will be published and inspect the nupkg contents (no Microsoft DLLs, LICENSE and README present).
- Check package metadata (authors, license expression, repository URL, README).
- Pack with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir>` (all three) or select packages with `-Package`, for example `-Package Core,JumpList`; the output directory must be empty. The script checks that the produced package set equals the selection and the csproj versions, and the PDB gate below is mandatory for every selected package (it cannot be skipped). It enables `ShellInteropReleasePathMap` (see `Directory.Build.props`) and then runs `scripts/Test-PackagePdbPaths.ps1`, which reads the CodeView PDB path of Core, JumpList and Notifications and fails on any local absolute path (accepted: `/_/...`). Do not publish if it fails. A plain `dotnet pack` without the flag leaks the build directory into the DLL when packed from a copy without `.git` (SHELL-NUGET-PDB-01); run the gate manually on any nupkg with `pwsh scripts/Test-PackagePdbPaths.ps1 -Path <nupkg dir>`. When the directory holds only some of the packages, pass `-ExpectedDll` with just the DLLs that must be present, otherwise the default (all three DLLs) fails on the missing ones. `-ExpectedDll` is a `string[]`. From inside a PowerShell 7 session, call the script with the call operator and pass a real array (checked in a minimal argument-binding test with the same parameter shape; the script itself was not changed): all packages, default: `& .\scripts\Test-PackagePdbPaths.ps1 -Path <nupkg dir>`; Notifications only: `& .\scripts\Test-PackagePdbPaths.ps1 -Path <nupkg dir> -ExpectedDll @('ShellInterop.Notifications.dll')`; Core and JumpList: `& .\scripts\Test-PackagePdbPaths.ps1 -Path <nupkg dir> -ExpectedDll @('ShellInterop.Core.dll', 'ShellInterop.JumpList.dll')`. When starting a new process, use `pwsh -NoProfile -Command "& .\scripts\Test-PackagePdbPaths.ps1 -Path '<nupkg dir>' -ExpectedDll @('ShellInterop.Core.dll','ShellInterop.JumpList.dll')"`. With `pwsh -File`, a single DLL name binds correctly, but a comma-separated list such as `A.dll,B.dll` is received as one string element (the test observed one element containing the comma), so do not use that form for several DLLs.
- Independent Notifications release `0.1.0-preview.3` (direct WinRT ABI calls, SHELL-DD-002; since published; the plan below is recorded as written when it was prepared). Core and JumpList are not re-packed.
  - Done before publication: implementation; independent review of the ABI code (no code change needed); version and documents; a release candidate packed from the uncommitted source for checking only. The candidate is never published.
  - Before publishing: commit; export the commit without `.git` (`git -c core.autocrlf=true archive <commit>`, the same form as the published packages: CRLF text, no commit ID in the DLL or nuspec) and pack only Notifications there with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir> -Package Notifications`; run the mandatory PDB gate; compare the new package with the candidate file by file (with the same SDK and unchanged files, DLL, XML, README and LICENSE are expected to be byte-identical); if the DLL differs, compare the whole metadata with the reviewed DLL, not only the IL, and stop on any difference other than version, description and build identifiers; compare the public API with the official `0.1.0-preview.2`; confirm no dependency and no projection DLL in the publish output of a `net10.0-windows` consumer.
  - Immediately before pushing: confirm again that the version is not on NuGet.org and that neither the tag `notifications/v0.1.0-preview.3` nor a GitHub Release for it exists, and that `origin/main` is an ancestor of the commit to publish.
  - Real toast with the packed DLL: left out on purpose. The DLL equals the proof-of-concept DLL that ran on a real Windows 11 VM except for version, description and build identifiers. If the ABI code, the TFM or a compiler setting changes, repeat the check in a VM before publishing. Record it as NOT_TESTED in the release notes.
  - After publishing: signature check, content comparison with the pushed file, restore and Release build from the official feed; then the annotated tag on the pack-source commit, the GitHub Prerelease without assets, and the "not published yet" statements in both READMEs, `docs/ja/NOTIFICATIONS.md`, `USAGE-AVALONIA.md`, `VERSIONING.md`, `DESIGN-DECISIONS.md` and this file. The package README needs no change.
  - If a problem is found after publishing: a published version cannot be replaced. Unlist it on NuGet.org (it stays restorable for those who already pin it), fix, and publish the next version. Do not move or reuse the tag.
  - Not verified / on hold: Windows 10 and other Windows 11 builds, sending on x86 and ARM64, whether the setting read-out follows the per-app switch, group policy and manifest settings, use over several days, rights of the hand-written declarations. Publishing does not resolve these items.
  - Done for `0.1.0-preview.3` publication (2026-12-23 JST): push of `main`; manual NuGet publication; repository-signature verification; content-identity check against the pushed package; official-feed consumer restore using nuget.org only (no Release build after publication, unlike the plan above); annotated tag `notifications/v0.1.0-preview.3` on `334cc107ab01b9a3101351252e47fbd4d20c9a6a`; GitHub Prerelease without assets; post-publication documentation update. A real toast with the packed DLL is not confirmed; the rights and terms questions above remain open.
- Decide whether `0.1.0-preview.1` of Core should stay unpublished or untouched.
- Independent Notifications release (`0.1.0-preview.2`, PDB path fix only), since published; recorded as written when it was prepared: pack only it with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir> -Package Notifications` from the confirmed commit; Core and JumpList are not re-packed.
- Independent JumpList release (`0.2.0-preview.3`, since published; recorded as written when it was prepared): pack only it with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir> -Package JumpList` from the confirmed commit (Core is built for the project reference but no Core nupkg is produced; the dependency stays `ShellInterop.Core >= 0.2.0-preview.2`), run the mandatory PDB gate, then check the official feed, publish, verify, tag `jumplist/v0.2.0-preview.3` and create the GitHub Prerelease.
  - Done for `0.2.0-preview.3`: feature implementation; Release test run, all 276 tests passed; real-Shell checks G01 to G06 passed with a development build of the DLL; official pack; PDB safety gate; isolated consumer check; push of `main`; manual NuGet publication; official repository-signature verification; content-identity check against the official package; official-feed consumer restore and Release build; annotated tag `jumplist/v0.2.0-preview.3` created and pushed (pack-source commit `c20fcb780d7868254968c858b63c63919b238646`); GitHub Prerelease created (no assets).
  - Not verified / on hold: G07 real Shell (later-category denial) is NOT_TESTED (Fake tests only); real-Shell verification with the official nupkg is NOT_TESTED; redistribution and rights of third-party SDKs have not been reviewed legally. Completing this release does not resolve these items.
- Independent JumpList release (`0.2.0-preview.4`, since published; recorded as written when it was prepared): pack only it with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir> -Package JumpList` from the confirmed commit (the dependency stays `ShellInterop.Core >= 0.2.0-preview.2`), run the mandatory PDB gate, then check the official feed, publish, verify, tag `jumplist/v0.2.0-preview.4` and create the GitHub Prerelease.
  - Done for `0.2.0-preview.4`: feature implementation (commit `0116c8fb92f935f2cf4ccfbc97611d430cdd3a42`); Release test run, all 286 tests passed; real-Shell checks G01 to G06 passed with a development build of the DLL; official pack (pack-source commit `6891b3d0b56ec6754f880977f761ace7ce2f47e9`); PDB safety gate; isolated consumer check; push of `main`; manual NuGet publication (2026-12-02 JST); official repository-signature verification; content-identity check against the official package; official-feed consumer restore and Release build; annotated tag `jumplist/v0.2.0-preview.4` created and pushed (pointing at the pack-source commit); GitHub Prerelease created (no assets); post-publication documentation update.
  - Not verified / on hold: G07 real Shell (later-category denial) is NOT_TESTED (Fake tests only); real-Shell verification with the official nupkg is NOT_TESTED; the `AddUserTasks` input was independently measured by count only; the actual load path of the development-candidate DLL was not recorded; Windows is not guaranteed to return removal information for ordinary Tasks; redistribution and rights of third-party SDKs have not been reviewed legally. Completing this release does not resolve these items.
- Independent JumpList release `0.2.0-preview.5` (since published; recorded as written when it was prepared): breaking change (removal of `JumpListValidator.MaxTasks`, `MaxDestinations` and `MaxMatchOnly`, SHELL-DD-001). Before publishing: pack only JumpList with `pwsh scripts/Pack-Release.ps1 -OutputDirectory <empty dir> -Package JumpList`, run the mandatory PDB gate, compare the public API with the official `0.2.0-preview.4`, and confirm that the official feed, the tag `jumplist/v0.2.0-preview.5` and the GitHub Release do not yet exist. The English release notes must list the breaking change.
  - Done for `0.2.0-preview.5`: implementation (commit `675cc9f128580c4ddb86e04e52d38dd0cb3e627d`); Release test run, all 295 tests passed (fake Shell and unit tests); public API comparison (only the three approved constants removed); official pack (pack-source commit `3a97c88a5437ab790388068e3b6f652f8e15e081`); PDB safety gate; isolated consumer check; manual NuGet publication (2026-12-03 JST); push of `main`; official repository-signature verification; content-identity check against the official package; official-feed consumer restore and Release build; annotated tag `jumplist/v0.2.0-preview.5` created and pushed (pointing at the pack-source commit); GitHub Prerelease created (no assets); post-publication documentation update.
  - Not verified / on hold: real-Shell verification with the official nupkg is NOT_TESTED; the maximum item count accepted by the Windows Shell is not investigated; resource release under large real-COM lists is not verified; the Shell may reject or limit the display of large lists (the library no longer pre-limits); the scan cost of very large `MatchOnly` input is not measured; G07 real Shell is NOT_TESTED (Fake tests only), and inputs that exceeded the former limits are confirmed only within the range covered by Fake/Unit tests; redistribution and rights of third-party SDKs have not been reviewed legally. Completing this release does not resolve these items.
- Earlier release (Core `0.2.0-preview.2`, JumpList `0.2.0-preview.2`, since published; Notifications `0.1.0-preview.1` at that time), recorded as written when it was prepared: Publish only packages built from the confirmed commit, in this order: push the commit, publish Core, confirm it on the official feed, publish JumpList, restore both from the official feed and build a minimal consumer in Release, then create per-package annotated tags and GitHub Prereleases. Never re-pack or replace already published versions. Release notes drafts must not call unpublished versions "published".

**Remaining license notes**
- COM declaration and AI-code questions are the same as in section A.
- A successful pack is a technical result only.
- The DLL redistribution conditions fall on the application that ships those DLLs (section C), not on these packages. Package notes should keep telling consumers this.

## C. Tracker ZIP distribution

The AI Usage Tracker release ZIP is the one place where Microsoft DLLs are actually redistributed.

**Confirmed technical facts**
- The 19-file ZIP contains `Microsoft.Windows.SDK.NET.dll`, `WinRT.Runtime.dll`, `ShellInterop.Notifications.dll` and the app's own files, and no Windows App SDK component.
- The two Microsoft DLLs are byte-identical to those in `Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57 and are named in Microsoft's redistribution list.
- The ZIP ships `THIRD-PARTY-NOTICES.md` and the Microsoft Windows 10 SDK license text.

**Not done**
- Public distribution of the ZIP.

**Final checks before distributing**
- Confirm the redistribution conditions in the license version that applies to the SDK version in use (which version applies is not yet decided).
- Decide how recipients agree to the terms that must flow downstream (consent method), and whether the indemnification condition is satisfied.
- Check where the required copyright notices appear.
- Decide whether a separate `WinRT.Runtime` MIT notice is needed.
- Make sure the old 43-file ZIP is not distributed; re-check the SDK license text hash in the ZIP.
- Alternatively, change the design so the DLLs are not bundled. The library side is published as Notifications `0.1.0-preview.3` (SHELL-DD-002); the Tracker ZIP described above was not built with it, and the Tracker also has to change its own versioned Windows TFM. Check the actual ZIP contents before removing any notice.

**Remaining license notes**
- All of the points above are open. ShellInterop's MIT license does not resolve them.
