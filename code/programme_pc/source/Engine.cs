using System.Runtime.InteropServices;

namespace StreamdeckMaison;

/// <summary>Le cœur : transforme les potars et boutons en actions sur le son.</summary>
public sealed class Engine : IDisposable
{
    public readonly AppConfig Cfg;
    public readonly RawJoystick Joy;
    public readonly Audio Audio;
    readonly Osd _osd;

    public HidDevice Active { get; private set; }
    public bool Paused { get; set; }
    /// <summary>Pendant qu'on détecte un bouton dans les réglages : aucune action.</summary>
    public bool Detecting { get; set; }
    /// <summary>Pourcentage appliqué par potar (NaN = rien encore).</summary>
    public readonly double[] LastPct = { double.NaN, double.NaN, double.NaN, double.NaN };
    readonly bool[] _prevButtons = new bool[256];
    readonly List<int>[] _hist = { new(), new(), new(), new() };
    readonly int[] _sortBuf = new int[32];

    public event Action<HidDevice> Input;
    public event Action DevicesChanged;
    public event Action ConfigChanged;
    public event Action PauseChanged;
    public event Action OpenSettingsRequested;
    public void RaisePauseChanged() => PauseChanged?.Invoke();

    public Engine(AppConfig cfg)
    {
        Cfg = cfg;
        Audio = new Audio();
        _osd = new Osd(cfg.NotifStyle);
        Joy = new RawJoystick();
        Joy.StateChanged += OnState;
        Joy.DevicesChanged += () =>
        {
            if (Active != null && !Joy.Devices.ContainsKey(Active.Handle)) Active = null;
            DevicesChanged?.Invoke();
        };
        Audio.Refresh();
    }

    public void SelectDevice(HidDevice d)
    {
        Active = d;
        Cfg.DeviceId = d?.Id ?? "";
        Array.Fill(LastPct, double.NaN);
        foreach (var h in _hist) h.Clear();
        if (d != null) Array.Copy(d.Buttons, _prevButtons, _prevButtons.Length);
        ConfigChanged?.Invoke();
        DevicesChanged?.Invoke();
    }

    void OnState(HidDevice dev)
    {
        if (Active == null)
        {
            if (string.IsNullOrEmpty(Cfg.DeviceId) && dev.Axes.Count >= 4) { SelectDevice(dev); }
            else if (dev.Id == Cfg.DeviceId) { Active = dev; Array.Copy(dev.Buttons, _prevButtons, _prevButtons.Length); DevicesChanged?.Invoke(); }
        }
        if (dev == Active && !Detecting)
        {
            if (!Paused)
                for (int i = 0; i < Cfg.Axes.Count && i < LastPct.Length; i++) ProcessAxis(i, dev);
            foreach (var b in Cfg.Buttons.ToArray())
            {
                int n = b.Button;
                if (n <= 0 || n >= dev.Buttons.Length) continue;
                // En pause, seul le bouton "Pause des potars" reste actif (pour pouvoir reprendre).
                if (dev.Buttons[n] && !_prevButtons[n] && (!Paused || b.Action == Actions.TogglePause)) Do(b.Action, b.Param);
            }
        }
        if (dev == Active) Array.Copy(dev.Buttons, _prevButtons, _prevButtons.Length);
        Input?.Invoke(dev);
    }

    public static HidAxis FindAxis(HidDevice dev, string key)
    {
        if (dev == null || string.IsNullOrEmpty(key)) return null;
        foreach (var a in dev.Axes) if (a.Key == key) return a;
        return null;
    }

    /// <summary>Position brute -> volume 0..1 (calibrage, sens, zones mortes, courbe).</summary>
    public static double Map(AxisConfig c, HidAxis a) => Map(c, a, a.Value);

