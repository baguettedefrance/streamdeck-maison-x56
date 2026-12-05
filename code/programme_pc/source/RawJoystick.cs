using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StreamdeckMaison;

/// <summary>Un axe d'une manette HID.</summary>
public sealed class HidAxis
{
    public string Key;        // "page:usage:collection"
    public string Name;       // X, Y, Rz, Slider…
    public ushort Page, Usage, Link;
    public byte ReportId;
    public int Min, Max, BitSize;
    public int Value;
    public bool HasValue;
}

/// <summary>Une manette vue par Raw Input.</summary>
public sealed class HidDevice
{
    public IntPtr Handle;
    public string Path;
    public string Id;         // VID_xxxx&PID_xxxx
    public string Name;
    public IntPtr Preparsed;
    public readonly List<HidAxis> Axes = new();
    public readonly bool[] Buttons = new bool[256];
    public int MaxButton;
    internal ushort[] UsageBuf;
    internal readonly Dictionary<byte, List<int>> ButtonsByReport = new();
    internal readonly Dictionary<byte, List<HidAxis>> AxesByReport = new();
    public override string ToString() => Name;
}

/// <summary>
/// Lit les manettes avec l'API Raw Input de Windows : pas de boucle de lecture,
/// Windows nous prévient seulement quand la manette envoie quelque chose, même quand
/// l'appli est en arrière-plan.
/// </summary>
public sealed class RawJoystick : NativeWindow, IDisposable
{
    public readonly Dictionary<IntPtr, HidDevice> Devices = new();
    /// <summary>Appelé à chaque rapport reçu (sur le thread de l'interface).</summary>
    public event Action<HidDevice> StateChanged;
    public event Action DevicesChanged;

    IntPtr _buf = IntPtr.Zero;
    uint _bufSize;

