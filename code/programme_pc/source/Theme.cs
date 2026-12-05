using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace StreamdeckMaison;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(17, 18, 22);
    public static readonly Color Side = Color.FromArgb(12, 13, 16);
    public static readonly Color Card = Color.FromArgb(28, 30, 36);
    public static readonly Color CardHi = Color.FromArgb(36, 39, 46);
    public static readonly Color Field = Color.FromArgb(42, 45, 54);
    public static readonly Color FieldHi = Color.FromArgb(54, 58, 69);
    public static readonly Color Track = Color.FromArgb(50, 53, 63);
    public static readonly Color Text = Color.FromArgb(238, 239, 244);
    public static readonly Color Dim = Color.FromArgb(140, 145, 160);
    public static readonly Color Accent = Color.FromArgb(0, 200, 170);
    public static readonly Color Red = Color.FromArgb(240, 71, 71);
    public static readonly Color Green = Color.FromArgb(67, 200, 120);
    public static readonly Color Blue = Color.FromArgb(88, 140, 255);

    /// <summary>Palette proposée pour les couleurs (potars, notifs).</summary>
    public static readonly string[] Palette =
    {
        "#5865F2", "#588CFF", "#00B4FF", "#00C8AA", "#43C878", "#A6E22E",
        "#F5B83D", "#F0A030", "#FB542B", "#F04747", "#FF5FA2", "#B07CFF",
    };

    public static readonly string IconFont = "Segoe MDL2 Assets";

    public static Color Parse(string hex, Color fallback)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length != 6) return fallback;
            return Color.FromArgb(Convert.ToInt32(hex[..2], 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16));
        }
        catch { return fallback; }
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Mélange deux couleurs (t = 0 : a, t = 1 : b).</summary>
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>Texte lisible sur une couleur (noir sur clair, blanc sur foncé).</summary>
    public static Color OnColor(Color c) => (c.R * 0.299 + c.G * 0.587 + c.B * 0.114) > 150 ? Color.FromArgb(20, 20, 24) : Color.White;

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Barre de titre sombre (Windows 10 20H1+ / 11) + coins arrondis sur Windows 11.</summary>
    public static void DarkTitleBar(IntPtr hwnd)
    {
        int on = 1;
        try { DwmSetWindowAttribute(hwnd, 20, ref on, 4); } catch { }
        int caption = 0x00161412; // couleur de la barre de titre (BGR) sur Windows 11
        try { DwmSetWindowAttribute(hwnd, 35, ref caption, 4); } catch { }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
}
