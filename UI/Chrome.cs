using System.Drawing.Drawing2D;

namespace TeaEstate;

// =====================================================================================================
// Background photo
// =====================================================================================================
internal static class Backdrop
{
    /// <summary>The chosen photo (or the bundled bg.jpg), reduced to at most 1920 px so redrawing it stays quick.</summary>
    public static Bitmap? Load()
    {
        try
        {
            var path = UiPrefs.Current.BackgroundPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) path = Path.Combine(AppContext.BaseDirectory, "bg.jpg");
            if (!File.Exists(path)) return null;
            using var fs = File.OpenRead(path);
            using var img = Image.FromStream(fs);
            float k = Math.Min(1f, 1920f / Math.Max(img.Width, img.Height));
            var bmp = new Bitmap(Math.Max(1, (int)(img.Width * k)), Math.Max(1, (int)(img.Height * k)));
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, 0, 0, bmp.Width, bmp.Height);
            return bmp;
        }
        catch { return null; }
    }
}

/// <summary>A panel that paints the estate photo (cropped to fill, with an adjustable white wash). Transparent children show it through.</summary>
public class PhotoPanel : Panel
{
    private Bitmap? _img, _cache;
    private Size _cacheSize;
    private string _lastKey = "";

    public PhotoPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _img = Backdrop.Load();
        UiPrefs.Changed += OnPrefsChanged;
    }

    private void OnPrefsChanged()
    {
        string key = (UiPrefs.Current.BackgroundPath ?? "") + "|" + UiPrefs.Current.Overlay;
        if (key == _lastKey && _img != null) return;      // some other preference changed - the photo is the same
        _lastKey = key;
        _img?.Dispose();
        _img = Backdrop.Load();
        _cache?.Dispose();
        _cache = null;
        Invalidate(true);
    }

    private void Build(Size size)
    {
        _cache?.Dispose();
        _cache = new Bitmap(size.Width, size.Height);
        _cacheSize = size;
        using var g = Graphics.FromImage(_cache);
        var r = new Rectangle(Point.Empty, size);
        if (_img != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Max((float)size.Width / _img.Width, (float)size.Height / _img.Height);
            float sw = size.Width / scale, sh = size.Height / scale;
            g.DrawImage(_img, r, (_img.Width - sw) / 2, (_img.Height - sh) / 2, sw, sh, GraphicsUnit.Pixel);
        }
        else
        {
            using var br = new LinearGradientBrush(r, Color.FromArgb(0xe9, 0xf1, 0xea), Color.FromArgb(0xcf, 0xe2, 0xd3), 90f);
            g.FillRectangle(br, r);
        }
        int alpha = (int)(Math.Clamp(UiPrefs.Current.Overlay, 0, 95) * 2.55);
        if (alpha > 0)
        {
            using var wash = new SolidBrush(Color.FromArgb(alpha, 247, 250, 246));
            g.FillRectangle(wash, r);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var size = ClientSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        if (_cache == null || _cacheSize != size) Build(size);
        e.Graphics.DrawImageUnscaled(_cache!, 0, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UiPrefs.Changed -= OnPrefsChanged;
            _img?.Dispose();
            _cache?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>PhotoPanel that scrolls its contents while the photo stays put.</summary>
public class ScrollPhotoPanel : PhotoPanel
{
    public ScrollPhotoPanel() { AutoScroll = true; }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x0115 || m.Msg == 0x020A) Invalidate(true);     // WM_VSCROLL, WM_MOUSEWHEEL: repaint so the photo does not slide
    }
}

// =====================================================================================================
// Top bar pieces
// =====================================================================================================
public class GradientPanel : Panel
{
    public Color From = Color.FromArgb(0x15, 0x45, 0x2a), To = Color.FromArgb(0x36, 0x93, 0x5e);

    public GradientPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        var r = ClientRectangle;
        using var br = new LinearGradientBrush(r, From, To, 0f);
        e.Graphics.FillRectangle(br, r);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var soft = new SolidBrush(Color.FromArgb(20, Color.White));
        e.Graphics.FillEllipse(soft, Width - 220, -90, 260, 260);
        e.Graphics.FillEllipse(soft, Width - 520, 10, 120, 120);
    }
}

/// <summary>Rounded button (top bar and page toolbars). Works with the mouse and the keyboard (Tab, Space, Enter).</summary>
public class PillButton : Control
{
    public Color Fill = Color.FromArgb(238, 255, 255, 255), FillHover = Color.White, TextColor = Ui.GreenDark, Outline = Color.Empty;
    private bool _hover, _down;

