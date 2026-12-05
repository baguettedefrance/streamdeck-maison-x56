using Microsoft.Win32;

namespace StreamdeckMaison;

/// <summary>L'appli vit dans la zone de notification, sans fenêtre visible.</summary>
public sealed class TrayApp : ApplicationContext
{
    readonly Engine _e;
    readonly NotifyIcon _icon;
    readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 400 };
    readonly System.Windows.Forms.Timer _audioTimer = new() { Interval = 4000 };
    readonly ToolStripMenuItem _pause, _auto;
    SettingsForm _form;
    bool _quitting;

    public TrayApp(bool fromStartup)
    {
        var cfg = AppConfig.Load(out bool isNew);
        _e = new Engine(cfg);
        Program.Engine = _e;
        _e.ConfigChanged += RequestSave;

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _e.Cfg.Save(); };
        // Toutes les 4 s, on regarde si de nouvelles applis jouent du son (nouvel onglet YouTube, Discord relancé…).
        _audioTimer.Tick += (_, _) =>
        {
            if (_e.Paused) return;
            foreach (var a in _e.Cfg.Axes)
                if (!string.IsNullOrEmpty(a.Target) && a.Target[0] != '*') { _e.Audio.Refresh(); break; }
        };
        _audioTimer.Start();

        var menu = new ContextMenuStrip { ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer(new DarkColors()) };
        menu.ForeColor = Theme.Text;
        menu.Items.Add(new ToolStripMenuItem("Réglages", null, (_, _) => ShowSettings()) { Font = new Font(menu.Font, FontStyle.Bold), ForeColor = Theme.Text });
        _pause = new ToolStripMenuItem("Pause", null, (_, _) => { _e.Paused = !_e.Paused; _e.RaisePauseChanged(); }) { ForeColor = Theme.Text };
        _auto = new ToolStripMenuItem("Lancer avec Windows", null, (_, _) => AutoStart.Set(!AutoStart.IsEnabled)) { ForeColor = Theme.Text };
        menu.Items.Add(_pause);
        menu.Items.Add(_auto);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Quitter", null, (_, _) => Quit()) { ForeColor = Theme.Text });
        menu.Opening += (_, _) => { _auto.Checked = AutoStart.IsEnabled; _pause.Checked = _e.Paused; };

        _icon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath),
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };
        _e.PauseChanged += UpdateText;
        _e.OpenSettingsRequested += ShowSettings;
        UpdateText();
        AutoStart.FixPath();

        // Ne jamais perdre les réglages : on enregistre aussi quand Windows s'éteint ou que l'appli se ferme.
        SystemEvents.SessionEnding += (_, _) => SaveNow();
        Application.ApplicationExit += (_, _) => SaveNow();

        if (isNew)
        {
            AutoStart.Set(true); // lancement auto par défaut (décochable)
            cfg.Save();
        }
        // Lancé par Windows au démarrage : on reste discret en arrière-plan, sans fenêtre.
        if (!fromStartup) ShowSettings();
    }

    void SaveNow()
    {
        _saveTimer.Stop();
        _e.Cfg.Save();
    }

    void UpdateText() => _icon.Text = _e.Paused ? "Streamdeck maison (en pause)" : "Streamdeck maison";

    void RequestSave() { _saveTimer.Stop(); _saveTimer.Start(); }

    public void ShowSettings()
    {
        if (_quitting) return;
        if (_form == null || _form.IsDisposed)
        {
            _form = new SettingsForm(_e, RequestSave);
            _form.FormClosed += (_, _) =>
            {
                _form = null;
                SaveNow();
                GC.Collect(); // on rend la mémoire de la fenêtre tout de suite
            };
            _form.Show();
        }
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    void Quit()
    {
        _quitting = true;
        SaveNow();
        _form?.Close();
        _icon.Visible = false;
        _icon.Dispose();
        _e.Dispose();
        ExitThread();
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color MenuItemSelected => Theme.FieldHi;
        public override Color MenuItemBorder => Theme.FieldHi;
        public override Color MenuBorder => Theme.Field;
        public override Color SeparatorDark => Theme.Field;
        public override Color SeparatorLight => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color CheckBackground => Theme.Accent;
        public override Color CheckSelectedBackground => Theme.Accent;
        public override Color CheckPressedBackground => Theme.Accent;
    }
}
