using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace StreamdeckMaison;

/// <summary>Fenêtre de réglages. Créée à l'ouverture et détruite à la fermeture (zéro RAM gaspillée).</summary>
public sealed class SettingsForm : Form
{
    internal readonly Engine E;
    readonly Action _save;
    readonly Panel _side, _content;
    readonly NavItem[] _nav;
    readonly Txt _devName;
    readonly DeviceDot _devDot;
    readonly System.Windows.Forms.Timer _repaint = new() { Interval = 33 };
    readonly System.Windows.Forms.Timer _detectTimeout = new() { Interval = 10000 };
    bool _dirty;
    int _page = -1;

    // Page courante
    readonly List<AxisCard> _cards = new();
    readonly List<ButtonRow> _rows = new();
    Txt _btnHint;
    bool _detectingButton;
    bool[] _btnSnapshot;

    public SettingsForm(Engine e, Action save)
    {
        E = e;
        _save = save;
        Text = "Streamdeck maison";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.75f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(980, 700);
        DoubleBuffered = true;

        // ----- Menu de gauche -----
        _side = new Panel { Dock = DockStyle.Left, Width = 210, BackColor = Theme.Side };
        var logo = new PictureBox { Image = new Icon(Icon, 40, 40).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(40, 40), Location = new Point(20, 22), BackColor = Theme.Side };
        _side.Controls.Add(logo);
        _side.Controls.Add(new Txt("Streamdeck", 13f, true, Theme.Text) { Location = new Point(68, 20), BackColor = Theme.Side });
        _side.Controls.Add(new Txt("maison", 10f, false, Theme.Accent) { Location = new Point(70, 44), BackColor = Theme.Side });

        _nav = new[]
        {
            new NavItem("", "Potars"),
            new NavItem("", "Boutons"),
            new NavItem("", "Notifications"),
            new NavItem("", "Général"),
        };
        for (int i = 0; i < _nav.Length; i++)
        {
            int k = i;
            _nav[i].Location = new Point(16, 100 + i * 48);
            _nav[i].Click += (_, _) => ShowPage(k);
            _side.Controls.Add(_nav[i]);
        }

        _devDot = new DeviceDot { Location = new Point(22, 628), Size = new Size(12, 12) };
        _devName = new Txt("", 8.75f) { Location = new Point(40, 624), AutoSize = false, Size = new Size(160, 56), BackColor = Theme.Side };
        _side.Controls.Add(_devDot);
        _side.Controls.Add(_devName);

        // ----- Contenu -----
        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true };
        Controls.Add(_content);
        Controls.Add(_side);

        _detectTimeout.Tick += (_, _) =>
        {
            _detectTimeout.Stop();
            if (_detectingButton) StopButtonDetect("Rien reçu. Réessaie.");
            foreach (var c in _cards) c.StopDetect(true);
        };
        _repaint.Tick += (_, _) =>
        {
            if (!_dirty) return;
            _dirty = false;
            foreach (var c in _cards) c.Live();
            foreach (var r in _rows) r.Live(E.Active);
        };