    public RawJoystick()
    {
        var cp = new CreateParams { Caption = "StreamdeckMaisonInput", Parent = new IntPtr(-3) /* HWND_MESSAGE */ };
        CreateHandle(cp);
        var devs = new[]
        {
            new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 4, dwFlags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, hwndTarget = Handle }, // joystick
            new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 5, dwFlags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, hwndTarget = Handle }, // gamepad
            new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 8, dwFlags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, hwndTarget = Handle }, // multi-axes
        };
        RegisterRawInputDevices(devs, (uint)devs.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT)
        {
            try { OnInput(m.LParam); } catch { }
        }
        else if (m.Msg == WM_INPUT_DEVICE_CHANGE)
        {
            try
            {
                if ((int)m.WParam == GIDC_ARRIVAL) GetDevice(m.LParam);
                else if ((int)m.WParam == GIDC_REMOVAL && Devices.Remove(m.LParam, out var d))
                {
                    if (d.Preparsed != IntPtr.Zero) Marshal.FreeHGlobal(d.Preparsed);
                    DevicesChanged?.Invoke();
                }
            }
            catch { }
        }
        base.WndProc(ref m);
    }

    void OnInput(IntPtr hRaw)
    {
        uint size = 0;
        uint hdr = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        GetRawInputData(hRaw, RID_INPUT, IntPtr.Zero, ref size, hdr);
        if (size == 0) return;
        if (size > _bufSize)
        {
            if (_buf != IntPtr.Zero) Marshal.FreeHGlobal(_buf);
            _buf = Marshal.AllocHGlobal((int)size);
            _bufSize = size;
        }
        if (GetRawInputData(hRaw, RID_INPUT, _buf, ref size, hdr) != size) return;

        var header = Marshal.PtrToStructure<RAWINPUTHEADER>(_buf);
        if (header.dwType != RIM_TYPEHID) return;
        var dev = GetDevice(header.hDevice);
        if (dev == null) return;

        IntPtr hid = _buf + (int)hdr;
        uint sizeHid = (uint)Marshal.ReadInt32(hid, 0);
        uint count = (uint)Marshal.ReadInt32(hid, 4);
        IntPtr data = hid + 8;

        for (uint i = 0; i < count; i++)
        {
            IntPtr report = data + (int)(i * sizeHid);
            byte rid = Marshal.ReadByte(report);
            Parse(dev, report, sizeHid, rid);
        }
        StateChanged?.Invoke(dev);
    }

    static void Parse(HidDevice dev, IntPtr report, uint len, byte rid)
    {
        if (dev.AxesByReport.TryGetValue(rid, out var axes))
        {
            foreach (var a in axes)
            {
                if (HidP_GetUsageValue(HidP_Input, a.Page, a.Link, a.Usage, out uint v, dev.Preparsed, report, len) != HIDP_STATUS_SUCCESS)
                    continue;
                int val = (int)v;
                if (a.Min < 0 && a.BitSize > 0 && a.BitSize < 32 && (v & (1u << (a.BitSize - 1))) != 0)
                    val = (int)(v | (~0u << a.BitSize)); // extension de signe
                a.Value = val;
                a.HasValue = true;
            }
        }
        if (dev.ButtonsByReport.TryGetValue(rid, out var btns) && dev.UsageBuf != null)
        {
            uint n = (uint)dev.UsageBuf.Length;
            if (HidP_GetUsages(HidP_Input, 9, 0, dev.UsageBuf, ref n, dev.Preparsed, report, len) == HIDP_STATUS_SUCCESS)
            {
                foreach (var b in btns) dev.Buttons[b] = false;
                for (int k = 0; k < n; k++)
                {
                    int u = dev.UsageBuf[k];
                    if (u > 0 && u < dev.Buttons.Length) dev.Buttons[u] = true;
                }
            }
        }
    }

    HidDevice GetDevice(IntPtr h)
    {
        if (Devices.TryGetValue(h, out var d)) return d;
        d = Describe(h);
        if (d == null) return null;
        Devices[h] = d;
        DevicesChanged?.Invoke();
        return d;
    }

    static HidDevice Describe(IntPtr h)
    {
        // Nom technique du périphérique (contient VID/PID)
        uint chars = 0;
        GetRawInputDeviceInfoW(h, RIDI_DEVICENAME, IntPtr.Zero, ref chars);
        if (chars == 0) return null;
        IntPtr nameBuf = Marshal.AllocHGlobal((int)chars * 2 + 2);
        string path;
        try
        {
            GetRawInputDeviceInfoW(h, RIDI_DEVICENAME, nameBuf, ref chars);
            path = Marshal.PtrToStringUni(nameBuf) ?? "";
        }
        finally { Marshal.FreeHGlobal(nameBuf); }

        uint ppSize = 0;
        GetRawInputDeviceInfoW(h, RIDI_PREPARSEDDATA, IntPtr.Zero, ref ppSize);
        if (ppSize == 0) return null;
        IntPtr pp = Marshal.AllocHGlobal((int)ppSize);
        if (GetRawInputDeviceInfoW(h, RIDI_PREPARSEDDATA, pp, ref ppSize) == unchecked((uint)-1))
        {
            Marshal.FreeHGlobal(pp);
            return null;
        }

        var dev = new HidDevice { Handle = h, Path = path, Preparsed = pp, Id = ExtractId(path) };
        dev.Name = ProductName(path) ?? dev.Id;

        if (HidP_GetCaps(pp, out HIDP_CAPS caps) != HIDP_STATUS_SUCCESS) return dev;

        // Axes
        if (caps.NumberInputValueCaps > 0)
        {
            ushort n = caps.NumberInputValueCaps;
            var buf = new byte[n * 72];
            if (HidP_GetValueCaps(HidP_Input, buf, ref n, pp) == HIDP_STATUS_SUCCESS)
            {
                var seen = new HashSet<string>();
                for (int i = 0; i < n; i++)
                {
                    int o = i * 72;
                    ushort page = BitConverter.ToUInt16(buf, o + 0);
                    byte rid = buf[o + 2];
                    ushort link = BitConverter.ToUInt16(buf, o + 6);
                    bool isRange = buf[o + 12] != 0;
                    ushort bitSize = BitConverter.ToUInt16(buf, o + 18);
                    ushort reportCount = BitConverter.ToUInt16(buf, o + 20);
                    int lmin = BitConverter.ToInt32(buf, o + 40);
                    int lmax = BitConverter.ToInt32(buf, o + 44);
                    ushort uMin = BitConverter.ToUInt16(buf, o + 56);
                    ushort uMax = isRange ? BitConverter.ToUInt16(buf, o + 58) : uMin;
                    if (!isRange && reportCount > 1) continue; // tableaux de valeurs : pas pour nous
                    if (lmax <= lmin) { lmin = 0; lmax = bitSize >= 31 ? int.MaxValue : (1 << bitSize) - 1; }
                    for (int u = uMin; u <= uMax; u++)
                    {
                        string key = $"{page}:{u}:{link}";
                        if (!seen.Add(key)) continue;
                        var a = new HidAxis
                        {
                            Key = key, Page = page, Usage = (ushort)u, Link = link, ReportId = rid,
                            Min = lmin, Max = lmax, BitSize = bitSize, Name = AxisName(page, (ushort)u)
                        };
                        dev.Axes.Add(a);
                        if (!dev.AxesByReport.TryGetValue(rid, out var l)) dev.AxesByReport[rid] = l = new();
                        l.Add(a);
                    }
                }
                // Noms en double (ex. plusieurs "Slider") : on les numérote
                foreach (var g in dev.Axes.GroupBy(a => a.Name).Where(g => g.Count() > 1))
                {
                    int k = 1;
                    foreach (var a in g) a.Name += " " + k++;
                }
            }
        }

        // Boutons
        if (caps.NumberInputButtonCaps > 0)
        {
            ushort n = caps.NumberInputButtonCaps;
            var buf = new byte[n * 72];
            if (HidP_GetButtonCaps(HidP_Input, buf, ref n, pp) == HIDP_STATUS_SUCCESS)
            {
                for (int i = 0; i < n; i++)
                {
                    int o = i * 72;
                    ushort page = BitConverter.ToUInt16(buf, o + 0);
                    if (page != 9) continue;
                    byte rid = buf[o + 2];
                    bool isRange = buf[o + 12] != 0;
                    ushort uMin = BitConverter.ToUInt16(buf, o + 56);
                    ushort uMax = isRange ? BitConverter.ToUInt16(buf, o + 58) : uMin;
                    if (!dev.ButtonsByReport.TryGetValue(rid, out var l)) dev.ButtonsByReport[rid] = l = new();
                    for (int u = uMin; u <= uMax && u < dev.Buttons.Length; u++)
                    {
                        l.Add(u);
                        if (u > dev.MaxButton) dev.MaxButton = u;
                    }
                }
                uint max = HidP_MaxUsageListLength(HidP_Input, 9, pp);
                dev.UsageBuf = new ushort[Math.Max(max, 1)];
            }
        }
        return dev;
    }

    static string ExtractId(string path)
    {
        var p = path.ToUpperInvariant();
        int v = p.IndexOf("VID_", StringComparison.Ordinal);
        int q = p.IndexOf("PID_", StringComparison.Ordinal);
        if (v >= 0 && q >= 0 && v + 8 <= p.Length && q + 8 <= p.Length)
            return p.Substring(v, 8) + "&" + p.Substring(q, 8);
        return p;
    }

    static string ProductName(string path)
    {
        try
        {
            using var h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid) return null;
            var buf = new byte[256];
            if (!HidD_GetProductString(h, buf, (uint)buf.Length)) return null;
            var s = System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim();
            return s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    static string AxisName(ushort page, ushort u)
    {
        if (page == 1)
            return u switch
            {
                0x30 => "X", 0x31 => "Y", 0x32 => "Z", 0x33 => "Rx", 0x34 => "Ry", 0x35 => "Rz",
                0x36 => "Slider", 0x37 => "Dial", 0x38 => "Wheel", 0x39 => "Chapeau",
                _ => $"Axe 0x{u:X2}"
            };
        if (page == 2)
            return u switch { 0xBA => "Rudder", 0xBB => "Throttle", 0xC4 => "Accelerator", 0xC5 => "Brake", _ => $"Sim 0x{u:X2}" };
        return $"Axe {page:X}:{u:X}";
    }

    public void Dispose()
    {
        foreach (var d in Devices.Values)
            if (d.Preparsed != IntPtr.Zero) Marshal.FreeHGlobal(d.Preparsed);
        Devices.Clear();
        if (_buf != IntPtr.Zero) { Marshal.FreeHGlobal(_buf); _buf = IntPtr.Zero; }
        DestroyHandle();
    }

    // ---------- Win32 ----------
    const int WM_INPUT = 0x00FF, WM_INPUT_DEVICE_CHANGE = 0x00FE, GIDC_ARRIVAL = 1, GIDC_REMOVAL = 2;
    const uint RIDEV_INPUTSINK = 0x100, RIDEV_DEVNOTIFY = 0x2000;
    const uint RID_INPUT = 0x10000003, RIDI_PREPARSEDDATA = 0x20000005, RIDI_DEVICENAME = 0x20000007;
    const uint RIM_TYPEHID = 2;
    const int HidP_Input = 0;
    const int HIDP_STATUS_SUCCESS = 0x00110000;

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public IntPtr hwndTarget; }

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER { public uint dwType, dwSize; public IntPtr hDevice, wParam; }

    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
            NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
            NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr hRawInput, uint cmd, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfoW(IntPtr hDevice, uint cmd, IntPtr data, ref uint size);

    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, [Out] byte[] caps, ref ushort len, IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int type, [Out] byte[] caps, ref ushort len, IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, IntPtr report, uint len);
    [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [In, Out] ushort[] list, ref uint len, IntPtr pp, IntPtr report, uint reportLen);
    [DllImport("hid.dll")] static extern uint HidP_MaxUsageListLength(int type, ushort page, IntPtr pp);
    [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, [Out] byte[] buf, uint len);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
}
