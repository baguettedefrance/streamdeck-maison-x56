using System.Diagnostics;
using System.Runtime.InteropServices;

namespace StreamdeckMaison;

/// <summary>
/// Accès au mixer de Windows (Core Audio) : volume par appli, volume général,
/// micro, sortie par défaut. Tout passe par les API natives, sans bibliothèque externe.
/// </summary>
public sealed class Audio : IDisposable
{
    readonly IMMDeviceEnumerator _enum = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
    static Guid _ctx = Guid.Empty;

    // Cache : nom d'appli (minuscules) -> contrôles de volume de ses sessions audio
    readonly Dictionary<string, List<ISimpleAudioVolume>> _sessions = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<uint, string> _pidNames = new();
    readonly HashSet<string> _knownSessionIds = new();
    DateTime _lastRefresh = DateTime.MinValue;

    /// <summary>Dernier volume demandé par appli : appliqué aussi aux nouvelles sessions (nouvel onglet YouTube…).</summary>
    readonly Dictionary<string, float> _wanted = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Noms des applis qui ont une session audio (pour la liste déroulante).</summary>
    public IReadOnlyCollection<string> AppNames => _sessions.Keys;

    // ---------- Volume par appli ----------

    public void SetAppVolume(string app, float vol)
    {
        _wanted[app] = vol;
        double age = (DateTime.UtcNow - _lastRefresh).TotalSeconds;
        // Appli absente du cache : on relit au plus une fois par seconde (sinon ça tournerait pour rien si elle est fermée).
        if (age > 5 || (!_sessions.ContainsKey(app) && age > 1)) Refresh();
        if (!_sessions.TryGetValue(app, out var list)) return;
        bool broken = false;
        foreach (var s in list)
        {
            try { s.SetMasterVolume(vol, ref _ctx); }
            catch { broken = true; }
        }
        if (broken) Refresh();
    }

    /// <summary>Coupe / remet le son d'une appli. Renvoie le nouvel état (true = coupé), null si l'appli ne joue pas de son.</summary>
    public bool? ToggleAppMute(string app)
    {
        if (string.IsNullOrWhiteSpace(app)) return null;
        Refresh();
        if (!_sessions.TryGetValue(app, out var list) || list.Count == 0) return null;
        bool muted = false;
        try { list[0].GetMute(out muted); } catch { }
        foreach (var s in list)
            try { s.SetMute(!muted, ref _ctx); } catch { }
        return !muted;
    }

