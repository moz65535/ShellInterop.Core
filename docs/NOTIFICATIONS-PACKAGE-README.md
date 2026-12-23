# ShellInterop.Notifications

Windows-only .NET library that sends a title + body toast by calling the WinRT ABI directly (no Windows SDK .NET projection, no Windows App SDK) and performs a read-only check for an AUMID-bearing Start Menu shortcut. Pre-release. Unofficial, independently developed library; not a Microsoft product.

It never creates, edits, repairs or deletes shortcuts or registry values. Your application provides the Start Menu shortcut (carrying the same AUMID as `NotificationPublisherOptions.Aumid`) as part of its own deployment.

## Requirements

- Target framework: `net10.0-windows`. Versions up to `0.1.0-preview.2` needed `net10.0-windows10.0.19041.0`.
- Sending a toast needs Windows 10 or later at run time. The target framework does not express this, so the compiler does not warn about it.
- Windows only. It does not reference `ShellInterop.Core` or `ShellInterop.JumpList`.
- No Windows App SDK package reference.

## Install

```
dotnet add package ShellInterop.Notifications --prerelease
```

(This package is a pre-release, so `--prerelease` is required.)

## Changes in 0.1.0-preview.3

- Toasts are sent through direct WinRT ABI calls instead of the Windows SDK .NET projection. This package has no NuGet dependency and no helper DLL.
- The target framework changes from `net10.0-windows10.0.19041.0` to `net10.0-windows`. Plain `net10.0-windows` applications can now reference it.
- No public API change. HRESULTs are unchanged. The diagnostic text in `FailureReason` may differ; do not parse it.
- If your own project has a versioned Windows TFM, the two projection DLLs stay in your output; see "what your app ships" below.

## Minimal example

```csharp
using ShellInterop.Notifications;

var publisher = new NotificationPublisher(new NotificationPublisherOptions { Aumid = "YourCompany.YourApp" });

// Static, read-only check of the Start Menu shortcut (ShortcutFound / ShortcutNotFound / Unknown).
NotificationRegistrationInspection registration = publisher.InspectRegistration(Environment.ProcessPath);

// Windows notification setting (Unknown means "could not read", not "disabled").
NotificationSettingState setting = publisher.GetSetting();

// Submit the toast. Does not throw for OS failures; check the result.
NotificationSendResult sent = publisher.Send(new NotificationDefinition("Title", "Body"));
Console.WriteLine($"registration={registration.State} setting={sent.Setting} submitted={sent.Submitted} hr=0x{sent.HResult:X8}");
```

## Main API

| Type | Purpose |
|---|---|
| `NotificationPublisher` | `Send`, `GetSetting`, `InspectRegistration` |
| `NotificationPublisherOptions` | `Aumid` in `Company.Product[.Sub...]` form (two or more non-empty segments, ASCII letters/digits/`-`/`_`, at most 128 characters). Invalid values throw `ArgumentException`. The library does not register the ID |
| `NotificationDefinition` | Title, body, `Silent`, `LaunchUri`. Text is validated at construction (empty strings and characters invalid in XML 1.0 are rejected, not replaced) |
| `NotificationSendResult`, `NotificationSettingState`, `NotificationRegistrationInspection`, `NotificationRegistrationState` | Results |

`Send` and `GetSetting` can be called from any thread. `InspectRegistration` runs on its own short-lived STA thread (60 s limit); on timeout the result is `Unknown`, and only one scan runs per process at a time.

## Silent

`new NotificationDefinition("Title", "Body") { Silent = true }` adds `<audio silent="true"/>` to the toast XML to ask Windows for no sound. The generated XML is unit-tested. In one VM test the measured playback level was 0 with `Silent` and above 0 without it; it has **not** been verified by listening.

## LaunchUri

`NotificationDefinition.LaunchUri` (default `null`) is an absolute URI Windows launches when the toast body is clicked, for example `{ LaunchUri = "my-app-x://activate?a=1" }`. When set, the toast XML gets `launch="<uri>"` and `activationType="protocol"` (XML-escaped). It can be combined with `Silent`. A value that is not a well-formed absolute URI, or contains whitespace or control characters, throws `ArgumentException`. URI schemes are not restricted.

**The library only emits the URI.** The application owns the protocol registration (for example under HKCU), the Start Menu shortcut with the AUMID, and the code that runs when Windows starts the protocol handler. Treat the received URI as untrusted input and validate it; any process can start a registered protocol with any argument.

