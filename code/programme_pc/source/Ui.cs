using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace StreamdeckMaison;

// Petits contrôles dessinés à la main pour un look moderne et sombre.

/// <summary>Base : double buffer, fond = couleur du parent.</summary>
public class Smooth : Control
{
    public Smooth()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        ForeColor = Theme.Text;
    }

    protected bool Hover;
    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected Graphics Prep(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        return g;
    }

    protected float S(float v) => v * DeviceDpi / 96f;
}

/// <summary>Carte arrondie, avec éventuellement un liseré de couleur à gauche.</summary>
public class Card : Panel
{
    Color _stripe = Color.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Stripe { get => _stripe; set { _stripe = value; Invalidate(); } }

    public Card()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Padding = new Padding(16);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        float r = 14 * DeviceDpi / 96f;
        using var p = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), r);
        using (var b = new SolidBrush(BackColor)) g.FillPath(b, p);
        if (_stripe != Color.Empty)
        {
            g.SetClip(p);
            using var sb = new SolidBrush(_stripe);
            g.FillRectangle(sb, 0, 0, 5 * DeviceDpi / 96f, Height);
            g.ResetClip();
        }
    }
}

/// <summary>Bouton arrondi. Avec Accent : bouton plein coloré.</summary>
public class FlatBtn : Smooth
{
    Color _accent = Color.Empty;
    string _glyph = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get => _accent; set { _accent = value; Invalidate(); } }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Glyph { get => _glyph; set { _glyph = value; Invalidate(); } }

    public FlatBtn(string text, int w = 110, int h = 32)
    {
        Text = text;
        Size = new Size(w, h);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.5f);
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        Color fill = _accent != Color.Empty
            ? (Hover ? Theme.Mix(_accent, Color.White, 0.15) : _accent)
            : (Hover ? Theme.FieldHi : Theme.Field);
        Color fg = _accent != Color.Empty ? Theme.OnColor(_accent) : Theme.Text;
        using (var p = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), S(8)))
        using (var b = new SolidBrush(fill)) g.FillPath(b, p);
        var r = ClientRectangle;
        if (!string.IsNullOrEmpty(_glyph))
        {
            using var gf = new Font(Theme.IconFont, Font.Size * 0.95f);
            var gs = TextRenderer.MeasureText(_glyph, gf);
            var ts = string.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(Text, Font);
            int total = gs.Width + (ts.Width > 0 ? ts.Width : 0) - (ts.Width > 0 ? (int)S(6) : 0);
            int x = (Width - total) / 2;
            TextRenderer.DrawText(g, _glyph, gf, new Rectangle(x, 0, gs.Width, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (ts.Width > 0)
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x + gs.Width - (int)S(2), 0, ts.Width, Height), fg, TextFormatFlags.VerticalCenter);
        }
        else
            TextRenderer.DrawText(g, Text, Font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Interrupteur on/off avec son libellé à gauche.</summary>
public class Toggle : Smooth
{
    bool _on;
    Color _color = Theme.Accent;
    public event EventHandler CheckedChanged;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked { get => _on; set { if (_on == value) return; _on = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); } }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OnColor { get => _color; set { _color = value; Invalidate(); } }

    public Toggle(string text, bool on, int w = 300)
    {
        Text = text;
        _on = on;
        Size = new Size(w, 30);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.75f);
    }

    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        float sw = S(40), sh = S(22);
        var sr = new RectangleF(Width - sw - 1, (Height - sh) / 2, sw, sh);
        if (!string.IsNullOrEmpty(Text) && Width - sw - S(8) > 4)
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, (int)(Width - sw - S(8)), Height), Hover ? Theme.Text : Theme.Mix(Theme.Text, Theme.Dim, 0.25),
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using (var p = Theme.Round(sr, sh / 2))
        using (var b = new SolidBrush(_on ? _color : Theme.Track)) g.FillPath(b, p);
        float k = sh - S(6);
        float kx = _on ? sr.Right - k - S(3) : sr.X + S(3);
        using (var b = new SolidBrush(_on ? Theme.OnColor(_color) == Color.White ? Color.White : Color.FromArgb(20, 20, 24) : Theme.Dim))
            g.FillEllipse(b, kx, sr.Y + S(3), k, k);
    }
}

