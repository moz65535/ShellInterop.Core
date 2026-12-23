using System.Runtime.InteropServices;

namespace ShellInterop.Notifications;

// Hand-written WinRT ABI for the few members this library calls, so that no projection assembly (Microsoft.Windows.SDK.NET.dll,
// WinRT.Runtime.dll) is needed. Source of every IID and slot: windows.ui.notifications.idl, windows.data.xml.dom.idl and
// inspectable.idl of Windows SDK 10.0.26100.0. An interface vtable is IUnknown (0-2), IInspectable (3-5), then the interface's own
// methods in IDL order from 6. All members below belong to UniversalApiContract 1.0 and never change for a published IID.
internal static class WinRtAbi
{
    internal const string XmlDocumentClass = "Windows.Data.Xml.Dom.XmlDocument";
    internal const string ToastNotificationClass = "Windows.UI.Notifications.ToastNotification";
    internal const string ToastNotificationManagerClass = "Windows.UI.Notifications.ToastNotificationManager";

    internal static readonly Guid IID_IXmlDocument = new("F7F3A506-1E87-42D6-BCFB-B8C809FA5494");
    internal static readonly Guid IID_IXmlDocumentIO = new("6CD0E74E-EE65-4489-9EBF-CA43E87BA637");
    internal static readonly Guid IID_IToastNotificationFactory = new("04124B20-82C6-4229-B109-FD9ED4662B53");
    internal static readonly Guid IID_IToastNotificationManagerStatics = new("50AC103F-D235-4598-BBEF-98FE4D1A3AD4");

    internal const int IUnknown_QueryInterface = 0;
    internal const int IUnknown_Release = 2;
    internal const int IXmlDocumentIO_LoadXml = 6;
    internal const int IToastNotificationFactory_CreateToastNotification = 6;
    internal const int IToastNotificationManagerStatics_CreateToastNotifierWithId = 7;
    internal const int IToastNotifier_Show = 6;
    internal const int IToastNotifier_get_Setting = 8;

    internal const int RO_INIT_MULTITHREADED = 1;
    internal const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
    internal const int E_POINTER = unchecked((int)0x80004003);
}

/// <summary>Seam over the flat WinRT exports so that reference counts, HSTRING ownership and failure paths are testable without Windows.</summary>
internal interface IWinRtRuntime
{
    int RoInitialize(int initType);
    void RoUninitialize();
    int WindowsCreateString(string value, out nint hstring);
    void WindowsDeleteString(nint hstring);
    int RoActivateInstance(nint classId, out nint instance);
    int RoGetActivationFactory(nint classId, in Guid iid, out nint factory);
}

internal sealed unsafe partial class CombaseRuntime : IWinRtRuntime
{
    public int RoInitialize(int initType) => Native.RoInitialize(initType);
    public void RoUninitialize() => Native.RoUninitialize();
    public int WindowsCreateString(string value, out nint hstring)
    {
        // The explicit length is what defines the string; the runtime copies it, so the pin ends with the call.
        fixed (char* p = value) return Native.WindowsCreateString(p, (uint)value.Length, out hstring);
    }
    public void WindowsDeleteString(nint hstring) => _ = Native.WindowsDeleteString(hstring); // documented to always return S_OK
    public int RoActivateInstance(nint classId, out nint instance) => Native.RoActivateInstance(classId, out instance);
    public int RoGetActivationFactory(nint classId, in Guid iid, out nint factory) => Native.RoGetActivationFactory(classId, in iid, out factory);

    // roapi.h / winstring.h. HRESULTs are returned as they are (no marshaller-made exceptions).
    private static partial class Native
    {
        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int RoInitialize(int initType);

        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial void RoUninitialize();

        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int WindowsCreateString(char* sourceString, uint length, out nint hstring);

        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int WindowsDeleteString(nint hstring);

        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int RoActivateInstance(nint activatableClassId, out nint instance);

        [LibraryImport("combase.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int RoGetActivationFactory(nint activatableClassId, in Guid iid, out nint factory);
    }
}

/// <summary>
/// Owns everything one synchronous call acquires: the thread's WinRT initialization, HSTRINGs and COM references. Dispose, on the
/// same thread, releases them in reverse order and leaves the apartment last. Nothing is cached or shared between calls, so
/// concurrent calls never touch each other's pointers.
/// </summary>
internal sealed unsafe class WinRtScope : IDisposable
{
    private readonly IWinRtRuntime _runtime;
    private readonly bool _initialized;
    private readonly Stack<(nint Handle, bool IsHString)> _owned = new();

    internal WinRtScope(IWinRtRuntime runtime)
    {
        _runtime = runtime;
        int hr = runtime.RoInitialize(WinRtAbi.RO_INIT_MULTITHREADED);
        // S_OK and S_FALSE both count and must be balanced. RPC_E_CHANGED_MODE means the thread already is in another apartment
        // (for example a UI thread, STA): it is usable as it is, and nothing was counted, so it must not be balanced.
        if (hr != WinRtAbi.RPC_E_CHANGED_MODE) Check(hr);
        _initialized = hr >= 0;
    }

    /// <summary>Throws the exception .NET maps to a failed HRESULT; <see cref="Exception.HResult"/> keeps the value.</summary>
    internal static void Check(int hr)
    {
        // -1: do not read the thread's IErrorInfo, which may still describe an unrelated earlier failure.
        if (hr < 0) throw Marshal.GetExceptionForHR(hr, -1) ?? new COMException(null, hr);
    }

    /// <summary>Entry of a COM object's vtable.</summary>
    internal static void* Slot(nint obj, int slot) => (*(void***)obj)[slot];

    /// <summary>Takes ownership of a reference returned by a call, after checking that call's HRESULT.</summary>
    internal nint Own(int hr, nint reference)
    {
        Check(hr);
        if (reference == 0) Check(WinRtAbi.E_POINTER); // success without an object: never dereference it
        _owned.Push((reference, false));
        return reference;
    }

    internal nint String(string value)
    {
        Check(_runtime.WindowsCreateString(value, out nint hstring));
        _owned.Push((hstring, true));
        return hstring;
    }

    internal nint Activate(string runtimeClass)
    {
        int hr = _runtime.RoActivateInstance(String(runtimeClass), out nint instance);
        return Own(hr, instance);
    }

    internal nint Factory(string runtimeClass, in Guid iid)
    {
        int hr = _runtime.RoGetActivationFactory(String(runtimeClass), in iid, out nint factory);
        return Own(hr, factory);
    }

    internal nint Query(nint obj, Guid iid)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged<nint, Guid*, nint*, int>)Slot(obj, WinRtAbi.IUnknown_QueryInterface))(obj, &iid, &result);
        return Own(hr, result);
    }

    public void Dispose()
    {
        while (_owned.TryPop(out var item))
        {
            if (item.IsHString) _runtime.WindowsDeleteString(item.Handle);
            else ((delegate* unmanaged<nint, uint>)Slot(item.Handle, WinRtAbi.IUnknown_Release))(item.Handle);
        }
        if (_initialized) _runtime.RoUninitialize();
    }
}
