namespace ShellInterop.Notifications;

/// <summary>Seam over the WinRT calls so the send/Setting logic is unit-testable without showing a toast.</summary>
internal interface IToastBackend
{
    /// <summary>Throws if the setting cannot be read.</summary>
    NotificationSettingState GetSetting(string aumid);

    /// <summary>Throws on API failure.</summary>
    void Show(string aumid, string toastXml);
}

// Same call path as before (SHELL-NOTIF-02 method P: XmlDocument.LoadXml -> ToastNotification -> CreateToastNotifier(aumid).Show),
// made through the WinRT ABI instead of the Windows SDK .NET projection. Stateless: callable from any thread, STA or MTA.
internal sealed unsafe class WinRtToastBackend : IToastBackend
{
    private readonly IWinRtRuntime _runtime;

    public WinRtToastBackend() : this(new CombaseRuntime())
    {
    }

    internal WinRtToastBackend(IWinRtRuntime runtime) => _runtime = runtime;

    public NotificationSettingState GetSetting(string aumid)
    {
        using var scope = new WinRtScope(_runtime);
        nint notifier = CreateNotifier(scope, aumid);
        int value = 0;
        WinRtScope.Check(((delegate* unmanaged<nint, int*, int>)WinRtScope.Slot(notifier, WinRtAbi.IToastNotifier_get_Setting))(notifier, &value));
        return value switch // Windows.UI.Notifications.NotificationSetting
        {
            0 => NotificationSettingState.Enabled,
            1 => NotificationSettingState.DisabledForApplication,
            2 => NotificationSettingState.DisabledForUser,
            3 => NotificationSettingState.DisabledByGroupPolicy,
            4 => NotificationSettingState.DisabledByManifest,
            _ => NotificationSettingState.Unknown,
        };
    }

    public void Show(string aumid, string toastXml)
    {
        using var scope = new WinRtScope(_runtime);
        nint toast = CreateToast(scope, toastXml);
        nint notifier = CreateNotifier(scope, aumid);
        WinRtScope.Check(((delegate* unmanaged<nint, nint, int>)WinRtScope.Slot(notifier, WinRtAbi.IToastNotifier_Show))(notifier, toast));
    }

    private static nint CreateToast(WinRtScope scope, string toastXml)
    {
        nint instance = scope.Activate(WinRtAbi.XmlDocumentClass); // IInspectable: each interface needs its own QueryInterface
        nint io = scope.Query(instance, WinRtAbi.IID_IXmlDocumentIO);
        WinRtScope.Check(((delegate* unmanaged<nint, nint, int>)WinRtScope.Slot(io, WinRtAbi.IXmlDocumentIO_LoadXml))(io, scope.String(toastXml)));
        nint document = scope.Query(instance, WinRtAbi.IID_IXmlDocument);

        nint factory = scope.Factory(WinRtAbi.ToastNotificationClass, WinRtAbi.IID_IToastNotificationFactory);
        nint toast = 0;
        int hr = ((delegate* unmanaged<nint, nint, nint*, int>)WinRtScope.Slot(factory, WinRtAbi.IToastNotificationFactory_CreateToastNotification))(factory, document, &toast);
        return scope.Own(hr, toast);
    }

    private static nint CreateNotifier(WinRtScope scope, string aumid)
    {
        nint statics = scope.Factory(WinRtAbi.ToastNotificationManagerClass, WinRtAbi.IID_IToastNotificationManagerStatics);
        nint notifier = 0;
        int hr = ((delegate* unmanaged<nint, nint, nint*, int>)WinRtScope.Slot(statics, WinRtAbi.IToastNotificationManagerStatics_CreateToastNotifierWithId))(statics, scope.String(aumid), &notifier);
        return scope.Own(hr, notifier);
    }
}
