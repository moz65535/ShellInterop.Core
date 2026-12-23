using System.Collections.Concurrent;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ShellInterop.Notifications;

namespace ShellInterop.Core.Tests;

// Nothing here reaches the notification platform: ToastNotificationManager is always the fake below, so no toast is shown and no
// notification setting is read. Real display is verified on Windows separately.

/// <summary>
/// WinRT runtime made of native vtables implemented here. It counts references, HSTRINGs and RoInitialize calls, fails any chosen
/// step, and records misuse (over-release, use after release, use outside the initialized apartment, a wrong vtable slot).
/// </summary>
internal sealed unsafe class FakeWinRt : IWinRtRuntime
{
    private sealed class Obj(FakeWinRt owner, string kind)
    {
        public readonly FakeWinRt Owner = owner;
        public readonly string Kind = kind;
        public int Refs = 1;
    }

    private static readonly ConcurrentDictionary<nint, Obj> Objects = new();
    private static readonly nint* Vtable = BuildVtable();
    private readonly Dictionary<nint, string> _strings = [];
    private int _nextString = 1000;
    private int _depth;
    private int _live;

    public int InitResult;                       // S_OK by default
    public int FailAt = -1;                      // index into Steps
    public int FailHr = unchecked((int)0x80004005);
    public bool NullInsteadOfFailure;            // the step succeeds but returns no object
    public int Setting;
    public Action<nint>? OnShow;                 // receives the toast pointer
    public List<string> Steps { get; } = [];
    public List<string> Misuse { get; } = [];
    public List<string> Shown { get; } = [];
    public string? AppId { get; private set; }
    public int Uninitialized { get; private set; }

    public bool IsClean => _live == 0 && _strings.Count == 0 && _depth == 0 && Misuse.Count == 0;
    public string State => $"objects={_live} strings={_strings.Count} depth={_depth} misuse=[{string.Join("; ", Misuse)}] steps=[{string.Join(", ", Steps)}]";

    private int Step(string name)
    {
        if (_depth == 0 && InitResult != WinRtAbi.RPC_E_CHANGED_MODE) Misuse.Add($"{name} outside the apartment");
        Steps.Add(name);
        return Steps.Count - 1 == FailAt && !NullInsteadOfFailure ? FailHr : 0;
    }

    private bool ReturnsNull => Steps.Count - 1 == FailAt && NullInsteadOfFailure;

    private int Return(string step, string kind, out nint result)
    {
        int hr = Step(step);
        result = hr < 0 || ReturnsNull ? 0 : New(kind);
        return hr;
    }

    internal nint New(string kind)
    {
        nint* p = (nint*)NativeMemory.Alloc((nuint)sizeof(nint));
        *p = (nint)Vtable;
        Objects[(nint)p] = new Obj(this, kind);
        _live++;
        return (nint)p;
    }

    public int RoInitialize(int initType)
    {
        Assert.Equal(1, initType); // RO_INIT_MULTITHREADED
        if (InitResult >= 0) _depth++;
        return InitResult;
    }

    public void RoUninitialize()
    {
        Uninitialized++;
        if (--_depth < 0) Misuse.Add("unbalanced RoUninitialize");
        if (_live != 0 || _strings.Count != 0) Misuse.Add($"RoUninitialize with objects={_live} strings={_strings.Count} still owned");
    }

    public int WindowsCreateString(string value, out nint hstring)
    {
        hstring = 0;
        int hr = Step("CreateString");
        if (hr < 0) return hr;
        _strings[hstring = ++_nextString] = value;
        return 0;
    }

    public void WindowsDeleteString(nint hstring) { if (!_strings.Remove(hstring)) Misuse.Add("HSTRING freed twice or unknown"); }

    public int RoActivateInstance(nint classId, out nint instance) => Return("Activate " + _strings[classId], "XmlDocument", out instance);

