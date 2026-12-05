using System.Text.Json;
using System.Text.Json.Serialization;

namespace StreamdeckMaison;

/// <summary>Réglages d'un potar.</summary>
public sealed class AxisConfig
{
    public string Name { get; set; } = "";
    /// <summary>Couleur du potar (#RRGGBB), utilisée dans l'appli et dans sa notif.</summary>
    public string Color { get; set; } = "";
    /// <summary>Clé de l'axe HID ("page:usage:collection"), vide = potar non attribué.</summary>
    public string Source { get; set; } = "";
    public string SourceName { get; set; } = "";
    /// <summary>Cible : nom d'appli (ex. "Discord"), Targets.Master, Targets.Mic ou vide.</summary>
    public string Target { get; set; } = "";
    public bool Invert { get; set; }
    public double DeadzoneLow { get; set; } = 3;
    public double DeadzoneHigh { get; set; } = 3;
    /// <summary>1 = linéaire, &gt;1 = plus précis en bas, &lt;1 = plus précis en haut.</summary>
    public double Curve { get; set; } = 1.0;
    /// <summary>Lissage anti-sauts : 0 = aucun, 10 = maximum.</summary>
    public int Smoothing { get; set; }
    /// <summary>Afficher une notif avec le volume quand on tourne ce potar.</summary>
    public bool NotifyVolume { get; set; }
    public int? CalMin { get; set; }
    public int? CalMax { get; set; }

    /// <summary>Remet les valeurs dans des bornes saines (fichier modifié à la main…).</summary>
    public void Sanitize()
    {
        DeadzoneLow = Math.Clamp(DeadzoneLow, 0, 30);
        DeadzoneHigh = Math.Clamp(DeadzoneHigh, 0, 30);
        Curve = Math.Clamp(Curve, 0.3, 3);
        Smoothing = Math.Clamp(Smoothing, 0, 10);
    }
}

public sealed class ButtonConfig
{
    public int Button { get; set; }
    /// <summary>Nom libre (ex. "Switch 1 haut").</summary>
    public string Name { get; set; } = "";
    public string Action { get; set; } = Actions.None;
    /// <summary>Paramètre de l'action (nom d'appli pour "Couper une appli").</summary>
    public string Param { get; set; } = "";
}

/// <summary>Une notif personnalisable.</summary>
public sealed class NotifEvent
{
    public bool Enabled { get; set; } = true;
    public string Text { get; set; } = "";
    public string Color { get; set; } = "#00C8AA";
}

public sealed class NotifStyle
{
    /// <summary>haut, haut_gauche, haut_droite, bas, bas_droite</summary>
    public string Position { get; set; } = "haut";
    public int DurationMs { get; set; } = 1500;
    /// <summary>Taille en % (80 à 160).</summary>
    public int Scale { get; set; } = 100;
    /// <summary>Opacité en % (40 à 100).</summary>
    public int Opacity { get; set; } = 95;

    public static readonly (string Id, string Label)[] Positions =
    {
        ("haut", "En haut au centre"), ("haut_gauche", "En haut à gauche"), ("haut_droite", "En haut à droite"),
        ("bas", "En bas au centre"), ("bas_droite", "En bas à droite"),
    };
}

public static class Targets
{
    public const string Master = "*general*";
    public const string Mic = "*micro*";

    public static string Display(string t) => t switch
    {
        Master => "Volume général",
        Mic => "Micro",
        null or "" => "(aucune)",
        _ => t
    };

    public static string FromDisplay(string d)
    {
        d = (d ?? "").Trim();
        if (d.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) d = d[..^4];
        return d switch
        {
            "Volume général" => Master,
            "Micro" => Mic,
            "(aucune)" => "",
            _ => d
        };
    }

    /// <summary>Joli nom pour l'affichage (brave -> Brave).</summary>
    public static string Pretty(string t)
    {
        var d = Display(t);
        return d.Length > 0 && char.IsLower(d[0]) ? char.ToUpper(d[0]) + d[1..] : d;
    }
}

public static class Actions
{
    public const string None = "aucune";
    public const string MuteMic = "mute_micro";
    public const string MuteSound = "mute_son";
    public const string MuteApp = "mute_appli";
    public const string PlayPause = "lecture_pause";
    public const string Next = "piste_suivante";
    public const string Prev = "piste_precedente";
    public const string SwitchOutput = "changer_sortie";
    public const string VolUp = "volume_plus";
    public const string VolDown = "volume_moins";
    public const string Stop = "stop";
    public const string Hotkey = "raccourci";
    public const string Launch = "lancer";
    public const string Screenshot = "capture";
    public const string TogglePause = "pause_appli";
    public const string OpenSettings = "ouvrir_reglages";

    public static readonly (string Id, string Label)[] All =
    {
        (None, "Rien"),
        (MuteMic, "Couper / remettre le micro"),
        (MuteSound, "Couper / remettre le son"),
        (MuteApp, "Couper / remettre une appli"),
        (VolUp, "Volume général +"),
        (VolDown, "Volume général −"),
        (PlayPause, "Lecture / pause"),
        (Next, "Piste suivante"),
        (Prev, "Piste précédente"),
        (Stop, "Stop (média)"),
        (SwitchOutput, "Changer de sortie audio"),
        (Hotkey, "Raccourci clavier"),
        (Launch, "Ouvrir un programme / un site"),
        (Screenshot, "Capture d'écran"),
        (TogglePause, "Pause des potars"),
        (OpenSettings, "Ouvrir ces réglages"),
    };