    public PillButton(string text)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.StandardClick |
                 ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI Semibold", 9.5f);
        Cursor = Cursors.Hand;
        Height = Ui.S(32);
        Margin = new Padding(3, 0, 3, 0);
        Text = text;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Width = Math.Max(Ui.S(34), TextRenderer.MeasureText(Text, Font).Width + Ui.S(26));
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        using var path = Shapes.Round(r, Height / 2f - 1);
        var fill = _down ? ControlPaint.Dark(FillHover, 0.05f) : _hover ? FillHover : Fill;
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (Outline != Color.Empty)
            using (var pen = new Pen(Outline, 1.3f)) g.DrawPath(pen, path);
        if (Focused && ShowFocusCues)
        {
            float gap = 3.5f * Ui.K;
            var inner = new RectangleF(gap, gap, Width - 2 * gap - 1, Height - 2 * gap - 1);
            using var fp = Shapes.Round(inner, Math.Max(2, Height / 2f - 4));
            using var pen = new Pen(Color.FromArgb(160, TextColor), 1f) { DashStyle = DashStyle.Dot };
            g.DrawPath(pen, fp);
        }
        using var tb = new SolidBrush(TextColor);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height - 1), fmt);
    }
}

// =====================================================================================================
// Left menu
// =====================================================================================================
public class NavList : Control
{
    private sealed record Entry(string Title, string Icon, bool Header);

    private readonly List<Entry> _entries = new();
    private readonly ToolTip _tip = new();
    private readonly int _pad = Ui.S(8), _headerH = Ui.S(28);
    private int _itemH = Ui.S(38);
    private int _selected = -1, _hover = -1, _scrollY;
    private bool _collapsed;

    /// <summary>Raised with the index (0-based, headers not counted) of the chosen page.</summary>
    public event Action<int>? PageChosen;