/// <summary>Curseur : libellé à gauche, valeur à droite, piste en dessous.</summary>
public class Slider : Smooth
{
    double _value, _min, _max, _step;
    Color _color = Theme.Accent;
    bool _drag;
    public Func<double, string> Format = v => v.ToString("0");
    public event EventHandler ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Value
    {
        get => _value;
        set
        {
            double v = Math.Clamp(Math.Round(value / _step) * _step, _min, _max);
            if (Math.Abs(v - _value) < 1e-9) return;
            _value = v; Invalidate(); ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BarColor { get => _color; set { _color = value; Invalidate(); } }

    public Slider(string label, double min, double max, double step, double value, int w = 300)
    {
        Text = label; _min = min; _max = max; _step = step;
        _value = Math.Clamp(value, min, max);
        Size = new Size(w, 44);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.75f);
    }

    RectangleF TrackRect => new(S(8), Height - S(14), Width - S(16), S(6));

    void SetFromX(int x)
    {
        var t = TrackRect;
        Value = _min + (_max - _min) * Math.Clamp((x - t.X) / t.Width, 0, 1);
    }

    protected override void OnMouseDown(MouseEventArgs e) { _drag = true; Capture = true; SetFromX(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromX(e.X); base.OnMouseMove(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _drag = false; Capture = false; base.OnMouseUp(e); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Value += Math.Sign(e.Delta) * _step;
        if (e is HandledMouseEventArgs h) h.Handled = true;
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        var top = new Rectangle(0, 0, Width, (int)(Height - S(20)));
        TextRenderer.DrawText(g, Text, Font, top, Theme.Mix(Theme.Text, Theme.Dim, 0.25), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        using (var vf = new Font("Segoe UI Semibold", Font.Size))
            TextRenderer.DrawText(g, Format(_value), vf, top, Theme.Text, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        var t = TrackRect;
        using (var p = Theme.Round(t, t.Height / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
        float frac = (float)((_value - _min) / (_max - _min));
        var f = new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * frac), t.Height);
        using (var p = Theme.Round(f, t.Height / 2)) using (var b = new SolidBrush(_color)) g.FillPath(b, p);
        float k = S(Hover || _drag ? 16 : 14);
        float kx = t.X + t.Width * frac - k / 2;
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, t.Y + t.Height / 2 - k / 2, k, k);
    }
}

/// <summary>Pastille de couleur : clic = palette.</summary>
public class Swatch : Smooth
{
    Color _c;
    public event EventHandler ColorChanged;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Value { get => _c; set { _c = value; Invalidate(); } }

    public Swatch(Color c, int size = 26)
    {
        _c = c;
        Size = new Size(size, size);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        float pad = S(2);
        using (var b = new SolidBrush(_c)) g.FillEllipse(b, pad, pad, Width - 2 * pad - 1, Height - 2 * pad - 1);
        if (Hover) using (var pen = new Pen(Color.White, S(2))) g.DrawEllipse(pen, pad, pad, Width - 2 * pad - 1, Height - 2 * pad - 1);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (SuppressPopup) return;
        var dd = new ToolStripDropDown { Padding = Padding.Empty, BackColor = Theme.CardHi, DropShadowEnabled = true };
        int cell = (int)S(30), cols = 6;
        var panel = new Panel { BackColor = Theme.CardHi, Size = new Size(cols * cell + (int)S(12), ((Theme.Palette.Length + cols - 1) / cols) * cell + (int)S(12)) };
        for (int i = 0; i < Theme.Palette.Length; i++)
        {
            var col = Theme.Parse(Theme.Palette[i], Theme.Accent);
            var s = new Swatch(col, cell) { Location = new Point((int)S(6) + (i % cols) * cell, (int)S(6) + (i / cols) * cell) };
            s.MouseUp += (_, _) => { Value = col; ColorChanged?.Invoke(this, EventArgs.Empty); dd.Close(); };
            s.SuppressPopup = true;
            panel.Controls.Add(s);
        }
        dd.Items.Add(new ToolStripControlHost(panel) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false, Size = panel.Size });
        dd.Show(this, new Point(0, Height));
    }

    internal bool SuppressPopup;
}

/// <summary>Entrée du menu de gauche.</summary>
public class NavItem : Smooth
{
    public readonly string GlyphText;
    bool _sel;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get => _sel; set { _sel = value; Invalidate(); } }

    public NavItem(string glyph, string text)
    {
        GlyphText = glyph; Text = text;
        Size = new Size(176, 42);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 10.5f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        if (_sel || Hover)
            using (var p = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), S(10)))
            using (var b = new SolidBrush(_sel ? Theme.CardHi : Theme.Card)) g.FillPath(b, p);
        if (_sel)
            using (var p = Theme.Round(new RectangleF(S(6), S(11), S(4), Height - S(22)), S(2)))
            using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
        var fg = _sel ? Theme.Text : Theme.Dim;
        using (var gf = new Font(Theme.IconFont, 12f))
            TextRenderer.DrawText(g, GlyphText, gf, new Rectangle((int)S(20), 0, (int)S(26), Height), _sel ? Theme.Accent : fg, TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, Text, Font, new Rectangle((int)S(52), 0, Width - (int)S(52), Height), fg, TextFormatFlags.VerticalCenter);
    }
}

/// <summary>Liste déroulante sombre (éléments dessinés à la main).</summary>
public class DarkCombo : ComboBox
{
    public DarkCombo(int w, bool editable)
    {
        Width = w;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.Field;
        ForeColor = Theme.Text;
        DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 24;
        Font = new Font("Segoe UI", 9.75f);
        MaxDropDownItems = 14;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        bool inEdit = (e.State & DrawItemState.ComboBoxEdit) != 0;
        using (var b = new SolidBrush(sel && !inEdit ? Theme.Accent : Theme.Field)) e.Graphics.FillRectangle(b, e.Bounds);
        var fg = sel && !inEdit ? Theme.OnColor(Theme.Accent) : Theme.Text;
        var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, r, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Champ texte arrondi.</summary>
public class TextField : Panel
{
    public readonly TextBox Box;
    public TextField(int w, string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(w, 30);
        BackColor = Theme.Field;
        Box = new TextBox
        {
            BorderStyle = BorderStyle.None, BackColor = Theme.Field, ForeColor = Theme.Text, Text = text,
            Font = new Font("Segoe UI", 9.75f), Location = new Point(10, 6), Width = w - 20, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
        };
        Controls.Add(Box);
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
        Cursor = Cursors.IBeam;
        Click += (_, _) => Box.Focus();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        using var p = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), 8 * DeviceDpi / 96f);
        using var b = new SolidBrush(Theme.Field);
        g.FillPath(b, p);
        if (Box.Focused)
            using (var pen = new Pen(Theme.Accent, 1.5f)) g.DrawPath(pen, p);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Box != null) Box.Location = new Point((int)(10 * DeviceDpi / 96f), (Height - Box.Height) / 2);
    }
}

/// <summary>Texte simple sans fond.</summary>
public class Txt : Label
{
    public Txt(string text, float size = 9.75f, bool bold = false, Color? color = null)
    {
        Text = text;
        AutoSize = true;
        Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        ForeColor = color ?? Theme.Dim;
        BackColor = Color.Transparent;
    }
}