    public int RoGetActivationFactory(nint classId, in Guid iid, out nint factory)
    {
        string name = _strings[classId];
        string? kind = name == WinRtAbi.ToastNotificationClass && iid == WinRtAbi.IID_IToastNotificationFactory ? "IToastNotificationFactory"
            : name == WinRtAbi.ToastNotificationManagerClass && iid == WinRtAbi.IID_IToastNotificationManagerStatics ? "IToastNotificationManagerStatics" : null;
        if (kind is null) { factory = 0; return unchecked((int)0x80004002); }
        return Return("Factory " + name, kind, out factory);
    }

    // ---- vtable -------------------------------------------------------------------------------------------------------------
    private static nint* BuildVtable()
    {
        nint* v = (nint*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(FakeWinRt), 12 * sizeof(nint));
        for (int i = 0; i < 12; i++) v[i] = (nint)(delegate* unmanaged<nint, nint, nint, int>)&WrongSlot;
        v[0] = (nint)(delegate* unmanaged<nint, Guid*, nint*, int>)&QueryInterface;
        v[1] = (nint)(delegate* unmanaged<nint, uint>)&AddRef;
        v[2] = (nint)(delegate* unmanaged<nint, uint>)&Release;
        v[6] = (nint)(delegate* unmanaged<nint, nint, nint*, int>)&Slot6;
        v[7] = (nint)(delegate* unmanaged<nint, nint, nint*, int>)&Slot7;
        v[8] = (nint)(delegate* unmanaged<nint, int*, int>)&Slot8;
        return v;
    }

    private static Obj? Find(nint self) => Objects.TryGetValue(self, out var o) ? o : null;

    [UnmanagedCallersOnly]
    private static int WrongSlot(nint self, nint a, nint b) { Find(self)?.Owner.Misuse.Add("wrong vtable slot"); return unchecked((int)0x80004001); }

    [UnmanagedCallersOnly]
    private static int QueryInterface(nint self, Guid* iid, nint* result)
    {
        *result = 0;
        if (Find(self) is not { } o) return WinRtAbi.E_POINTER;
        string? kind = o.Kind != "XmlDocument" ? null : *iid == WinRtAbi.IID_IXmlDocumentIO ? "IXmlDocumentIO" : *iid == WinRtAbi.IID_IXmlDocument ? "IXmlDocument" : null;
        if (kind is null) { o.Owner.Misuse.Add($"unexpected QueryInterface({*iid}) on {o.Kind}"); return unchecked((int)0x80004002); }
        int hr = o.Owner.Return("QueryInterface " + kind, kind, out nint p);
        *result = p;
        return hr;
    }

    [UnmanagedCallersOnly]
    private static uint AddRef(nint self) => Find(self) is { } o ? (uint)++o.Refs : 0;

    [UnmanagedCallersOnly]
    private static uint Release(nint self)
    {
        if (Find(self) is not { } o) return 0; // cannot be attributed; the live count of the owner goes wrong instead
        if (o.Owner._depth == 0 && o.Owner.InitResult != WinRtAbi.RPC_E_CHANGED_MODE) o.Owner.Misuse.Add($"Release({o.Kind}) outside the apartment");
        if (--o.Refs > 0) return (uint)o.Refs;
        Objects.TryRemove(self, out _);
        o.Owner._live--;
        NativeMemory.Free((void*)self);
        return 0;
    }

    [UnmanagedCallersOnly]
    private static int Slot6(nint self, nint arg, nint* result)
    {
        if (Find(self) is not { } o) return WinRtAbi.E_POINTER;
        var w = o.Owner;
        switch (o.Kind)
        {
            case "IXmlDocumentIO": // LoadXml(HSTRING)
                w.Shown.Add(w._strings[arg]);
                return w.Step("LoadXml");
            case "IToastNotificationFactory": // CreateToastNotification(IXmlDocument*, IToastNotification**)
                if (Find(arg)?.Kind != "IXmlDocument") w.Misuse.Add("CreateToastNotification did not receive IXmlDocument");
                int hr = w.Return("CreateToastNotification", "IToastNotification", out nint toast);
                *result = toast;
                return hr;
            case "IToastNotifier": // Show(IToastNotification*)
                if (w.OnShow is null && Find(arg)?.Kind != "IToastNotification") w.Misuse.Add("Show did not receive IToastNotification");
                hr = w.Step("Show");
                if (hr >= 0) w.OnShow?.Invoke(arg);
                return hr;
            default: w.Misuse.Add("slot 6 of " + o.Kind); return unchecked((int)0x80004001);
        }
    }