    /// <summary>Relit la liste des sessions audio de toutes les sorties actives.</summary>
    public void Refresh()
    {
        _lastRefresh = DateTime.UtcNow;
        foreach (var l in _sessions.Values)
            foreach (var s in l) Release(s);
        _sessions.Clear();
        var seenIds = new HashSet<string>();
        var newOnes = new List<(string app, ISimpleAudioVolume vol)>();

        IMMDeviceCollection col = null;
        try
        {
            _enum.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out col);
            col.GetCount(out uint n);
            for (uint i = 0; i < n; i++)
            {
                IMMDevice dev = null;
                IAudioSessionManager2 mgr = null;
                IAudioSessionEnumerator se = null;
                try
                {
                    col.Item(i, out dev);
                    var iid = typeof(IAudioSessionManager2).GUID;
                    dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object o);
                    mgr = (IAudioSessionManager2)o;
                    mgr.GetSessionEnumerator(out se);
                    se.GetCount(out int sc);
                    for (int k = 0; k < sc; k++)
                    {
                        IAudioSessionControl2 ctl = null;
                        try
                        {
                            se.GetSession(k, out ctl);
                            ctl.GetProcessId(out uint pid);
                            if (pid == 0) { Release(ctl); continue; }
                            string name = ProcessName(pid);
                            if (name == null) { Release(ctl); continue; }
                            ctl.GetSessionInstanceIdentifier(out string sid);
                            var vol = (ISimpleAudioVolume)ctl;
                            if (!_sessions.TryGetValue(name, out var l)) _sessions[name] = l = new();
                            l.Add(vol);
                            if (sid != null)
                            {
                                seenIds.Add(sid);
                                if (!_knownSessionIds.Contains(sid)) newOnes.Add((name, vol));
                            }
                        }
                        catch { Release(ctl); }
                    }
                }
                catch { }
                finally { Release(se); Release(mgr); Release(dev); }
            }
        }
        catch { }
        finally { Release(col); }

        bool first = _knownSessionIds.Count == 0;
        _knownSessionIds.Clear();
        _knownSessionIds.UnionWith(seenIds);
        // Nouvelle session d'une appli pilotée par un potar : on lui met tout de suite le bon volume.
        if (!first)
            foreach (var (app, vol) in newOnes)
                if (_wanted.TryGetValue(app, out float v))
                    try { vol.SetMasterVolume(v, ref _ctx); } catch { }
        // Vieux PID : on vide le cache de temps en temps
        if (_pidNames.Count > 500) _pidNames.Clear();
    }

    string ProcessName(uint pid)
    {
        if (_pidNames.TryGetValue(pid, out var n)) return n;
        try { using var p = Process.GetProcessById((int)pid); n = p.ProcessName; }
        catch { n = null; }
        _pidNames[pid] = n;
        return n;
    }

    // ---------- Volume général / micro ----------

    public void SetMasterVolume(float vol)
    {
        WithEndpoint(EDataFlow.Render, ERole.Multimedia, ep => ep.SetMasterVolumeLevelScalar(vol, ref _ctx));
    }

    public void SetMicVolume(float vol)
    {
        WithEndpoint(EDataFlow.Capture, ERole.Communications, ep => ep.SetMasterVolumeLevelScalar(vol, ref _ctx));
    }

    /// <summary>Monte / baisse le volume général. Renvoie le nouveau niveau (0..1), -1 si échec.</summary>
    public float StepMaster(float delta)
    {
        float result = -1;
        WithEndpoint(EDataFlow.Render, ERole.Multimedia, ep =>
        {
            ep.GetMasterVolumeLevelScalar(out float v);
            v = Math.Clamp(v + delta, 0f, 1f);
            ep.SetMasterVolumeLevelScalar(v, ref _ctx);
            if (delta > 0) ep.SetMute(false, ref _ctx);
            result = v;
        });
        return result;
    }

    /// <summary>Inverse le mute. Renvoie le nouvel état (true = coupé), null si pas de périphérique.</summary>
    public bool? ToggleMute(bool mic)
    {
        bool? result = null;
        var flow = mic ? EDataFlow.Capture : EDataFlow.Render;
        // Micro : on coupe le micro "communications" ET le micro par défaut s'ils sont différents.
        WithEndpoint(flow, mic ? ERole.Communications : ERole.Multimedia, ep =>
        {
            ep.GetMute(out bool m);
            result = !m;
            ep.SetMute(!m, ref _ctx);
        });
        if (mic && result.HasValue)
            WithEndpoint(flow, ERole.Console, ep => ep.SetMute(result.Value, ref _ctx));
        return result;
    }

    void WithEndpoint(EDataFlow flow, ERole role, Action<IAudioEndpointVolume> act)
    {
        IMMDevice dev = null;
        IAudioEndpointVolume ep = null;
        try
        {
            _enum.GetDefaultAudioEndpoint(flow, role, out dev);
            var iid = typeof(IAudioEndpointVolume).GUID;
            dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object o);
            ep = (IAudioEndpointVolume)o;
            act(ep);
        }
        catch { }
        finally { Release(ep); Release(dev); }
    }

    // ---------- Sortie audio ----------

    /// <summary>Passe à la sortie audio suivante. Renvoie son nom, ou null.</summary>
    public string NextOutput()
    {
        var list = new List<(string id, string name)>();
        string current = null;
        IMMDeviceCollection col = null;
        IMMDevice def = null;
        try
        {
            _enum.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out def);
            def.GetId(out current);
            _enum.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out col);
            col.GetCount(out uint n);
            for (uint i = 0; i < n; i++)
            {
                IMMDevice d = null;
                try
                {
                    col.Item(i, out d);
                    d.GetId(out string id);
                    list.Add((id, FriendlyName(d) ?? id));
                }
                catch { }
                finally { Release(d); }
            }
        }
        catch { return null; }
        finally { Release(col); Release(def); }

        if (list.Count < 2) return list.Count == 1 ? list[0].name : null;
        int idx = list.FindIndex(x => x.id == current);
        var next = list[(idx + 1) % list.Count];
        try
        {
            var pc = (IPolicyConfig)new PolicyConfigClientCo();
            pc.SetDefaultEndpoint(next.id, ERole.Console);
            pc.SetDefaultEndpoint(next.id, ERole.Multimedia);
            pc.SetDefaultEndpoint(next.id, ERole.Communications);
            Release(pc);
        }
        catch { return null; }
        _lastRefresh = DateTime.MinValue;
        return next.name;
    }

    static string FriendlyName(IMMDevice d)
    {
        IPropertyStore ps = null;
        try
        {
            d.OpenPropertyStore(0 /* STGM_READ */, out ps);
            var key = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
            ps.GetValue(ref key, out PROPVARIANT pv);
            string s = pv.vt == 31 ? Marshal.PtrToStringUni(pv.p) : null;
            PropVariantClear(ref pv);
            return s;
        }
        catch { return null; }
        finally { Release(ps); }
    }

    static void Release(object o)
    {
        if (o != null && Marshal.IsComObject(o)) try { Marshal.ReleaseComObject(o); } catch { }
    }

    public void Dispose()
    {
        foreach (var l in _sessions.Values) foreach (var s in l) Release(s);
        _sessions.Clear();
        Release(_enum);
    }

    // ---------- COM ----------
    const uint CLSCTX_ALL = 23, DEVICE_STATE_ACTIVE = 1;

    enum EDataFlow { Render = 0, Capture = 1 }
    enum ERole { Console = 0, Multimedia = 1, Communications = 2 }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p, p2; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClientCo { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(EDataFlow flow, uint mask, out IMMDeviceCollection col);
        void GetDefaultAudioEndpoint(EDataFlow flow, ERole role, out IMMDevice dev);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice dev);
        void RegisterEndpointNotificationCallback(IntPtr cb);
        void UnregisterEndpointNotificationCallback(IntPtr cb);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out uint n);
        void Item(uint i, out IMMDevice dev);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, uint ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        void OpenPropertyStore(uint access, out IPropertyStore ps);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out uint state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out uint n);
        void GetAt(uint i, out PROPERTYKEY k);
        void GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        void Commit();
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        void GetAudioSessionControl(IntPtr guid, uint flags, out IntPtr ctl);
        void GetSimpleAudioVolume(IntPtr guid, uint flags, out IntPtr vol);
        void GetSessionEnumerator(out IAudioSessionEnumerator e);
        void RegisterSessionNotification(IntPtr n);
        void UnregisterSessionNotification(IntPtr n);
        void RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr n);
        void UnregisterDuckNotification(IntPtr n);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        void GetCount(out int n);
        void GetSession(int i, out IAudioSessionControl2 s);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        // IAudioSessionControl
        void GetState(out int state);
        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid ctx);
        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid ctx);
        void GetGroupingParam(out Guid g);
        void SetGroupingParam(ref Guid g, ref Guid ctx);
        void RegisterAudioSessionNotification(IntPtr n);
        void UnregisterAudioSessionNotification(IntPtr n);
        // IAudioSessionControl2
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        void SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid ctx);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr n);
        void UnregisterControlChangeNotify(IntPtr n);
        void GetChannelCount(out uint n);
        void SetMasterVolumeLevel(float db, ref Guid ctx);
        void SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
        void SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        void GetChannelVolumeLevel(uint ch, out float db);
        void GetChannelVolumeLevelScalar(uint ch, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        void GetVolumeStepInfo(out uint step, out uint count);
        void VolumeStepUp(ref Guid ctx);
        void VolumeStepDown(ref Guid ctx);
        void QueryHardwareSupport(out uint mask);
        void GetVolumeRange(out float min, out float max, out float inc);
    }

    // Interface non documentée mais stable depuis Windows 7, utilisée par tous les outils de changement de sortie.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat(IntPtr a, IntPtr b);
        void GetDeviceFormat(IntPtr a, int b, IntPtr c);
        void ResetDeviceFormat(IntPtr a);
        void SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        void GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        void SetProcessingPeriod(IntPtr a, IntPtr b);
        void GetShareMode(IntPtr a, IntPtr b);
        void SetShareMode(IntPtr a, IntPtr b);
        void GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        void SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, ERole role);
        void SetEndpointVisibility(IntPtr a, int b);
    }
}
