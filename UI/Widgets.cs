using System.Drawing.Drawing2D;

namespace TeaEstate;

internal static class Shapes
{
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Max(1f, radius * 2);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>White rounded card with a soft shadow. radius is given at 100% scaling.</summary>
    public static void Card(Graphics g, Rectangle bounds, float radius, Color fill)
    {
        float k = Ui.K;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var body = new RectangleF(1, 1, bounds.Width - 4 * k, bounds.Height - 5 * k);
        using (var shadow = Round(new RectangleF(body.X, body.Y + 2 * k, body.Width, body.Height), radius * k))
        using (var sb = new SolidBrush(Color.FromArgb(26, 20, 50, 30)))
            g.FillPath(sb, shadow);
        using var path = Round(body, radius * k);
        using var fb = new SolidBrush(fill);
        g.FillPath(fb, path);
    }
}

/// <summary>White rounded card with a soft shadow; hosts a title and a chart.</summary>
public class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Padding = new Padding(Ui.S(12), Ui.S(10), Ui.S(12), Ui.S(14));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Shapes.Card(e.Graphics, ClientRectangle, 12, Color.FromArgb(246, 255, 255, 255));
    }
}

/// <summary>A number tile: icon, small title, big value, small caption. Click opens the page in <see cref="Target"/>.</summary>
public class KpiCard : Control
{
    public string Title = "", Value = "", Sub = "", Icon = "\u25CF";
    public Color Accent = Ui.Green, ValueColor = Color.FromArgb(0x1e, 0x2a, 0x22);
    /// <summary>Menu name of the page this tile opens when clicked (null = not clickable).</summary>
    public string? Target;
    private bool _hover;
    private static readonly ToolTip Tip = new();

    public KpiCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(Ui.S(260), Ui.S(92));
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        if (Target != null) { _hover = true; Cursor = Cursors.Hand; Tip.SetToolTip(this, "Click to open " + Target); Invalidate(); }
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (Target != null) AppState.NavigateTo(Target);
    }

    public void Set(string value, string sub = "", Color? valueColor = null)
    {
        Value = value; Sub = sub; ValueColor = valueColor ?? Color.FromArgb(0x1e, 0x2a, 0x22);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Ui.K;
        Shapes.Card(g, ClientRectangle, 12, Color.FromArgb(246, 255, 255, 255));
        var body = new RectangleF(1, 1, Width - 4 * k, Height - 5 * k);
        if (_hover)
        {
            using var hp = Shapes.Round(body, 12 * k);
            using var pen = new Pen(Accent, 1.8f * k);
            g.DrawPath(pen, hp);
        }
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // accent stripe on the left edge (clipped to the rounded card)
        using (var clip = Shapes.Round(body, 12 * k))
        {
            g.SetClip(clip);
            using var stripe = new SolidBrush(Accent);
            g.FillRectangle(stripe, 1, 1, 6 * k, Height);
            g.ResetClip();
        }

        // icon in a tinted circle
        float cy = (Height - 4 * k) / 2f, d = 44 * k;
        using (var tint = new SolidBrush(Color.FromArgb(34, Accent)))
            g.FillEllipse(tint, 18 * k, cy - d / 2, d, d);
        using (var iconFont = new Font("Segoe UI Symbol", 15f))
        using (var ib = new SolidBrush(Accent))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(Icon, iconFont, ib, new RectangleF(18 * k, cy - d / 2, d, d), center);

        using var fmt = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        float x = 74 * k, w = Width - x - 10 * k;
        using var muted = new SolidBrush(Color.FromArgb(0x7a, 0x84, 0x7c));
        using var vb = new SolidBrush(ValueColor);
        using var valueFont = new Font("Segoe UI", 17f, FontStyle.Bold);
        g.DrawString(Title, Ui.SmallFont, muted, new RectangleF(x, 10 * k, w, 18 * k), fmt);
        g.DrawString(Value, valueFont, vb, new RectangleF(x, 27 * k, w, 34 * k), fmt);
        g.DrawString(Sub, Ui.SmallFont, muted, new RectangleF(x, Height - 28 * k, w, 18 * k), fmt);
    }
}