    [UnmanagedCallersOnly]
    private static int Slot7(nint self, nint arg, nint* result)
    {
        if (Find(self) is not { } o) return WinRtAbi.E_POINTER;
        var w = o.Owner;
        if (o.Kind != "IToastNotificationManagerStatics") { w.Misuse.Add("slot 7 of " + o.Kind); return unchecked((int)0x80004001); }
        w.AppId = w._strings[arg]; // CreateToastNotifierWithId(HSTRING, IToastNotifier**)
        int hr = w.Return("CreateToastNotifierWithId", "IToastNotifier", out nint notifier);
        *result = notifier;
        return hr;
    }

    [UnmanagedCallersOnly]
    private static int Slot8(nint self, int* value)
    {
        if (Find(self) is not { } o) return WinRtAbi.E_POINTER;
        if (o.Kind != "IToastNotifier") { o.Owner.Misuse.Add("slot 8 of " + o.Kind); return unchecked((int)0x80004001); }
        *value = o.Owner.Setting;
        return o.Owner.Step("get_Setting");
    }
}

public class WinRtToastBackendOwnershipTests
{
    private const string Aumid = "Test.Notifications.Unit";
    private const string Xml = "<toast><visual/></toast>";

    [Theory]
    [InlineData(0, 1)]                              // S_OK: balanced
    [InlineData(1, 1)]                              // S_FALSE (already initialized): still balanced
    [InlineData(unchecked((int)0x80010106), 0)]     // RPC_E_CHANGED_MODE (STA thread): used as it is, not balanced
    public void ShowReleasesEverythingInEveryApartment(int initResult, int uninitialized)
    {
        var w = new FakeWinRt { InitResult = initResult };
        new WinRtToastBackend(w).Show(Aumid, Xml);
        Assert.True(w.IsClean, w.State);
        Assert.Equal(uninitialized, w.Uninitialized);
        Assert.Equal(Aumid, w.AppId);
        Assert.Equal([Xml], w.Shown);
        Assert.Equal("Show", w.Steps[^1]);
    }

    [Theory]
    [InlineData(0, NotificationSettingState.Enabled)]
    [InlineData(1, NotificationSettingState.DisabledForApplication)]
    [InlineData(2, NotificationSettingState.DisabledForUser)]
    [InlineData(3, NotificationSettingState.DisabledByGroupPolicy)]
    [InlineData(4, NotificationSettingState.DisabledByManifest)]
    [InlineData(5, NotificationSettingState.Unknown)]
    [InlineData(-1, NotificationSettingState.Unknown)]
    public void SettingValuesAreMapped(int raw, NotificationSettingState expected)
    {
        var w = new FakeWinRt { Setting = raw };
        Assert.Equal(expected, new WinRtToastBackend(w).GetSetting(Aumid));
        Assert.True(w.IsClean, w.State);
    }