        E.Input += OnInput;
        E.DevicesChanged += RefreshDevice;
        RefreshDevice();
        ShowPage(0);
        _repaint.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        E.Input -= OnInput;
        E.DevicesChanged -= RefreshDevice;
        if (_detectingButton) E.Detecting = false;
        _repaint.Dispose();
        _detectTimeout.Dispose();
        base.OnFormClosed(e);
    }

    internal void Save() => _save();

    void RefreshDevice()
    {
        if (IsDisposed) return;
        _devDot.On = E.Active != null;
        _devName.Text = E.Active != null ? E.Active.Name : "Manette non détectée";
        _devName.ForeColor = E.Active != null ? Theme.Text : Theme.Dim;
        foreach (var c in _cards) c.RefreshSource();
        if (_page == 3 && IsHandleCreated) BeginInvoke(() => { if (!IsDisposed && _page == 3) ShowPage(3, true); });
    }

    void OnInput(HidDevice dev)
    {
        if (dev != E.Active) return;
        _dirty = true;
        foreach (var c in _cards) c.OnInput(dev);
        if (_detectingButton && _btnSnapshot != null)
        {
            for (int n = 1; n < dev.Buttons.Length; n++)
                if (dev.Buttons[n] && !_btnSnapshot[n]) { AddButton(n); return; }
            Array.Copy(dev.Buttons, _btnSnapshot, _btnSnapshot.Length);
        }
    }

    // ================= Pages =================

    void ShowPage(int p, bool force = false)
    {
        if (p == _page && !force) return;
        int scroll = force ? -_content.AutoScrollPosition.Y : 0;
        foreach (var c in _cards) c.StopDetect(true);
        if (_detectingButton && !(_wizard && p == 1)) StopButtonDetect("");
        _page = p;
        for (int i = 0; i < _nav.Length; i++) _nav[i].Selected = i == p;
        _content.SuspendLayout();
        var old = _content.Controls.Cast<Control>().ToList();
        _content.Controls.Clear();
        foreach (var c in old) c.Dispose();
        _cards.Clear();
        _rows.Clear();
        _content.AutoScrollPosition = Point.Empty;
        switch (p)
        {
            case 0: BuildAxes(); break;
            case 1: BuildButtons(); break;
            case 2: BuildNotifs(); break;
            case 3: BuildGeneral(); break;
        }
        // marge en bas
        int bottom = _content.Controls.Cast<Control>().Select(c => c.Bottom).DefaultIfEmpty(0).Max();
        _content.Controls.Add(new Panel { Location = new Point(0, bottom), Size = new Size(1, 28), BackColor = Theme.Bg });
        _content.ResumeLayout();
        if (scroll > 0) _content.AutoScrollPosition = new Point(0, scroll);
        _dirty = true;
    }

    int Header(string title, string sub)
    {
        _content.Controls.Add(new Txt(title, 18f, true, Theme.Text) { Location = new Point(28, 22) });
        _content.Controls.Add(new Txt(sub, 9.75f) { Location = new Point(30, 62) });
        return 100;
    }

    void BuildAxes()
    {
        int y = Header("Potars", "Choisis ce que pilote chaque potar. Tout est enregistré automatiquement.");
        for (int i = 0; i < 4; i++)
        {
            var card = new AxisCard(this, i) { Location = new Point(28 + (i % 2) * 370, y + (i / 2) * 446) };
            _cards.Add(card);
            _content.Controls.Add(card);
        }
    }

    void BuildButtons()
    {
        int y = Header("Boutons", "Chaque switch (vers le haut ou vers le bas) peut lancer une action.");
        var wiz = new FlatBtn(_wizard ? "Terminer" : "Assistant : tous les switches", 250, 36) { Accent = Theme.Accent, Glyph = "\uE945", Location = new Point(28, y) };
        wiz.Click += (_, _) => BeginInvoke(() =>
        {
            if (_wizard) { StopButtonDetect(""); ShowPage(1, true); _btnHint.Text = "Assistant terminé. Change les noms et les actions comme tu veux."; }
            else StartWizard();
        });
        var add = new FlatBtn("Ajouter un bouton", 180, 36) { Glyph = "\uE710", Location = new Point(288, y) };
        add.Click += (_, _) => StartButtonDetect();
        _content.Controls.Add(wiz);
        _content.Controls.Add(add);
        y += 46;
        _btnHint = new Txt(_wizard ? WizardHint() : "", 9.75f, false, _wizard ? Theme.Accent : Theme.Dim) { Location = new Point(30, y), AutoSize = false, Size = new Size(720, 40) };
        _content.Controls.Add(_btnHint);
        y += 44;
        if (E.Cfg.Buttons.Count == 0 && !_wizard)
            _content.Controls.Add(new Txt("Aucun bouton pour l'instant. Lance l'assistant : il te fait actionner tes switches un par un\net leur donne une action utile, que tu peux changer ensuite.", 9.75f) { Location = new Point(30, y) });
        foreach (var b in E.Cfg.Buttons)
        {
            var row = new ButtonRow(this, b) { Location = new Point(28, y) };
            _rows.Add(row);
            _content.Controls.Add(row);
            y += 68;
        }
    }

    bool _wizard;

    string WizardHint()
    {
        int n = E.Cfg.Buttons.Count;
        if (n >= Actions.Preset.Length) return "Tous les switches sont faits. Clique sur « Terminer ».";
        return $"Actionne maintenant : {Actions.Preset[n].Name}  ({n}/{Actions.Preset.Length}).  Ordre : switch 1 haut, 1 bas, 2 haut, 2 bas…  Clique « Terminer » quand c'est fini.";
    }

    void StartWizard()
    {
        if (E.Active == null) { _btnHint.Text = "Aucune manette détectée."; return; }
        if (E.Cfg.Buttons.Count > 0 &&
            MessageBox.Show(this, "L'assistant va remplacer la liste actuelle des boutons. Continuer ?", "Streamdeck maison",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        E.Cfg.Buttons.Clear();
        Save();
        _wizard = true;
        _detectingButton = true;
        E.Detecting = true;
        _btnSnapshot = (bool[])E.Active.Buttons.Clone();
        _detectTimeout.Stop();
        ShowPage(1, true);
    }

    void BuildNotifs()
    {
        var st = E.Cfg.NotifStyle;
        int y = Header("Notifications", "Les petites bulles en haut de l'écran. Elles ne volent jamais le focus de ton jeu.");

        // --- Style ---
        var style = new Card { Location = new Point(28, y), Size = new Size(724, 190) };
        var master = new Toggle("Notifications activées", E.Cfg.Notifications, 320) { Location = new Point(20, 18) };
        master.CheckedChanged += (_, _) => { E.Cfg.Notifications = master.Checked; Save(); };
        style.Controls.Add(master);
        style.Controls.Add(new Txt("Position", 9.75f) { Location = new Point(380, 24), BackColor = Theme.Card });
        var pos = new DarkCombo(250, false) { Location = new Point(452, 19) };
        foreach (var (_, label) in NotifStyle.Positions) pos.Items.Add(label);
        pos.SelectedIndex = Math.Max(0, Array.FindIndex(NotifStyle.Positions, x => x.Id == st.Position));
        pos.SelectedIndexChanged += (_, _) => { st.Position = NotifStyle.Positions[pos.SelectedIndex].Id; Save(); Preview(); };
        style.Controls.Add(pos);

        var dur = new Slider("Durée", 0.5, 5, 0.1, st.DurationMs / 1000.0, 320) { Location = new Point(20, 66), Format = v => $"{v:0.0} s" };
        dur.ValueChanged += (_, _) => { st.DurationMs = (int)(dur.Value * 1000); Save(); };
        dur.MouseUp += (_, _) => Preview();
        var size = new Slider("Taille", 60, 160, 5, st.Scale, 322) { Location = new Point(380, 66), Format = v => $"{v:0} %" };
        size.ValueChanged += (_, _) => { st.Scale = (int)size.Value; Save(); };
        size.MouseUp += (_, _) => Preview();
        var op = new Slider("Opacité", 40, 100, 5, st.Opacity, 320) { Location = new Point(20, 122), Format = v => $"{v:0} %" };
        op.ValueChanged += (_, _) => { st.Opacity = (int)op.Value; Save(); };
        op.MouseUp += (_, _) => Preview();
        var prev = new FlatBtn("Aperçu", 140, 34) { Accent = Theme.Accent, Glyph = "", Location = new Point(380, 134) };
        prev.Click += (_, _) => Preview();
        style.Controls.AddRange(new Control[] { dur, size, op, prev });
        _content.Controls.Add(style);
        y += 206;

        // --- Événements ---
        _content.Controls.Add(new Txt("Événements", 12f, true, Theme.Text) { Location = new Point(28, y) });
        _content.Controls.Add(new Txt("Dans le texte : {app} = nom de l'appli, {nom} = nom de la sortie audio.", 9f) { Location = new Point(150, y + 4) });
        y += 34;
        var evCard = new Card { Location = new Point(28, y), Size = new Size(724, 20 + NotifIds.All.Length * 50) };
        int ry = 12;
        foreach (var (id, label, def, defColor, glyph) in NotifIds.All)
        {
            var ev = E.Cfg.NotifEvents[id];
            var tg = new Toggle("", ev.Enabled, 46) { Location = new Point(18, ry + 8) };
            var sw = new Swatch(Theme.Parse(ev.Color, Theme.Accent), 28) { Location = new Point(76, ry + 9) };
            tg.OnColor = sw.Value;
            var lb = new Txt(label, 10f, true, Theme.Text) { Location = new Point(116, ry + 12), BackColor = Theme.Card };
            var tf = new TextField(270, ev.Text) { Location = new Point(290, ry + 8) };
            var test = new FlatBtn("Tester", 90, 30) { Location = new Point(574, ry + 8) };
            var reset = new FlatBtn("", 34, 30) { Glyph = "", Location = new Point(672, ry + 8) };
            tg.CheckedChanged += (_, _) => { ev.Enabled = tg.Checked; Save(); };
            sw.ColorChanged += (_, _) => { ev.Color = Theme.Hex(sw.Value); tg.OnColor = sw.Value; Save(); E.Notify(id, "Discord", "Casque", force: true); };
            tf.Box.TextChanged += (_, _) => { ev.Text = tf.Box.Text; Save(); };
            test.Click += (_, _) => E.Notify(id, "Discord", "Casque", force: true);
            reset.Click += (_, _) => { tf.Box.Text = def; sw.Value = Theme.Parse(defColor, Theme.Accent); ev.Color = defColor; tg.OnColor = sw.Value; Save(); };
            new ToolTip().SetToolTip(reset, "Remettre le texte et la couleur d'origine");
            evCard.Controls.AddRange(new Control[] { tg, sw, lb, tf, test, reset });
            ry += 50;
        }
        _content.Controls.Add(evCard);
        y += evCard.Height + 18;

        // --- Volume des potars ---
        _content.Controls.Add(new Txt("Volume des potars", 12f, true, Theme.Text) { Location = new Point(28, y) });
        _content.Controls.Add(new Txt("Une bulle avec une barre quand tu tournes le potar, dans sa couleur.", 9f) { Location = new Point(196, y + 4) });
        y += 34;
        var volCard = new Card { Location = new Point(28, y), Size = new Size(724, 20 + 4 * 44) };
        for (int i = 0; i < 4; i++)
        {
            var a = E.Cfg.Axes[i];
            var col = Theme.Parse(a.Color, Theme.Accent);
            var dot = new Swatch(col, 22) { Location = new Point(20, 18 + i * 44), Enabled = false };
            var tg = new Toggle($"{a.Name}  →  {Targets.Pretty(a.Target)}", a.NotifyVolume, 650) { Location = new Point(54, 14 + i * 44), OnColor = col };
            tg.CheckedChanged += (_, _) => { a.NotifyVolume = tg.Checked; Save(); };
            volCard.Controls.Add(dot);
            volCard.Controls.Add(tg);
        }
        _content.Controls.Add(volCard);
    }

    void Preview() => E.Notify("micro_coupe", force: true);

    void BuildGeneral()
    {
        int y = Header("Général", "Démarrage, manette et sauvegarde des réglages.");

        var c1 = new Card { Location = new Point(28, y), Size = new Size(724, 140) };
        var auto = new Toggle("Lancer avec Windows (en arrière-plan, sans ouvrir de fenêtre)", AutoStart.IsEnabled, 680) { Location = new Point(20, 18) };
        auto.CheckedChanged += (_, _) => AutoStart.Set(auto.Checked);
        var pause = new Toggle("Mettre les potars en pause (les boutons restent actifs)", E.Paused, 680) { Location = new Point(20, 56), OnColor = Theme.Red };
        pause.CheckedChanged += (_, _) => { E.Paused = pause.Checked; E.RaisePauseChanged(); };
        c1.Controls.Add(auto);
        c1.Controls.Add(pause);
        c1.Controls.Add(new Txt("Astuce : clic gauche sur l'icône près de l'horloge pour rouvrir cette fenêtre.", 9f) { Location = new Point(22, 100), BackColor = Theme.Card });
        _content.Controls.Add(c1);
        y += 158;

        var c2 = new Card { Location = new Point(28, y), Size = new Size(724, 120) };
        c2.Controls.Add(new Txt("Manette", 11f, true, Theme.Text) { Location = new Point(20, 16), BackColor = Theme.Card });
        var dev = new DarkCombo(420, false) { Location = new Point(20, 52) };
        foreach (var d in E.Joy.Devices.Values) dev.Items.Add(d);
        dev.SelectedItem = E.Active;
        dev.SelectedIndexChanged += (_, _) => { if (dev.SelectedItem is HidDevice d && d != E.Active) { E.SelectDevice(d); Save(); } };
        c2.Controls.Add(dev);
        string info = E.Active != null ? $"{E.Active.Axes.Count} axes, {E.Active.MaxButton} boutons  ·  {E.Active.Id}" : "Branche la boîte ou bouge un potar.";
        c2.Controls.Add(new Txt(info, 9f) { Location = new Point(456, 58), BackColor = Theme.Card });
        _content.Controls.Add(c2);
        y += 138;

        var c3 = new Card { Location = new Point(28, y), Size = new Size(724, 150) };
        c3.Controls.Add(new Txt("Sauvegarde", 11f, true, Theme.Text) { Location = new Point(20, 16), BackColor = Theme.Card });
        c3.Controls.Add(new Txt("Chaque changement est enregistré tout de suite dans config.json (à côté de l'appli),\navec une copie de secours dans ton dossier AppData. Rien n'est oublié au redémarrage.", 9.5f)
            { Location = new Point(20, 46), BackColor = Theme.Card });
        var open = new FlatBtn("Ouvrir le dossier", 170, 34) { Glyph = "", Location = new Point(20, 98) };
        open.Click += (_, _) => { try { Process.Start("explorer.exe", $"/select,\"{AppConfig.FilePath}\""); } catch { } };
        c3.Controls.Add(open);
        c3.Controls.Add(new Txt($"Version {Application.ProductVersion.Split('+')[0]}", 9f) { Location = new Point(600, 108), BackColor = Theme.Card });
        _content.Controls.Add(c3);
    }

    // ================= Boutons =================

    void StartButtonDetect()
    {
        if (E.Active == null) { _btnHint.Text = "Aucune manette détectée."; return; }
        E.Detecting = true; // pas d'action pendant qu'on choisit
        _detectingButton = true;
        _btnSnapshot = (bool[])E.Active.Buttons.Clone();
        _btnHint.Text = "Appuie sur le switch à ajouter…";
        _btnHint.ForeColor = Theme.Accent;
        _detectTimeout.Stop(); _detectTimeout.Start();
    }

    void StopButtonDetect(string msg)
    {
        _detectingButton = false;
        _wizard = false;
        E.Detecting = false;
        if (_btnHint != null && !_btnHint.IsDisposed) { _btnHint.Text = msg; _btnHint.ForeColor = Theme.Dim; }
    }

    void AddButton(int n)
    {
        if (_wizard)
        {
            Array.Copy(E.Active.Buttons, _btnSnapshot, _btnSnapshot.Length);
            if (E.Cfg.Buttons.Any(b => b.Button == n)) { _btnHint.Text = $"Bouton {n} déjà pris. " + WizardHint(); return; }
            int k = E.Cfg.Buttons.Count;
            var p = k < Actions.Preset.Length ? Actions.Preset[k] : (Name: $"Bouton {n}", Action: Actions.None, Param: "");
            E.Cfg.Buttons.Add(new ButtonConfig { Button = n, Name = p.Name, Action = p.Action, Param = p.Param });
            Save();
            ShowPage(1, true);
            return;
        }
        _detectTimeout.Stop();
        if (E.Cfg.Buttons.Any(b => b.Button == n)) { StopButtonDetect($"Le bouton {n} est déjà dans la liste."); return; }
        E.Cfg.Buttons.Add(new ButtonConfig { Button = n, Name = $"Bouton {n}", Action = Actions.None });
        StopButtonDetect("");
        Save();
        ShowPage(1, true);
        _btnHint.Text = $"Bouton {n} ajouté : choisis son action.";
        _btnHint.ForeColor = Theme.Accent;
    }

    internal void RemoveButton(ButtonConfig b)
    {
        E.Cfg.Buttons.Remove(b);
        Save();
        BeginInvoke(() => ShowPage(1, true));
    }

    internal void BeginAxisDetect() { _detectTimeout.Stop(); _detectTimeout.Start(); }
    internal void EndAxisDetect() => _detectTimeout.Stop();

    internal IEnumerable<string> TargetChoices(bool withSpecial)
    {
        var items = new List<string>();
        if (withSpecial) items.AddRange(new[] { "(aucune)", "Volume général", "Micro" });
        items.AddRange(new[] { "Discord", "brave" });
        foreach (var n in E.Audio.AppNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            if (!items.Contains(n, StringComparer.OrdinalIgnoreCase)) items.Add(n);
        return items;
    }
}

/// <summary>Petit voyant vert/gris de la manette.</summary>
sealed class DeviceDot : Smooth
{
    bool _on;
    public Color OnCol = Theme.Green, OffCol = Theme.Red;
    public bool On { get => _on; set { _on = value; Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        using var b = new SolidBrush(_on ? OnCol : OffCol);
        g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>Carte d'un potar.</summary>
sealed class AxisCard : Card
{
    readonly SettingsForm _f;
    readonly Engine _e;
    readonly int _i;
    readonly AxisConfig _c;
    readonly Txt _axisLbl, _targetLbl, _pctLbl;
    readonly FlatBtn _btnDetect, _btnCal;
    readonly DarkCombo _cmbTarget;
    readonly AxisBar _bar;
    readonly List<Slider> _sliders = new();
    readonly List<Toggle> _toggles = new();
    bool _detecting, _calibrating;
    Dictionary<string, int> _start;
    int _calMin, _calMax;

    Color Col => Theme.Parse(_c.Color, Theme.Accent);

    public AxisCard(SettingsForm f, int i)
    {
        _f = f; _e = f.E; _i = i; _c = _e.Cfg.Axes[i];
        Size = new Size(356, 430);
        Stripe = Col;

        var sw = new Swatch(Col, 28) { Location = new Point(20, 16) };
        sw.ColorChanged += (_, _) => { _c.Color = Theme.Hex(sw.Value); ApplyColor(); _f.Save(); };
        Controls.Add(sw);
        var name = new TextField(170, _c.Name) { Location = new Point(56, 15) };
        name.Box.TextChanged += (_, _) => { _c.Name = name.Box.Text; _f.Save(); };
        Controls.Add(name);
        _axisLbl = new Txt("", 9f) { AutoSize = false, Size = new Size(110, 22), Location = new Point(228, 20), TextAlign = ContentAlignment.MiddleRight, BackColor = Theme.Card };
        Controls.Add(_axisLbl);

        _targetLbl = new Txt("", 15f, true, Theme.Text) { AutoSize = false, Size = new Size(210, 40), Location = new Point(18, 58), TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Card, AutoEllipsis = true };
        _pctLbl = new Txt("–", 22f, true, Col) { AutoSize = false, Size = new Size(120, 44), Location = new Point(218, 55), TextAlign = ContentAlignment.MiddleRight, BackColor = Theme.Card };
        Controls.Add(_targetLbl);
        Controls.Add(_pctLbl);

        _bar = new AxisBar { Location = new Point(20, 104), Size = new Size(316, 18), BarColor = Col };
        Controls.Add(_bar);

        Controls.Add(new Txt("Cible", 9.75f) { Location = new Point(20, 145), BackColor = Theme.Card });
        _cmbTarget = new DarkCombo(258, true) { Location = new Point(78, 140) };
        FillTargets();
        _cmbTarget.Text = Targets.Display(_c.Target);
        _cmbTarget.DropDown += (_, _) => { var t = _cmbTarget.Text; _e.Audio.Refresh(); FillTargets(); _cmbTarget.Text = t; };
        _cmbTarget.TextChanged += (_, _) =>
        {
            var t = Targets.FromDisplay(_cmbTarget.Text);
            if (t == _c.Target) return;
            _c.Target = t;
            _targetLbl.Text = Targets.Pretty(t);
            _e.ResetAxis(_i);
            _f.Save();
        };
        Controls.Add(_cmbTarget);

        _btnDetect = new FlatBtn("Détecter", 154, 34) { Glyph = "", Location = new Point(20, 182) };
        _btnDetect.Click += (_, _) => { if (_detecting) StopDetect(true); else StartDetect(); };
        _btnCal = new FlatBtn("Calibrer", 154, 34) { Glyph = "", Location = new Point(182, 182) };
        _btnCal.Click += (_, _) => { if (_calibrating) EndCalibrate(); else StartCalibrate(); };
        Controls.Add(_btnDetect);
        Controls.Add(_btnCal);

        var sm = AddSlider(new Slider("Lissage anti-sauts", 0, 10, 1, _c.Smoothing, 316) { Location = new Point(20, 226), Format = v => v == 0 ? "aucun" : $"{v:0}" });
        sm.ValueChanged += (_, _) => { _c.Smoothing = (int)sm.Value; _e.ResetAxis(_i); _f.Save(); };
        var dz = AddSlider(new Slider("Zone morte", 0, 30, 1, _c.DeadzoneLow, 316) { Location = new Point(20, 272), Format = v => $"{v:0} %" });
        dz.ValueChanged += (_, _) => { _c.DeadzoneLow = _c.DeadzoneHigh = dz.Value; _e.ResetAxis(_i); _f.Save(); };
        var cv = AddSlider(new Slider("Courbe", 0.3, 3, 0.1, _c.Curve, 316) { Location = new Point(20, 318), Format = v => Math.Abs(v - 1) < 0.01 ? "linéaire" : $"{v:0.0}" });
        cv.ValueChanged += (_, _) => { _c.Curve = cv.Value; _e.ResetAxis(_i); _f.Save(); };

        var inv = AddToggle(new Toggle("Inverser le sens", _c.Invert, 316) { Location = new Point(20, 364) });
        inv.CheckedChanged += (_, _) => { _c.Invert = inv.Checked; _e.ResetAxis(_i); _f.Save(); };
        var nv = AddToggle(new Toggle("Notif de volume à l'écran", _c.NotifyVolume, 316) { Location = new Point(20, 394) });
        nv.CheckedChanged += (_, _) => { _c.NotifyVolume = nv.Checked; _f.Save(); };

        var tip = new ToolTip();
        tip.SetToolTip(_btnDetect, "Clique puis tourne le potar : l'appli trouve toute seule quel axe c'est.");
        tip.SetToolTip(_btnCal, "Clique, tourne le potar à fond dans les deux sens, puis reclique.");
        tip.SetToolTip(_cmbTarget, "Appli à piloter (nom du programme : Discord, brave, Spotify…), Volume général ou Micro.");
        tip.SetToolTip(sm, "Monte-le si le volume tremble ou saute tout seul.");
        tip.SetToolTip(dz, "Marge en bas et en haut de la course pour atteindre vraiment 0 % et 100 %.");
        tip.SetToolTip(cv, "Plus grand = plus précis à bas volume (si le potar est trop sensible).");
        tip.SetToolTip(sw, "Couleur du potar");

        _targetLbl.Text = Targets.Pretty(_c.Target);
        ApplyColor();
        RefreshSource();
    }

    Slider AddSlider(Slider s) { _sliders.Add(s); Controls.Add(s); return s; }
    Toggle AddToggle(Toggle t) { _toggles.Add(t); Controls.Add(t); return t; }

    void ApplyColor()
    {
        var c = Col;
        Stripe = c;
        _pctLbl.ForeColor = c;
        _bar.BarColor = c;
        foreach (var s in _sliders) s.BarColor = c;
        foreach (var t in _toggles) t.OnColor = c;
    }

    void FillTargets()
    {
        _cmbTarget.BeginUpdate();
        _cmbTarget.Items.Clear();
        _cmbTarget.Items.AddRange(_f.TargetChoices(true).ToArray());
        _cmbTarget.EndUpdate();
    }

    void SetAxisLabel(string text, Color c) { _axisLbl.Text = text; _axisLbl.ForeColor = c; }

    public void RefreshSource()
    {
        if (_detecting || _calibrating) return;
        var a = Engine.FindAxis(_e.Active, _c.Source);
        if (string.IsNullOrEmpty(_c.Source)) SetAxisLabel("non attribué", Theme.Red);
        else if (a == null && _e.Active != null) SetAxisLabel($"{_c.SourceName} introuvable", Theme.Red);
        else SetAxisLabel($"Axe {_c.SourceName}" + (_c.CalMin.HasValue ? " · calibré" : ""), Theme.Dim);
        Live();
    }

    void StartDetect()
    {
        if (_e.Active == null) { SetAxisLabel("pas de manette", Theme.Red); return; }
        if (_calibrating) EndCalibrate();
        _detecting = true;
        _start = _e.Active.Axes.ToDictionary(a => a.Key, a => a.Value);
        _btnDetect.Text = "Tourne-le…";
        _btnDetect.Accent = Col;
        SetAxisLabel("tourne ce potar", Col);
        _f.BeginAxisDetect();
    }

    public void StopDetect(bool cancelled)
    {
        if (!_detecting) return;
        _detecting = false;
        _btnDetect.Text = "Détecter";
        _btnDetect.Accent = Color.Empty;
        _f.EndAxisDetect();
        RefreshSource();
        if (cancelled && string.IsNullOrEmpty(_c.Source)) SetAxisLabel("rien détecté", Theme.Red);
    }

    void StartCalibrate()
    {
        var a = Engine.FindAxis(_e.Active, _c.Source);
        if (a == null) { SetAxisLabel("détecte-le d'abord", Theme.Red); return; }
        if (_detecting) StopDetect(true);
        _calibrating = true;
        _calMin = _calMax = a.Value;
        _btnCal.Text = "Terminer";
        _btnCal.Accent = Col;
        SetAxisLabel("à fond dans les 2 sens", Col);
    }

    void EndCalibrate()
    {
        _calibrating = false;
        _btnCal.Text = "Calibrer";
        _btnCal.Accent = Color.Empty;
        var a = Engine.FindAxis(_e.Active, _c.Source);
        if (a != null && _calMax - _calMin > (a.Max - a.Min) * 0.1)
        {
            _c.CalMin = _calMin;
            _c.CalMax = _calMax;
            _e.ResetAxis(_i);
            _f.Save();
            RefreshSource();
        }
        else
        {
            RefreshSource();
            SetAxisLabel("pas assez tourné", Theme.Red);
        }
    }

    public void OnInput(HidDevice dev)
    {
        if (_detecting && _start != null)
        {
            HidAxis best = null;
            double bestMove = 0.25;
            foreach (var a in dev.Axes)
            {
                if (!a.HasValue || a.Usage == 0x39 || !_start.TryGetValue(a.Key, out int s)) continue;
                double move = Math.Abs(a.Value - s) / (double)Math.Max(1, a.Max - a.Min);
                if (move > bestMove) { bestMove = move; best = a; }
            }
            if (best != null)
            {
                _c.Source = best.Key;
                _c.SourceName = best.Name;
                _c.CalMin = _c.CalMax = null;
                StopDetect(false);
                _e.ResetAxis(_i);
                _f.Save();
            }
        }
        if (_calibrating)
        {
            var a = Engine.FindAxis(dev, _c.Source);
            if (a != null) { _calMin = Math.Min(_calMin, a.Value); _calMax = Math.Max(_calMax, a.Value); }
        }
    }

    public void Live()
    {
        var a = Engine.FindAxis(_e.Active, _c.Source);
        if (a == null || !a.HasValue) { _bar.Set(-1, -1); _pctLbl.Text = "–"; return; }
        double applied = _e.LastPct[_i];
        double outV = double.IsNaN(applied) || string.IsNullOrEmpty(_c.Target) ? Engine.Map(_c, a) : applied / 100;
        _bar.Set(Engine.Raw01(_c, a), outV);
        string pct = $"{Math.Round(outV * 100)} %";
        if (_pctLbl.Text != pct) _pctLbl.Text = pct;
    }
}

/// <summary>Barre : remplissage = volume obtenu, petit trait = position réelle du potar.</summary>
sealed class AxisBar : Smooth
{
    double _raw = -1, _out = -1;
    Color _color = Theme.Accent;
    public Color BarColor { get => _color; set { _color = value; Invalidate(); } }

    public void Set(double raw, double output)
    {
        if (Math.Abs(raw - _raw) < 0.001 && Math.Abs(output - _out) < 0.001) return;
        _raw = raw; _out = output;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        var r = new RectangleF(0, S(3), Width - 1, Height - S(6));
        using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
        if (_out < 0) return;
        if (_out > 0)
        {
            var fr = new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * (float)_out), r.Height);
            using var p = Theme.Round(fr, r.Height / 2);
            using var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), Theme.Mix(_color, Theme.Card, 0.35), _color, LinearGradientMode.Horizontal);
            g.FillPath(b, p);
        }
        float x = r.X + (r.Width - S(3)) * (float)_raw;
        using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, x, 0, S(3), Height);
    }
}