/// <summary>Banner at the top of the dashboard: estate, month, progress of the month and three headline numbers.</summary>
public class HeroPanel : Control
{
    public string Title = "", Month = "", Today = "", ProgressText = "";
    public double Progress;
    public List<(string Label, string Value)> Stats = new();

    public HeroPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = Ui.S(138);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Ui.K;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0, 0, Width - 2 * k, Height - 4 * k);
        using var path = Shapes.Round(rect, 16 * k);
        using (var br = new LinearGradientBrush(rect, Color.FromArgb(0x1b, 0x4f, 0x30), Color.FromArgb(0x4a, 0xa3, 0x6c), 18f))
            g.FillPath(br, path);

        g.SetClip(path);
        using (var soft = new SolidBrush(Color.FromArgb(24, Color.White)))
        {
            g.FillEllipse(soft, Width - 260 * k, -110 * k, 330 * k, 330 * k);
            g.FillEllipse(soft, Width - 420 * k, 50 * k, 200 * k, 200 * k);
        }
        g.ResetClip();

        using var white = new SolidBrush(Color.White);
        using var soft2 = new SolidBrush(Color.FromArgb(225, Color.White));
        using var titleFont = new Font("Segoe UI", 21f, FontStyle.Bold);
        using var monthFont = new Font("Segoe UI Semibold", 13f);
        g.DrawString("\U0001F33F " + Title, titleFont, white, 24 * k, 10 * k);
        g.DrawString(Month, monthFont, white, 26 * k, 50 * k);
        g.DrawString(Today, Ui.SmallFont, soft2, 27 * k, 78 * k);

        // progress of the month
        float bw = Math.Min(360 * k, Width * 0.33f);
        var track = new RectangleF(26 * k, 104 * k, bw, 8 * k);
        using (var tp = Shapes.Round(track, 4 * k))
        using (var tb = new SolidBrush(Color.FromArgb(70, Color.White)))
            g.FillPath(tb, tp);
        if (Progress > 0)
        {
            var fill = new RectangleF(track.X, track.Y, Math.Max(8 * k, (float)(bw * Math.Min(1, Progress))), track.Height);
            using var fp = Shapes.Round(fill, 4 * k);
            g.FillPath(white, fp);
        }
        g.DrawString(ProgressText, Ui.SmallFont, soft2, track.Right + 10 * k, 98 * k);

        // headline numbers, right-aligned
        using var valFont = new Font("Segoe UI", 19f, FontStyle.Bold);
        float colW = 190 * k, x = Width - 20 * k - colW;
        for (int i = Stats.Count - 1; i >= 0; i--)
        {
            if (x < 470 * k) break;
            g.DrawString(Stats[i].Label, Ui.SmallFont, soft2, x, 30 * k);
            g.DrawString(Stats[i].Value, valFont, white, x - 2 * k, 48 * k);
            x -= colW + 8 * k;
        }
    }
}

/// <summary>Section title on a rounded white pill, readable on top of the photo.</summary>
public class SectionLabel : Control
{
    public Color Dot = Ui.Green;

    public SectionLabel(string text)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        Text = text;
        Height = Math.Max(Ui.S(34), TextRenderer.MeasureText("Ag", Font).Height + Ui.S(10));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Width = TextRenderer.MeasureText(Text, Font).Width + Ui.S(52);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Ui.K;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var pill = new RectangleF(0.5f, 2 * k, Width - 2, Height - 5 * k);
        using (var path = Shapes.Round(pill, pill.Height / 2f))
        using (var b = new SolidBrush(Color.FromArgb(238, 255, 255, 255)))
            g.FillPath(b, path);
        using (var d = new SolidBrush(Dot))
            g.FillEllipse(d, 14 * k, Height / 2f - 5 * k, 10 * k, 10 * k);
        using var tb = new SolidBrush(Ui.GreenDark);
        using var fmt = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Text, Font, tb, new RectangleF(32 * k, 0, Width - 34 * k, Height - 1), fmt);
    }
}