    public static double Map(AxisConfig c, HidAxis a, int value)
    {
        double min = c.CalMin ?? a.Min, max = c.CalMax ?? a.Max;
        if (max <= min) return 0;
        double n = Math.Clamp((value - min) / (max - min), 0, 1);
        if (c.Invert) n = 1 - n;
        double lo = Math.Clamp(c.DeadzoneLow, 0, 45) / 100, hi = Math.Clamp(c.DeadzoneHigh, 0, 45) / 100;
        double v = Math.Clamp((n - lo) / (1 - lo - hi), 0, 1);
        double curve = Math.Clamp(c.Curve, 0.2, 5);
        return Math.Pow(v, curve);
    }

    /// <summary>Position brute normalisée 0..1 (pour l'affichage).</summary>
    public static double Raw01(AxisConfig c, HidAxis a)
    {
        double min = c.CalMin ?? a.Min, max = c.CalMax ?? a.Max;
        if (max <= min) return 0;
        double n = Math.Clamp((a.Value - min) / (max - min), 0, 1);
        return c.Invert ? 1 - n : n;
    }

    void ProcessAxis(int i, HidDevice dev)
    {
        var c = Cfg.Axes[i];
        var a = FindAxis(dev, c.Source);
        if (a == null || !a.HasValue) return;
        int value = Filter(i, c, a.Value);
        if (string.IsNullOrEmpty(c.Target)) return;
        double exact = Map(c, a, value) * 100;
        double last = LastPct[i];
        // Anti-tremblement : il faut bouger d'au moins 0,6 % (plus avec le lissage) pour changer le volume
        // (sauf pour atteindre pile 0 ou 100).
        double threshold = 0.6 + 0.5 * Math.Clamp(c.Smoothing, 0, 10);
        double pct = Math.Round(exact);
        if (!double.IsNaN(last))
        {
            if (pct == last) return;
            if (Math.Abs(exact - last) < threshold && pct != 0 && pct != 100) return;
        }
        LastPct[i] = pct;
        Apply(c.Target, (float)(pct / 100));
        // Notif de volume (pas au tout premier passage, au lancement)
        if (c.NotifyVolume && !double.IsNaN(last) && Cfg.Notifications)
            _osd.ShowMessage(Targets.Pretty(c.Target), Theme.Parse(c.Color, Theme.Accent),
                c.Target == Targets.Mic ? "\uE720" : "\uE767", pct / 100);
    }

    void Apply(string target, float v)
    {
        if (target == Targets.Master) Audio.SetMasterVolume(v);
        else if (target == Targets.Mic) Audio.SetMicVolume(v);
        else Audio.SetAppVolume(target, v);
    }

    /// <summary>
    /// Filtre médian : on garde les dernières mesures et on prend celle du milieu.
    /// Un saut isolé (faux contact, parasite) est ignoré ; il faut que la majorité
    /// des mesures récentes aient bougé pour que le volume bouge.
    /// </summary>
    int Filter(int i, AxisConfig c, int raw)
    {
        int l = Math.Clamp(c.Smoothing, 0, 10);
        var h = _hist[i];
        if (l == 0) { h.Clear(); return raw; }
        int size = 2 * l + 1;
        h.Add(raw);
        while (h.Count > size) h.RemoveAt(0);
        int n = h.Count;
        h.CopyTo(_sortBuf);
        Array.Sort(_sortBuf, 0, n);
        return _sortBuf[n / 2];
    }

    /// <summary>Appelé quand un réglage d'axe change : on réapplique au prochain mouvement.</summary>
    public void ResetAxis(int i)
    {
        LastPct[i] = double.NaN;
        _hist[i].Clear();
        if (Active != null && !Paused) ProcessAxis(i, Active);
    }