    // Every single step of both operations fails once: the HRESULT must survive and nothing may stay allocated.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailureAtAnyStepKeepsTheHResultAndReleasesEverything(bool show)
    {
        int steps = Run(new FakeWinRt(), show).Steps.Count;
        Assert.InRange(steps, 5, 30);
        for (int i = 0; i < steps; i++)
        {
            foreach (int hr in new[] { unchecked((int)0x80070490), unchecked((int)0x80070005), unchecked((int)0x803E0105) })
            {
                var w = new FakeWinRt { FailAt = i, FailHr = hr };
                var e = Assert.ThrowsAny<Exception>(() => Run(w, show));
                Assert.Equal(hr, e.HResult);
                Assert.Equal(i + 1, w.Steps.Count); // nothing is called after the failure
                Assert.True(w.IsClean, $"step {i}: {w.State}");
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SuccessWithoutAnObjectIsAnErrorNotACrash(bool show)
    {
        var names = Run(new FakeWinRt(), show).Steps;
        for (int i = 0; i < names.Count; i++)
        {
            if (names[i] is "CreateString" or "LoadXml" or "Show" or "get_Setting") continue; // return no object
            var w = new FakeWinRt { FailAt = i, NullInsteadOfFailure = true };
            Assert.Equal(unchecked((int)0x80004003), Assert.ThrowsAny<Exception>(() => Run(w, show)).HResult);
            Assert.True(w.IsClean, $"step {i}: {w.State}");
        }
    }

    [Fact]
    public void FailedInitializationIsReportedAndNotBalanced()
    {
        var w = new FakeWinRt { InitResult = unchecked((int)0x8007000E) };
        Assert.Equal(unchecked((int)0x8007000E), Assert.ThrowsAny<Exception>(() => new WinRtToastBackend(w).Show(Aumid, Xml)).HResult);
        Assert.Empty(w.Steps);
        Assert.Equal(0, w.Uninitialized);
    }

    [Fact]
    public void PublisherTurnsAnAbiFailureIntoAResult()
    {
        var w = new FakeWinRt { FailHr = unchecked((int)0x80070490) };
        w.FailAt = Run(new FakeWinRt(), show: false).Steps.Count + Run(new FakeWinRt(), show: true).Steps.Count - 1; // Show, after GetSetting
        var r = new NotificationPublisher(new NotificationPublisherOptions { Aumid = Aumid }, new WinRtToastBackend(w), new StartMenuShortcutScanner([]))
            .Send(new NotificationDefinition("t", "b"));
        Assert.False(r.Submitted);
        Assert.Equal(unchecked((int)0x80070490), r.HResult);
        Assert.Equal(NotificationSettingState.Enabled, r.Setting);
        Assert.StartsWith("COMException: ", r.FailureReason);
        Assert.True(w.IsClean, w.State);
    }

    private static FakeWinRt Run(FakeWinRt w, bool show)
    {
        var b = new WinRtToastBackend(w);
        if (show) b.Show(Aumid, Xml); else b.GetSetting(Aumid);
        return w;
    }
}

/// <summary>Real combase, XmlDocument and ToastNotification; only ToastNotificationManager is the fake (nothing is displayed).</summary>
internal sealed unsafe partial class HybridWinRt : IWinRtRuntime
{
    private readonly CombaseRuntime _real = new();
    private readonly HashSet<nint> _managerNames = [];
    public FakeWinRt Fake { get; } = new() { InitResult = WinRtAbi.RPC_E_CHANGED_MODE }; // the real runtime owns the apartment
    public List<int> InitResults { get; } = [];
    public int Strings;
    public int Depth;
    public List<string> Contents { get; } = [];

    public HybridWinRt() => Fake.OnShow = toast => Contents.Add(ReadXml(toast));

    public int RoInitialize(int t) { int hr = _real.RoInitialize(t); InitResults.Add(hr); if (hr >= 0) Depth++; return hr; }
    public void RoUninitialize() { Depth--; _real.RoUninitialize(); }

    public int WindowsCreateString(string value, out nint hstring)
    {
        if (value is WinRtAbi.ToastNotificationManagerClass or "Test.Notifications.Unit") // only the fake reads these
        {
            int fake = Fake.WindowsCreateString(value, out hstring);
            _managerNames.Add(hstring);
            return fake;
        }
        int hr = _real.WindowsCreateString(value, out hstring);
        if (hr >= 0) Strings++;
        return hr;
    }

    public void WindowsDeleteString(nint h)
    {
        if (_managerNames.Remove(h)) { Fake.WindowsDeleteString(h); return; }
        Strings--;
        _real.WindowsDeleteString(h);
    }

    public int RoActivateInstance(nint c, out nint o) => _real.RoActivateInstance(c, out o);
    public int RoGetActivationFactory(nint c, in Guid iid, out nint o) =>
        _managerNames.Contains(c) ? Fake.RoGetActivationFactory(c, in iid, out o) : _real.RoGetActivationFactory(c, in iid, out o);

    // IToastNotification[6]=get_Content -> IXmlDocument; IXmlNodeSerializer 5CC5B382-E6DD-4991-ABEF-06D8D2E7BD0C [6]=GetXml
    private static string ReadXml(nint toast)
    {
        nint doc = 0, ser = 0, h = 0;
        Guid iid = new("5CC5B382-E6DD-4991-ABEF-06D8D2E7BD0C");
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint*, int>)WinRtScope.Slot(toast, 6))(toast, &doc));
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(doc, in iid, out ser));
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint*, int>)WinRtScope.Slot(ser, 6))(ser, &h));
            char* p = WindowsGetStringRawBuffer(h, out uint n);
            return new string(p, 0, (int)n);
        }
        finally
        {
            if (h != 0) new CombaseRuntime().WindowsDeleteString(h);
            if (ser != 0) Marshal.Release(ser);
            Marshal.Release(doc);
        }
    }

    [LibraryImport("combase.dll")]
    private static partial char* WindowsGetStringRawBuffer(nint h, out uint length);
}

