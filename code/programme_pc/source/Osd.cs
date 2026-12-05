using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace StreamdeckMaison;

/// <summary>
/// Notif à l'écran. Elle ne prend jamais le focus (ton jeu garde la main)
/// et laisse passer les clics.
/// </summary>
public sealed class Osd : Form
{
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    readonly NotifStyle _style;
    string _text = "", _glyph = "";
    Color _accent = Theme.Accent;
    double _bar = -1;
    DateTime _shownAt;
    double _maxOpacity = 0.95;
    const int FadeMs = 300;

    public Osd(NotifStyle style)
    {
        _style = style;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Card;
        DoubleBuffered = true;
        _timer.Tick += (_, _) => Animate();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // TOPMOST | TOOLWINDOW | NOACTIVATE | TRANSPARENT (clics qui traversent) | LAYERED
            cp.ExStyle |= 0x8 | 0x80 | 0x08000000 | 0x20 | 0x80000;
            return cp;
        }
    }

    float K => DeviceDpi / 96f * Math.Clamp(_style.Scale, 60, 200) / 100f;

    /// <param name="bar">0..1 pour afficher une barre de volume, -1 sinon.</param>
    public void ShowMessage(string text, Color accent, string glyph, double bar = -1)
    {
        bool sameLayout = Visible && (bar >= 0) == (_bar >= 0) && text == _text;
        _text = text; _accent = accent; _glyph = glyph ?? ""; _bar = bar;
        _maxOpacity = Math.Clamp(_style.Opacity, 30, 100) / 100.0;

        if (!sameLayout)
        {
            float k = K;
            using var f = TextFont();
            var sz = TextRenderer.MeasureText(text, f);
            int h = (int)(52 * k);
            int w = (int)(h + 18 * k) + sz.Width + (int)(22 * k);
            if (bar >= 0) w = Math.Max(w, (int)(h + 18 * k) + (int)(200 * k)) + (int)(50 * k);
            Size = new Size(w, h);
            using (var path = Theme.Round(new RectangleF(0, 0, w, h), h / 2f))
                Region = new Region(path);
            var wa = Screen.PrimaryScreen.WorkingArea;
            int m = (int)(24 * DeviceDpi / 96f);
            int x = _style.Position switch
            {
                "haut_gauche" => wa.Left + m,
                "haut_droite" or "bas_droite" => wa.Right - w - m,
                _ => wa.Left + (wa.Width - w) / 2
            };
            int y = _style.Position.StartsWith("bas") ? wa.Bottom - h - m : wa.Top + m;
            Location = new Point(x, y);
        }
        Opacity = _maxOpacity;
        _shownAt = DateTime.UtcNow;
        if (!Visible) Show();
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
        Invalidate();
        _timer.Start();
    }

    Font TextFont() => new("Segoe UI Semibold", 12f * Math.Clamp(_style.Scale, 60, 200) / 100f);

    void Animate()
    {
        double ms = (DateTime.UtcNow - _shownAt).TotalMilliseconds;
        int hold = Math.Clamp(_style.DurationMs, 300, 10000);
        if (ms < hold) return;
        double t = (ms - hold) / FadeMs;
        if (t >= 1) { _timer.Stop(); Hide(); return; }
        Opacity = _maxOpacity * (1 - t);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Card);
        float k = K;
        int h = Height;
        // Pastille de couleur avec l'icône
        float d = h - 14 * k;
        float cx = 7 * k;
        using (var b = new SolidBrush(_accent)) g.FillEllipse(b, cx, (h - d) / 2, d, d);
        if (_glyph.Length > 0)
            using (var gf = new Font(Theme.IconFont, 13f * Math.Clamp(_style.Scale, 60, 200) / 100f))
                TextRenderer.DrawText(g, _glyph, gf, new Rectangle((int)cx, 0, (int)d, h), Theme.OnColor(_accent),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        int x = (int)(cx + d + 12 * k);
        using var f = TextFont();
        if (_bar < 0)
        {
            TextRenderer.DrawText(g, _text, f, new Rectangle(x, 0, Width - x - (int)(14 * k), h), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            return;
        }
        // Mode volume : nom + barre + %
        var ts = TextRenderer.MeasureText(_text, f);
        TextRenderer.DrawText(g, _text, f, new Rectangle(x, 0, ts.Width, h), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        string pct = $"{Math.Round(_bar * 100)} %";
        int pw = (int)(48 * k);
        TextRenderer.DrawText(g, pct, f, new Rectangle(Width - pw - (int)(16 * k), 0, pw, h), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        float bx = x + ts.Width + 10 * k, bw = Width - pw - 26 * k - bx, bh = 8 * k, by = (h - bh) / 2;
        if (bw > 10)
        {
            using (var p = Theme.Round(new RectangleF(bx, by, bw, bh), bh / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            if (_bar > 0)
                using (var p = Theme.Round(new RectangleF(bx, by, Math.Max(bh, (float)(bw * _bar)), bh), bh / 2)) using (var b = new SolidBrush(_accent)) g.FillPath(b, p);
        }
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