    public void Do(string action, string param = "")
    {
        switch (action)
        {
            case Actions.MuteMic:
            {
                var r = Audio.ToggleMute(true);
                if (r == null) Notify("Aucun micro trouvé", Theme.Dim, "\uE720");
                else Notify(r.Value ? "micro_coupe" : "micro_active");
                break;
            }
            case Actions.MuteSound:
            {
                var r = Audio.ToggleMute(false);
                if (r == null) Notify("Aucune sortie trouvée", Theme.Dim, "\uE767");
                else Notify(r.Value ? "son_coupe" : "son_active");
                break;
            }
            case Actions.MuteApp:
            {
                var r = Audio.ToggleAppMute(param);
                string app = Targets.Pretty(param);
                if (r == null) Notify(string.IsNullOrWhiteSpace(param) ? "Aucune appli choisie" : $"{app} ne joue pas de son", Theme.Dim, "\uE767");
                else Notify(r.Value ? "appli_coupee" : "appli_remise", app);
                break;
            }
            case Actions.VolUp:
            case Actions.VolDown:
            {
                float step = 5;
                if (float.TryParse((param ?? "").Replace(',', '.').Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) && p > 0) step = p;
                float v = Audio.StepMaster((action == Actions.VolUp ? step : -step) / 100f);
                if (v >= 0 && Cfg.Notifications && Cfg.NotifEvents.TryGetValue("volume", out var ev) && ev.Enabled)
                    _osd.ShowMessage(string.IsNullOrWhiteSpace(ev.Text) ? "Volume général" : ev.Text, Theme.Parse(ev.Color, Theme.Accent), "\uE767", v);
                break;
            }
            case Actions.Stop: Key(0xB2); Notify("stop"); break;
            case Actions.Hotkey:
                if (Hotkeys.Send(param)) Notify("raccourci", null, param);
                else Notify("Raccourci invalide : " + param, Theme.Dim, "\uE765");
                break;
            case Actions.Launch:
                try
                {
                    if (string.IsNullOrWhiteSpace(param)) throw new Exception();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(param.Trim()) { UseShellExecute = true })?.Dispose();
                    Notify("lancer", null, param);
                }
                catch { Notify("Impossible d'ouvrir : " + param, Theme.Dim, "\uE8A7"); }
                break;
            case Actions.Screenshot: Hotkeys.Send("Win+Shift+S"); break;
            case Actions.TogglePause:
                Paused = !Paused;
                Array.Fill(LastPct, double.NaN);
                Notify(Paused ? "pause" : "reprise");
                PauseChanged?.Invoke();
                break;
            case Actions.OpenSettings: OpenSettingsRequested?.Invoke(); break;
            case Actions.PlayPause: Key(0xB3); Notify("lecture"); break;
            case Actions.Next: Key(0xB0); Notify("suivante"); break;
            case Actions.Prev: Key(0xB1); Notify("precedente"); break;
            case Actions.SwitchOutput:
            {
                var name = Audio.NextOutput();
                if (name == null) Notify("Impossible de changer de sortie", Theme.Dim, "\uE7F5");
                else Notify("sortie", null, name);
                break;
            }
        }
    }

    /// <summary>Affiche la notif d'un événement, selon les réglages (activée, texte, couleur).</summary>
    public void Notify(string eventId, string app = null, string name = null, bool force = false)
    {
        if (!Cfg.NotifEvents.TryGetValue(eventId, out var ev)) return;
        if (!force && (!Cfg.Notifications || !ev.Enabled)) return;
        string text = (ev.Text ?? "").Replace("{app}", app ?? "").Replace("{nom}", name ?? "").Trim();
        if (text.Length == 0) text = eventId;
        _osd.ShowMessage(text, Theme.Parse(ev.Color, Theme.Accent), NotifIds.Glyph(eventId));
    }

    /// <summary>Notif libre (messages d'erreur, aperçus).</summary>
    public void Notify(string text, Color c, string glyph, double bar = -1, bool force = false)
    {
        if (force || Cfg.Notifications) _osd.ShowMessage(text, c, glyph, bar);
    }

    static void Key(byte vk)
    {
        keybd_event(vk, 0, 1 /* EXTENDEDKEY */, UIntPtr.Zero);
        keybd_event(vk, 0, 1 | 2 /* KEYUP */, UIntPtr.Zero);
    }

    [DllImport("user32.dll")]
    static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    public void Dispose()
    {
        Joy.Dispose();
        Audio.Dispose();
        _osd.Dispose();
    }
}