    public NavList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Width = Ui.S(236);
        Font = new Font("Segoe UI", 10.5f);
    }

    /// <summary>Icons only (narrow menu); the page name appears as a tooltip.</summary>
    public bool Collapsed
    {
        get => _collapsed;
        set { _collapsed = value; _tip.SetToolTip(this, ""); Invalidate(); }
    }

    public void AddHeader(string title) { _entries.Add(new Entry(title, "", true)); RecalcHeights(); }
    public void AddItem(string title, string icon) { _entries.Add(new Entry(title, icon, false)); RecalcHeights(); }

    public int SelectedPage
    {
        get => _selected < 0 ? -1 : _entries.Take(_selected).Count(e => !e.Header);
        set => Select(value, raise: true);
    }

    /// <summary>Highlight a page by its number; raise = also open it.</summary>
    public void Select(int page, bool raise)
    {
        int idx = -1, n = -1;
        for (int i = 0; i < _entries.Count; i++)
            if (!_entries[i].Header && ++n == page) { idx = i; break; }
        Choose(idx, raise);
    }

    private void RecalcHeights()
    {
        int items = _entries.Count(e => !e.Header), heads = _entries.Count - items;
        if (items == 0) return;
        // shrink the rows (never below a readable size) so the whole menu fits in the window
        int min = Math.Max(Ui.S(28), TextRenderer.MeasureText("Ag", Font).Height + Ui.S(8));
        _itemH = Math.Clamp((Height - _pad * 2 - heads * _headerH) / items, min, Ui.S(40));
    }

    protected override void OnResize(EventArgs e)
    {
        RecalcHeights();
        ClampScroll();
        base.OnResize(e);
    }

    private int HeightOf(int i) => _entries[i].Header ? _headerH : _itemH;
    private int TopOf(int i) { int y = _pad; for (int k = 0; k < i; k++) y += HeightOf(k); return y; }
    private int ContentHeight => TopOf(_entries.Count) + _pad;

    private int HitTest(Point p)
    {
        int y = _pad - _scrollY;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (p.Y >= y && p.Y < y + HeightOf(i)) return _entries[i].Header ? -1 : i;
            y += HeightOf(i);
        }
        return -1;
    }

    private void Choose(int idx, bool raise)
    {
        if (idx < 0 || idx >= _entries.Count || _entries[idx].Header) return;
        _selected = idx;
        // keep the chosen row visible
        int top = TopOf(idx), bottom = top + _itemH;
        if (top - _scrollY < 0) _scrollY = top - _pad;
        else if (bottom - _scrollY > Height) _scrollY = bottom - Height + _pad;
        ClampScroll();
        Invalidate();
        if (raise) PageChosen?.Invoke(SelectedPage);
    }

    private void ClampScroll() => _scrollY = Math.Max(0, Math.Min(_scrollY, Math.Max(0, ContentHeight - Height)));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (h != _hover)
        {
            _hover = h;
            _tip.SetToolTip(this, _collapsed && h >= 0 ? _entries[h].Title : "");
            Invalidate();
        }
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        int h = HitTest(e.Location);
        if (h >= 0) Choose(h, raise: true);
        base.OnMouseDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        _scrollY -= Math.Sign(e.Delta) * Ui.S(60);
        ClampScroll();
        Invalidate();
        base.OnMouseWheel(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int dir = e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.Up ? -1 : 0;
        if (dir != 0)
        {
            for (int i = _selected + dir; i >= 0 && i < _entries.Count; i += dir)
                if (!_entries[i].Header) { Choose(i, raise: true); break; }
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Ui.K;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(0x12, 0x3b, 0x25), Color.FromArgb(0x2b, 0x72, 0x4a), 90f))
            g.FillRectangle(bg, ClientRectangle);

        using var iconFont = new Font("Segoe UI Symbol", 11f);
        using var headFont = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var white = new SolidBrush(Color.White);
        using var dim = new SolidBrush(Color.FromArgb(170, 225, 242, 230));
        using var dark = new SolidBrush(Ui.GreenDark);
        using var left = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        int y = _pad - _scrollY;
        for (int i = 0; i < _entries.Count; i++)
        {
            var en = _entries[i];
            int h = HeightOf(i);
            if (y + h >= 0 && y <= Height)
            {
                if (en.Header)
                {
                    if (_collapsed)
                    {
                        using var line = new Pen(Color.FromArgb(70, 255, 255, 255));
                        g.DrawLine(line, _pad + 12 * k, y + h / 2, Width - _pad - 12 * k, y + h / 2);
                    }
                    else g.DrawString(en.Title.ToUpperInvariant(), headFont, dim, new RectangleF(20 * k, y + 6 * k, Width - 30 * k, h - 6 * k), left);
                }
                else
                {
                    var row = new RectangleF(_pad, y + 2 * k, Width - _pad * 2, h - 4 * k);
                    bool sel = i == _selected;
                    if (sel)
                    {
                        using var path = Shapes.Round(row, 10 * k);
                        using var sb = new SolidBrush(Color.FromArgb(245, 255, 255, 255));
                        g.FillPath(sb, path);
                        using var accent = new SolidBrush(Color.FromArgb(0xd9, 0x8e, 0x04));
                        using var bar = Shapes.Round(new RectangleF(row.X + 4 * k, row.Y + 8 * k, 4 * k, row.Height - 16 * k), 2 * k);
                        g.FillPath(accent, bar);
                    }
                    else if (i == _hover)
                    {
                        using var path = Shapes.Round(row, 10 * k);
                        using var hb = new SolidBrush(Color.FromArgb(36, 255, 255, 255));
                        g.FillPath(hb, path);
                    }
                    float cd = Math.Min(26 * k, row.Height - 6 * k);
                    var circle = new RectangleF(_collapsed ? row.X + (row.Width - cd) / 2 : row.X + 12 * k, row.Y + (row.Height - cd) / 2, cd, cd);
                    using (var cb = new SolidBrush(sel ? Color.FromArgb(40, Ui.Green) : Color.FromArgb(34, 255, 255, 255)))
                        g.FillEllipse(cb, circle);
                    g.DrawString(en.Icon, iconFont, sel ? dark : white, circle, mid);
                    if (!_collapsed)
                        g.DrawString(en.Title, sel ? Ui.BoldFont : Font, sel ? dark : white,
                            new RectangleF(row.X + 48 * k, row.Y, row.Width - 54 * k, row.Height), left);
                }
            }
            y += h;
        }

        // slim scroll thumb, only when the menu is taller than the window
        if (ContentHeight > Height)
        {
            float track = Height - 8 * k, thumb = Math.Max(30 * k, track * Height / ContentHeight);
            float top = 4 * k + (track - thumb) * _scrollY / Math.Max(1, ContentHeight - Height);
            using var tp = Shapes.Round(new RectangleF(Width - 7 * k, top, 4 * k, thumb), 2 * k);
            using var tb = new SolidBrush(Color.FromArgb(120, 255, 255, 255));
            g.FillPath(tb, tp);
        }
    }
}