/// <summary>Ligne d'un bouton : voyant, nom, action, réglage de l'action.</summary>
sealed class ButtonRow : Card
{
    readonly SettingsForm _f;
    public readonly ButtonConfig Cfg;
    readonly DeviceDot _dot;
    readonly DarkCombo _cmb, _param;
    readonly ToolTip _tip = new();

    public ButtonRow(SettingsForm f, ButtonConfig cfg)
    {
        _f = f; Cfg = cfg;
        Size = new Size(724, 58);

        _dot = new DeviceDot { Location = new Point(18, 23), Size = new Size(12, 12), OnCol = Theme.Accent, OffCol = Theme.Track };
        Controls.Add(_dot);
        var num = new Txt($"n°{cfg.Button}", 8.5f) { Location = new Point(36, 21), BackColor = Theme.Card };
        Controls.Add(num);
        var name = new TextField(140, string.IsNullOrWhiteSpace(cfg.Name) ? $"Bouton {cfg.Button}" : cfg.Name) { Location = new Point(80, 14) };
        name.Box.TextChanged += (_, _) => { Cfg.Name = name.Box.Text; _f.Save(); };
        Controls.Add(name);

        _cmb = new DarkCombo(222, false) { Location = new Point(230, 16) };
        foreach (var (_, label) in Actions.All) _cmb.Items.Add(label);
        int idx = Array.FindIndex(Actions.All, a => a.Id == cfg.Action);
        _cmb.SelectedIndex = idx < 0 ? 0 : idx;
        Controls.Add(_cmb);

        _param = new DarkCombo(170, true) { Location = new Point(462, 16) };
        _param.TextChanged += (_, _) =>
        {
            Cfg.Param = Cfg.Action == Actions.MuteApp ? Targets.FromDisplay(_param.Text) : _param.Text.Trim();
            _f.Save();
        };
        Controls.Add(_param);

        _cmb.SelectedIndexChanged += (_, _) =>
        {
            var old = Cfg.Action;
            Cfg.Action = Actions.All[_cmb.SelectedIndex].Id;
            if (old != Cfg.Action) Cfg.Param = Actions.ParamSuggestions(Cfg.Action)?[0] ?? "";
            SetupParam();
            _f.Save();
        };
        SetupParam();

        var test = new FlatBtn("", 36, 32) { Glyph = "\uE768", Location = new Point(640, 14) };
        test.Click += (_, _) => _f.E.Do(Cfg.Action, Cfg.Param);
        Controls.Add(test);
        _tip.SetToolTip(test, "Essayer l'action");

        var del = new FlatBtn("", 36, 32) { Glyph = "\uE74D", Location = new Point(680, 14) };
        del.Click += (_, _) => _f.RemoveButton(Cfg);
        Controls.Add(del);
        _tip.SetToolTip(del, "Retirer ce bouton");
    }

    void SetupParam()
    {
        var sug = Actions.ParamSuggestions(Cfg.Action);
        _param.Visible = sug != null;
        if (sug == null) return;
        _param.BeginUpdate();
        _param.Items.Clear();
        if (Cfg.Action == Actions.MuteApp) _param.Items.AddRange(_f.TargetChoices(false).ToArray());
        else _param.Items.AddRange(sug);
        _param.EndUpdate();
        _param.Text = Cfg.Param ?? "";
        _tip.SetToolTip(_param, Actions.ParamHint(Cfg.Action));
    }

    bool _on;
    public void Live(HidDevice dev)
    {
        bool on = dev != null && Cfg.Button > 0 && Cfg.Button < dev.Buttons.Length && dev.Buttons[Cfg.Button];
        if (on == _on) return;
        _on = on;
        _dot.On = on;
        Stripe = on ? Theme.Accent : Color.Empty;
    }
}