public class WinRtToastBackendRealRuntimeTests
{
    private const string Aumid = "Test.Notifications.Unit";

    private static readonly NotificationDefinition[] Contents =
    [
        new("Notif ASCII", "Hello"),
        new("通知テスト", "日本語の本文です"),
        new("Special & <chars>", "a & b < c > d \"q\" 'a' &amp; literal"),
        new("Emoji \U0001F600", "pair \U0001F680 \U0001F1EF\U0001F1F5"),
        new("Silent + launch", "x") { Silent = true, LaunchUri = "my-app-x://activate?a=1&b=2" },
        new("Long", new string('あ', 5000)),
    ];

    private static HybridWinRt ShowAll()
    {
        var w = new HybridWinRt();
        var b = new WinRtToastBackend(w);
        foreach (var c in Contents) b.Show(Aumid, c.ToToastXml());
        Assert.Equal(Contents.Length, w.Contents.Count);
        for (int i = 0; i < Contents.Length; i++)
            Assert.True(System.Xml.Linq.XNode.DeepEquals(System.Xml.Linq.XElement.Parse(Contents[i].ToToastXml()), System.Xml.Linq.XElement.Parse(w.Contents[i])), w.Contents[i]);
        Assert.Equal(0, w.Strings);
        Assert.Equal(0, w.Depth);
        Assert.True(w.Fake.IsClean, w.Fake.State);
        return w;
    }

    private static T OnThread<T>(ApartmentState state, Func<T> f)
    {
        T result = default!;
        Exception? error = null;
        var t = new Thread(() => { try { result = f(); } catch (Exception e) { error = e; } });
        t.SetApartmentState(state);
        t.Start();
        t.Join();
        return error is null ? result : throw new InvalidOperationException(error.ToString());
    }

    [Fact]
    public void ContentSurvivesOnSta() => Assert.All(OnThread(ApartmentState.STA, ShowAll).InitResults, hr => Assert.Equal(WinRtAbi.RPC_E_CHANGED_MODE, hr));

    [Fact]
    public void ContentSurvivesOnMta() => Assert.All(OnThread(ApartmentState.MTA, ShowAll).InitResults, hr => Assert.InRange(hr, 0, 1));

    [Fact]
    public void ApartmentOfTheCallingThreadIsUnchanged()
    {
        foreach (var state in new[] { ApartmentState.STA, ApartmentState.MTA })
            Assert.Equal(state, OnThread(state, () => { ShowAll(); return Thread.CurrentThread.GetApartmentState(); }));
    }