    /// <summary>Actions qui ont besoin d'un paramètre, avec suggestions.</summary>
    public static string[] ParamSuggestions(string id) => id switch
    {
        MuteApp => new[] { "Discord", "brave", "Spotify" },
        VolUp or VolDown => new[] { "2", "5", "10" },
        Hotkey => new[] { "Ctrl+Shift+M", "Ctrl+Shift+D", "Alt+F10", "Win+Alt+R", "Win+G" },
        Launch => new[] { "https://www.youtube.com", "https://open.spotify.com", "calc", "notepad" },
        _ => null
    };

    public static string ParamHint(string id) => id switch
    {
        MuteApp => "Appli à couper (ex. Discord, brave, Spotify)",
        VolUp or VolDown => "Pas en % (ex. 5)",
        Hotkey => "Raccourci à envoyer, ex. Ctrl+Shift+M, Alt+F10, Win+G",
        Launch => "Programme, fichier ou adresse web à ouvrir",
        _ => ""
    };

    /// <summary>Affectation proposée par l'assistant, dans l'ordre où on actionne les switches.</summary>
    public static readonly (string Name, string Action, string Param)[] Preset =
    {
        ("Switch 1 haut", MuteMic, ""),
        ("Switch 1 bas", MuteSound, ""),
        ("Switch 2 haut", PlayPause, ""),
        ("Switch 2 bas", Stop, ""),
        ("Switch 3 haut", Next, ""),
        ("Switch 3 bas", Prev, ""),
        ("Switch 4 haut", VolUp, "5"),
        ("Switch 4 bas", VolDown, "5"),
        ("Switch 5 haut", MuteApp, "Discord"),
        ("Switch 5 bas", MuteApp, "brave"),
        ("Switch 6 haut", SwitchOutput, ""),
        ("Switch 6 bas", Screenshot, ""),
        ("Switch 7 haut", Launch, "https://www.youtube.com"),
        ("Switch 7 bas", OpenSettings, ""),
    };
}

/// <summary>Les notifs disponibles, avec leurs valeurs par défaut. Glyphes = police Segoe MDL2 Assets.</summary>
public static class NotifIds
{
    public static readonly (string Id, string Label, string Text, string Color, string Glyph)[] All =
    {
        ("micro_coupe",  "Micro coupé",          "Micro coupé",      "#F04747", ""),
        ("micro_active", "Micro activé",         "Micro activé",     "#43C878", ""),
        ("son_coupe",    "Son coupé",            "Son coupé",        "#F04747", ""),
        ("son_active",   "Son activé",           "Son activé",       "#43C878", ""),
        ("appli_coupee", "Appli coupée",         "{app} coupé",      "#F0A030", ""),
        ("appli_remise", "Appli remise",         "{app} remis",      "#43C878", ""),
        ("sortie",       "Sortie audio changée", "Sortie : {nom}",   "#588CFF", ""),
        ("lecture",      "Lecture / pause",      "Lecture / pause",  "#B07CFF", ""),
        ("suivante",     "Piste suivante",       "Piste suivante",   "#B07CFF", ""),
        ("precedente",   "Piste précédente",     "Piste précédente", "#B07CFF", ""),
    };

    public static string Glyph(string id)
    {
        foreach (var e in All) if (e.Id == id) return e.Glyph;
        return "";
    }
}

public sealed class AppConfig
{
    public string DeviceId { get; set; } = "";
    /// <summary>Interrupteur général des notifs.</summary>
    public bool Notifications { get; set; } = true;
    public NotifStyle NotifStyle { get; set; } = new();
    public Dictionary<string, NotifEvent> NotifEvents { get; set; } = new();
    public List<AxisConfig> Axes { get; set; } = new();
    public List<ButtonConfig> Buttons { get; set; } = new();

    public static readonly string[] DefaultColors = { "#5865F2", "#FB542B", "#00C8AA", "#F5B83D" };

    [JsonIgnore] public static string FilePath => Path.Combine(AppContext.BaseDirectory, "config.json");
    /// <summary>Copie de secours dans %APPDATA%, au cas où le fichier principal serait perdu ou abîmé.</summary>
    [JsonIgnore] public static string BackupPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StreamdeckMaison", "config.json");

    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    static AppConfig TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), Opts);
        }
        catch
        {
            try { File.Copy(path, path + ".abime", true); } catch { }
            return null;
        }
    }

    public static AppConfig Load(out bool isNew)
    {
        isNew = false;
        var c = TryRead(FilePath) ?? TryRead(BackupPath);
        if (c == null) { isNew = true; c = new AppConfig(); }

        c.NotifStyle ??= new NotifStyle();
        c.NotifEvents ??= new();
        c.Axes ??= new();
        c.Buttons ??= new();
        while (c.Axes.Count < 4) c.Axes.Add(new AxisConfig());
        for (int i = 0; i < c.Axes.Count; i++)
        {
            var a = c.Axes[i];
            if (string.IsNullOrWhiteSpace(a.Name)) a.Name = $"Potar {i + 1}";
            if (string.IsNullOrWhiteSpace(a.Color)) a.Color = DefaultColors[i % DefaultColors.Length];
            a.Sanitize();
        }
        foreach (var (id, _, text, color, _) in NotifIds.All)
            if (!c.NotifEvents.ContainsKey(id))
                c.NotifEvents[id] = new NotifEvent { Enabled = true, Text = text, Color = color };
        if (isNew)
        {
            c.Axes[0].Target = "Discord";
            c.Axes[1].Target = "brave";
        }
        return c;
    }

    public void Save()
    {
        string json;
        try { json = JsonSerializer.Serialize(this, Opts); } catch { return; }
        Write(FilePath, json);
        try { Directory.CreateDirectory(Path.GetDirectoryName(BackupPath)); } catch { }
        Write(BackupPath, json);
    }

    static void Write(string path, string json)
    {
        try
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, true);
        }
        catch { }
    }
}