/// <summary>Toolbar strip with softly rounded translucent white background.</summary>
public class SoftFlow : FlowLayoutPanel
{
    public SoftFlow()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Padding = new Padding(Ui.S(12), Ui.S(8), Ui.S(6), Ui.S(2));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        Shapes.Card(e.Graphics, ClientRectangle, 12, Color.FromArgb(236, 255, 255, 255));
    }
}

/// <summary>The title card at the top of every page: page icon and name, where it is in the menu, the month with
/// previous / next arrows, and a Tips switch that shows or hides the explanation text.
/// Its height follows the text size, so it stays clear at any Windows display scaling.</summary>
public class PageHeader : Control
{
    public string Icon = "\u25CF", Title = "", Crumb = "", Hint = "";
    public string? MonthText;
    /// <summary>Height this header needs at its current width (grows when the tips text is shown).</summary>
    public int DesiredHeight { get; private set; }
    public event Action? DesiredHeightChanged;

    private static readonly Font HintFont = new("Segoe UI", 9.5f);
    private static readonly Font TitleFont = new("Segoe UI", 16f, FontStyle.Bold);
    private static readonly int TitleH = TextRenderer.MeasureText("Ag", TitleFont).Height;
    private static readonly int CrumbH = TextRenderer.MeasureText("Ag", Ui.SmallFont).Height;
    private Rectangle _prev, _next, _label, _tips;
    private int _hot = -1;     // 0 previous month, 1 next month, 2 month name (= this month), 3 tips switch

    /// <summary>Height of the title row.</summary>
    private static int TopH => Math.Max(Ui.S(66), TitleH + CrumbH + Ui.S(20));