    [Fact]
    public void ConcurrentCallsAreIndependent() => Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ => ShowAll());

    // The projection (still available to this test project) and the ABI path must report the same failure for the same input.
    [Theory]
    [InlineData("<toast")]
    [InlineData("")]
    [InlineData("<a></b>")]
    public void InvalidXmlFailsLikeTheProjection(string xml)
    {
#pragma warning disable CA1416 // needs Windows 10.0.10240; the tests run on Windows 11 only
        var projection = Record.Exception(() => new Windows.Data.Xml.Dom.XmlDocument().LoadXml(xml));
#pragma warning restore CA1416
        var w = new HybridWinRt();
        var abi = Record.Exception(() => new WinRtToastBackend(w).Show(Aumid, xml));
        Assert.Equal(projection?.HResult, abi?.HResult);
        Assert.Equal(projection?.GetType(), abi?.GetType());
        Assert.Equal(0, w.Strings);
        Assert.Equal(0, w.Depth);
        if (projection is not null) Assert.Empty(w.Contents);
    }
}

/// <summary>IIDs and vtable positions against the metadata that ships with Windows (System32\WinMetadata).</summary>
public class WinRtAbiMetadataTests
{
    private static (Guid Iid, string[] Methods) Read(string winmd, string ns, string name)
    {
        using var pe = new PEReader(File.OpenRead(Path.Combine(Environment.SystemDirectory, "WinMetadata", winmd)));
        var md = pe.GetMetadataReader(MetadataReaderOptions.None);
        var type = md.TypeDefinitions.Select(md.GetTypeDefinition).Single(t => md.GetString(t.Name) == name && md.GetString(t.Namespace) == ns);
        Guid iid = default;
        foreach (var a in type.GetCustomAttributes().Select(md.GetCustomAttribute))
        {
            if (a.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference || md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name) != "GuidAttribute") continue;
            var blob = md.GetBlobReader(a.Value);
            blob.ReadUInt16(); // prolog
            iid = new Guid(blob.ReadBytes(16));
        }
        string[] methods = type.GetMethods().Select(md.GetMethodDefinition)
            .Select(m => $"{md.GetString(m.Name)}/{m.GetParameters().Select(md.GetParameter).Count(p => p.SequenceNumber > 0)}").ToArray();
        return (iid, methods);
    }

    [Fact]
    public void IidsAndSlotsMatchWindowsMetadata()
    {
        const int first = 6; // after IUnknown and IInspectable
        var io = Read("Windows.Data.winmd", "Windows.Data.Xml.Dom", "IXmlDocumentIO");
        Assert.Equal(io.Iid, WinRtAbi.IID_IXmlDocumentIO);
        Assert.Equal("LoadXml/1", io.Methods[WinRtAbi.IXmlDocumentIO_LoadXml - first]);

        Assert.Equal(Read("Windows.Data.winmd", "Windows.Data.Xml.Dom", "IXmlDocument").Iid, WinRtAbi.IID_IXmlDocument);

        var factory = Read("Windows.UI.winmd", "Windows.UI.Notifications", "IToastNotificationFactory");
        Assert.Equal(factory.Iid, WinRtAbi.IID_IToastNotificationFactory);
        Assert.Equal("CreateToastNotification/1", factory.Methods[WinRtAbi.IToastNotificationFactory_CreateToastNotification - first]);

        var statics = Read("Windows.UI.winmd", "Windows.UI.Notifications", "IToastNotificationManagerStatics");
        Assert.Equal(statics.Iid, WinRtAbi.IID_IToastNotificationManagerStatics);
        Assert.Equal("CreateToastNotifier/1", statics.Methods[WinRtAbi.IToastNotificationManagerStatics_CreateToastNotifierWithId - first]);

        var notifier = Read("Windows.UI.winmd", "Windows.UI.Notifications", "IToastNotifier").Methods;
        Assert.Equal("Show/1", notifier[WinRtAbi.IToastNotifier_Show - first]);
        Assert.Equal("get_Setting/0", notifier[WinRtAbi.IToastNotifier_get_Setting - first]);
    }

    [Fact]
    public void LibraryDoesNotReferenceAProjection()
    {
        var names = typeof(NotificationPublisher).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.DoesNotContain("Microsoft.Windows.SDK.NET", names);
        Assert.DoesNotContain("WinRT.Runtime", names);
    }
}