## Responsibilities

| Item | Owner |
|---|---|
| Start Menu shortcut and AUMID | Application (read-only inspection here) |
| Protocol registration and click handling | Application |
| Sending (`Send`) | Library |
| Display by Windows | Not guaranteed |

## Submitted is not "displayed"

Three independent facts, none of which guarantees that a toast is visible:

| Fact | Where | Meaning |
|---|---|---|
| Submitted | `NotificationSendResult.Submitted` | The Windows send API call succeeded |
| Setting | `NotificationSendResult.Setting` / `GetSetting()` | The Windows notification setting for the AUMID |
| Registration | `InspectRegistration()` | Static Start Menu shortcut evidence only |

## Known limitations

- Right after a shortcut was registered, a toast returned `Submitted=True` and the inspection reported `ShortcutFound`, yet it was not seen about 4.5 minutes later; a re-send later was displayed. The cause and required wait time are unverified.
- A toast sent right after the shortcut was removed was still displayed; after a guest restart it was not. Immediate effects of unregistering are not guaranteed.
- Long or multi-line text may be truncated or collapsed by Windows; the library sets no length limit.
- Not implemented: handling the click itself, COM activator registration, action buttons, notification history, replacing or removing toasts, automatic shortcut registration, automatic repair of the OS registration.

## Verified scope

Observed on Windows 11 virtual machines, one application, one user. Not a guarantee for other applications or environments.

- Registration inspection, toast display and Notification Center retention (dedicated AUMID, VM).
- `Silent` and `LaunchUri` used by an application (AI Usage Tracker): display, retention, click restore, click start after exit, no Windows App SDK module loaded. That build included uncommitted changes, so it is not a verification of a committed release.
- A clean rebuild of that application's release ZIP (static/build result) and a minimal real-VM smoke run: toast display and click restore.

The items above were observed with versions that used the Windows SDK .NET projection. The direct ABI calls were checked with a proof-of-concept build on one Windows 11 Pro build 26300 x64 VM as a standard user, side by side with `0.1.0-preview.2`: display, retention, click launch (also after the sender had exited), turning notifications off and on for the user, STA / MTA / thread-pool callers, repeated sending and failures. The only difference found is the text of `FailureReason` for a payload that is too large; the HRESULT is the same.

The DLL in this package was not run on a real Shell. It was compared statically with the proof-of-concept DLL (IL, call signatures, P/Invoke definitions, type layout, constants and IIDs); only the description, the version and build identifiers differ.

## Not verified

Audible silence of `Silent` by listening; failure injection (shortcut or protocol conflicts); Windows 10 and other Windows 11 builds; sending on x86 and ARM64; whether the setting read-out follows a change of the per-app switch (the old and the new version returned the same values, but `DisabledForApplication` appeared only some time after the change); settings disabled by group policy or manifest; long-running use; machines without the Windows App Runtime; any other application or environment. Unit tests check the generated toast XML and, with a fake notification manager, the ABI calls and the release of resources (some of them with real WinRT objects). They do not show a toast and do not prove behavior on a real Shell.

## Not the Windows App SDK; what your app ships

This library does not use the Windows App SDK (`AppNotificationManager`, native bridge DLLs). It does not use the Windows SDK .NET projection either: it adds only `ShellInterop.Notifications.dll` to your application.

`Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll` (C#/WinRT) still appear in your publish output if your own project has a versioned Windows TFM such as `net10.0-windows10.0.19041.0`; the .NET SDK adds them because of that TFM. Applications built with `0.1.0-preview.2` or earlier of this package ship both files. The redistribution terms for these Microsoft components, the publication terms of this package, and third-party notices are **not confirmed**; this README makes no legal statement.

## License

MIT License, Copyright (c) 2026 moz. See the `LICENSE` file in the package.

Adopting MIT does not grant rights held by third parties. Two questions remain open and are not resolved by this license: the permission status of COM and WinRT declarations derived from Windows SDK headers (used by this package and by the sibling JumpList module), and rights review of code produced with AI assistance. ShellInterop was developed and is maintained by moz with substantial assistance from OpenAI ChatGPT, OpenAI Codex and Anthropic Claude Code; final decisions and responsibility remain with the maintainer.

## More documentation

Full documentation, including Japanese guides, is in the source repository: <https://github.com/moz65535/ShellInterop.Core> (the repository README's "Notifications" and "Verification status" sections, and `docs/ja/NOTIFICATIONS.md`).