    public PageHeader()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        DesiredHeight = TopH;
        Height = TopH;
        UiPrefs.Changed += OnPrefs;
    }

    private void OnPrefs() { Recalc(); Invalidate(); }

    public void Apply(string icon, string title, string group, string menuName, string? month)
    {
        Icon = icon; Title = title; MonthText = month;
        Crumb = string.IsNullOrEmpty(group) ? "" : $"{group}  \u203A  {menuName}";
        Recalc();
        Invalidate();
    }

    private bool TipsOn => UiPrefs.Current.ShowTips && Hint.Length > 0;

    private int HintHeight()
    {
        if (!TipsOn || Width < Ui.S(160)) return 0;
        var size = TextRenderer.MeasureText(Hint, HintFont, new Size(Width - Ui.S(44), 0), TextFormatFlags.WordBreak);
        return size.Height + Ui.S(12);
    }

    private void Recalc()
    {
        int h = TopH + HintHeight();
        if (h == DesiredHeight) return;
        DesiredHeight = h;
        DesiredHeightChanged?.Invoke();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Recalc(); }

    private void Zones()
    {
        int zh = Ui.S(30), zt = (TopH - zh) / 2, right = Width - Ui.S(18);
        _tips = Hint.Length > 0 ? new Rectangle(right - Ui.S(80), zt, Ui.S(80), zh) : Rectangle.Empty;
        int mx = _tips.IsEmpty ? right : _tips.Left - Ui.S(14);
        if (MonthText == null) { _prev = _next = _label = Rectangle.Empty; return; }
        int arrow = Ui.S(32), label = Ui.S(176);
        _next = new Rectangle(mx - arrow, zt, arrow, zh);
        _label = new Rectangle(_next.Left - label, zt, label, zh);
        _prev = new Rectangle(_label.Left - arrow, zt, arrow, zh);
    }

    private int HitZone(Point p)
    {
        if (_prev.Contains(p)) return 0;
        if (_next.Contains(p)) return 1;
        if (_label.Contains(p)) return 2;
        if (_tips.Contains(p)) return 3;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Zones();
        int z = HitZone(e.Location);
        if (z != _hot) { _hot = z; Cursor = z >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Zones();
        switch (HitZone(e.Location))
        {
            case 0: AppState.ShiftMonth(-1); break;
            case 1: AppState.ShiftMonth(1); break;
            case 2: AppState.GoToday(); break;
            case 3: UiPrefs.Current.ShowTips = !UiPrefs.Current.ShowTips; UiPrefs.SaveAndApply(); break;
        }
        base.OnMouseDown(e);
    }

    private static GraphicsPath PillPath(Rectangle r) => Shapes.Round(r, r.Height / 2f);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Ui.K;
        int top = TopH;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        Zones();
        Shapes.Card(g, ClientRectangle, 14, Color.FromArgb(250, 255, 255, 255));

        // icon
        float d = 44 * k, iy = (top - d) / 2;
        using (var tint = new SolidBrush(Color.FromArgb(40, Ui.Green)))
            g.FillEllipse(tint, 18 * k, iy, d, d);
        using (var iconFont = new Font("Segoe UI Symbol", 16f))
        using (var ib = new SolidBrush(Ui.Green))
        using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(Icon, iconFont, ib, new RectangleF(18 * k, iy, d, d), mid);

        // title and where we are in the menu (stacked, centred in the title row)
        float tx = 74 * k, ty = (top - (TitleH + CrumbH)) / 2f;
        int rightEdge = (MonthText != null ? _prev.Left : !_tips.IsEmpty ? _tips.Left : Width) - Ui.S(12);
        using (var tb = new SolidBrush(Ui.GreenDark))
        using (var trim = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(Title, TitleFont, tb, new RectangleF(tx, ty, Math.Max(60 * k, rightEdge - tx), TitleH + 2), trim);
        using (var cb = new SolidBrush(Color.FromArgb(0x5a, 0x66, 0x5d)))
        using (var trim2 = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(Crumb, Ui.SmallFont, cb, new RectangleF(tx + 2 * k, ty + TitleH, Math.Max(60 * k, rightEdge - tx), CrumbH + 2), trim2);

        // month switcher
        if (MonthText != null)
        {
            var pill = Rectangle.FromLTRB(_prev.Left, _prev.Top, _next.Right, _next.Bottom);
            using (var pp = PillPath(pill))
            using (var pb = new SolidBrush(Color.FromArgb(0xe8, 0xf3, 0xeb)))
                g.FillPath(pb, pp);
            if (_hot is >= 0 and <= 2)
            {
                var z = _hot == 0 ? _prev : _hot == 1 ? _next : _label;
                using var hp = PillPath(z);
                using var hb = new SolidBrush(Color.FromArgb(0xcf, 0xe8, 0xd7));
                g.FillPath(hb, hp);
            }
            using var arrowFont = new Font("Segoe UI Symbol", 9f);
            using var gb = new SolidBrush(Ui.GreenDark);
            using var mid2 = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("\u25C0", arrowFont, gb, _prev, mid2);
            g.DrawString("\u25B6", arrowFont, gb, _next, mid2);
            g.DrawString(MonthText, Ui.BoldFont, gb, _label, mid2);
        }

        // tips switch
        if (!_tips.IsEmpty)
        {
            bool on = UiPrefs.Current.ShowTips;
            using var tp = PillPath(_tips);
            using (var fb = new SolidBrush(on ? Color.FromArgb(0xe3, 0xf0, 0xe6) : _hot == 3 ? Color.FromArgb(0xee, 0xf4, 0xef) : Color.White))
                g.FillPath(fb, tp);
            using (var pen = new Pen(Ui.Green, 1.3f * k)) g.DrawPath(pen, tp);
            using var mid3 = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var gb2 = new SolidBrush(Ui.GreenDark);
            g.DrawString("\u2139 Tips", Ui.BoldFont, gb2, _tips, mid3);
        }

        // explanation text
        int hh = HintHeight();
        if (hh > 0)
        {
            using var line = new Pen(Color.FromArgb(0xdd, 0xe7, 0xdf));
            g.DrawLine(line, 20 * k, top - 4 * k, Width - 22 * k, top - 4 * k);
            TextRenderer.DrawText(g, Hint, HintFont, new Rectangle(Ui.S(22), top, Width - Ui.S(44), hh), Color.FromArgb(0x3b, 0x44, 0x3d),
                TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) UiPrefs.Changed -= OnPrefs;
        base.Dispose(disposing);
    }
}
