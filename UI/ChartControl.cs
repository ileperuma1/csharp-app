using System.Drawing.Drawing2D;

namespace TeaEstate;

public enum ChartKind { Bar, Stacked, Line, HBar, Donut }

/// <summary>Dependency-free GDI+ charts (port of charts.py): grouped / stacked bars, filled line, horizontal bars.</summary>
public class ChartControl : Control
{
    public static readonly Color[] Palette =
    {
        ColorTranslator.FromHtml("#2f7d4f"), ColorTranslator.FromHtml("#d98e04"), ColorTranslator.FromHtml("#3b6ea5"),
        ColorTranslator.FromHtml("#b5483a"), ColorTranslator.FromHtml("#7a5aa6"), ColorTranslator.FromHtml("#2a9d8f"),
        ColorTranslator.FromHtml("#8d6e3f"), ColorTranslator.FromHtml("#c2578a"),
    };

    private ChartKind _kind = ChartKind.Bar;
    private string[] _labels = Array.Empty<string>();
    private List<(string Name, double[] Vals)> _series = new();
    private (string Label, double Value)[] _items = Array.Empty<(string, double)>();
    private Color[] _colors = Palette;
    private string _unit = "";
    private readonly List<(RectangleF Rect, string Text)> _hits = new();
    private readonly ToolTip _tip = new();
    private string _lastTip = "";
    private RectangleF _donutRect;
    private readonly List<(double From, double To, string Text)> _donutSegs = new();

    public ChartControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Size = new Size(620, 300);
        Font = Ui.SmallFont;
    }

    public void SetBar(string[] labels, IEnumerable<(string, double[])> series, bool stacked = false, Color[]? colors = null)
    {
        _kind = stacked ? ChartKind.Stacked : ChartKind.Bar;
        _labels = labels; _series = series.ToList(); _colors = colors ?? Palette;
        Invalidate();
    }

    public void SetLine(string[] labels, IEnumerable<(string, double[])> series, Color[]? colors = null)
    {
        _kind = ChartKind.Line;
        _labels = labels; _series = series.ToList(); _colors = colors ?? Palette;
        Invalidate();
    }

    public void SetHBar(IEnumerable<(string, double)> items, string unit = "")
    {
        _kind = ChartKind.HBar;
        _items = items.Where(i => i.Item2 > 0).ToArray();
        if (_items.Length == 0) _items = new[] { ("No data", 0.0) };
        _unit = unit; _colors = Palette;
        Invalidate();
    }

    public void SetDonut(IEnumerable<(string, double)> items, string unit = "")
    {
        _kind = ChartKind.Donut;
        _items = items.Where(i => i.Item2 > 0).ToArray();
        _unit = unit; _colors = Palette;
        Invalidate();
    }

    private static (double Max, double Step) NiceCeiling(double v)
    {
        if (v <= 0) return (1, 1);
        double raw = v / 5, mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), step = mag;
        foreach (var m in new[] { 1.0, 2.0, 2.5, 5.0, 10.0 })
            if (raw <= m * mag) { step = m * mag; break; }
        return (Math.Ceiling(v / step) * step, step);
    }

    private static string F(double v) => Math.Abs(v) >= 100 || v == Math.Round(v)
        ? v.ToString("N0", CultureInfo.InvariantCulture) : v.ToString("N1", CultureInfo.InvariantCulture);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);
        _hits.Clear();
        if (Width < 120 || Height < 100) return;
        switch (_kind)
        {
            case ChartKind.HBar: PaintHBar(g); break;
            case ChartKind.Donut: PaintDonut(g); break;
            case ChartKind.Line: PaintLine(g); break;
            default: PaintBars(g); break;
        }
    }

    private static float K => Ui.K;

    // margins are given at 100% screen scaling and multiplied here
    private (float L, float T, float W, float H) Plot(float left, float right = 12, float top = 14, float bottom = 52) =>
        (left * K, top * K, Width - (left + right) * K, Height - (top + bottom) * K);

    private void Axes(Graphics g, float left, float top, float pw, float ph, double ymax, double step)
    {
        using var grid = new Pen(Color.FromArgb(0xe2, 0xe6, 0xe1));
        using var txt = new SolidBrush(Color.FromArgb(0x55, 0x60, 0x58));
        using var sf = new StringFormat { Alignment = StringAlignment.Far };
        for (double t = 0; t <= ymax + 1e-9; t += step)
        {
            float y = top + ph - (float)(t / ymax) * ph;
            g.DrawLine(grid, left, y, left + pw, y);
            g.DrawString(F(t), Font, txt, left - 6 * K, y - Font.GetHeight(g) / 2f, sf);
        }
        using var axis = new Pen(Color.FromArgb(0x55, 0x60, 0x58));
        g.DrawLine(axis, left, top + ph, left + pw, top + ph);
    }

    private void XLabels(Graphics g, float left, float top, float pw, float ph, int n)
    {
        using var txt = new SolidBrush(Color.FromArgb(0x55, 0x60, 0x58));
        using var sf = new StringFormat { Alignment = StringAlignment.Center };
        float gw = pw / Math.Max(n, 1);
        for (int i = 0; i < n; i++)
            if (n <= 31 || i % 2 == 0)
                g.DrawString(_labels[i], Font, txt, left + gw * (i + 0.5f), top + ph + 4 * K, sf);
    }

    private void Legend(Graphics g, float left)
    {
        float x = left;
        using var txt = new SolidBrush(Color.FromArgb(0x33, 0x3b, 0x35));
        for (int j = 0; j < _series.Count; j++)
        {
            using var b = new SolidBrush(_colors[j % _colors.Length]);
            float fh = Font.GetHeight(g);
            g.FillRectangle(b, x, Height - 8 * K - fh / 2 - 5 * K, 10 * K, 10 * K);
            g.DrawString(_series[j].Name, Font, txt, x + 14 * K, Height - 8 * K - fh);
            x += 30 * K + g.MeasureString(_series[j].Name, Font).Width;
        }
    }

    private void PaintBars(Graphics g)
    {
        var (left, top, pw, ph) = Plot(52);
        int n = _labels.Length;
        bool stacked = _kind == ChartKind.Stacked;
        double peak = n == 0 || _series.Count == 0 ? 0
            : stacked ? Enumerable.Range(0, n).Max(i => _series.Sum(s => s.Vals[i]))
                      : _series.Max(s => s.Vals.DefaultIfEmpty(0).Max());
        var (ymax, step) = NiceCeiling(peak);
        Axes(g, left, top, pw, ph, ymax, step);
        XLabels(g, left, top, pw, ph, n);
        float gw = pw / Math.Max(n, 1);
        int k = stacked ? 1 : Math.Max(_series.Count, 1);
        float bw = Math.Max(2f, Math.Min(26f * K, gw * 0.78f / k));
        for (int i = 0; i < n; i++)
        {
            float cx = left + gw * (i + 0.5f);
            double basev = 0;
            for (int j = 0; j < _series.Count; j++)
            {
                double v = _series[j].Vals[i];
                float h = ymax > 0 ? (float)(v / ymax) * ph : 0;
                float x, y;
                if (stacked) { x = cx - bw / 2; y = top + ph - (float)((basev + v) / ymax) * ph; basev += v; }
                else { x = cx - k * bw / 2 + j * bw; y = top + ph - h; }
                if (v == 0) continue;
                using var b = new SolidBrush(_colors[j % _colors.Length]);
                g.FillRectangle(b, x, y, bw, h);
                _hits.Add((new RectangleF(x, y, bw, h), $"{_series[j].Name} - {_labels[i]}: {F(v)}"));
            }
        }
        Legend(g, left);
    }

    private void PaintLine(Graphics g)
    {
        var (left, top, pw, ph) = Plot(58, 14);
        int n = _labels.Length;
        double peak = _series.Count == 0 ? 0 : _series.Max(s => s.Vals.DefaultIfEmpty(0).Max());
        var (ymax, step) = NiceCeiling(peak);
        Axes(g, left, top, pw, ph, ymax, step);
        XLabels(g, left, top, pw, ph, n);
        float gw = pw / Math.Max(n, 1);
        for (int j = 0; j < _series.Count; j++)
        {
            var col = _colors[j % _colors.Length];
            var pts = _series[j].Vals.Select((v, i) => new PointF(left + gw * (i + 0.5f), top + ph - (float)(v / ymax) * ph)).ToArray();
            if (pts.Length == 0) continue;
            if (pts.Length > 1)
            {
                var poly = new List<PointF> { new(pts[0].X, top + ph) };
                poly.AddRange(pts);
                poly.Add(new PointF(pts[^1].X, top + ph));
                using var fill = new SolidBrush(Color.FromArgb(40, col));
                g.FillPolygon(fill, poly.ToArray());
                using var pen = new Pen(col, 2.6f * K) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, pts);
            }
            using var dot = new SolidBrush(col);
            for (int i = 0; i < pts.Length; i++)
            {
                g.FillEllipse(dot, pts[i].X - 2.6f * K, pts[i].Y - 2.6f * K, 5.2f * K, 5.2f * K);
                _hits.Add((new RectangleF(pts[i].X - 5 * K, pts[i].Y - 5 * K, 10 * K, 10 * K), $"{_series[j].Name} - {_labels[i]}: {F(_series[j].Vals[i])}"));
            }
        }
        Legend(g, left);
    }

    private void PaintHBar(Graphics g)
    {
        float left = Math.Min(196f * K, Width * 0.40f), right = 74 * K, top = 10 * K, bottom = 10 * K;
        int maxChars = Math.Max(8, (int)(left / (6.4f * K)));
        float ph = Height - top - bottom;
        double peak = _items.Max(i => i.Value);
        if (peak <= 0) peak = 1;
        float rowh = ph / _items.Length;
        float bh = Math.Max(6f, Math.Min(26f * K, rowh * 0.62f));
        using var txt = new SolidBrush(Color.FromArgb(0x33, 0x3b, 0x35));
        using var bold = new Font(Font.FontFamily, 9f, FontStyle.Bold);
        using var far = new StringFormat { Alignment = StringAlignment.Far };
        for (int i = 0; i < _items.Length; i++)
        {
            float cy = top + rowh * (i + 0.5f);
            float w = Math.Max(1f, (float)(_items[i].Value / peak) * (Width - left - right));
            string lab = _items[i].Label.Length > maxChars ? _items[i].Label[..maxChars] + "\u2026" : _items[i].Label;
            float lh = Font.GetHeight(g) / 2f;
            g.DrawString(lab, Font, txt, left - 8 * K, cy - lh, far);
            using var b = new SolidBrush(_colors[i % _colors.Length]);
            g.FillRectangle(b, left, cy - bh / 2, w, bh);
            g.DrawString(F(_items[i].Value), bold, txt, left + w + 6 * K, cy - bold.GetHeight(g) / 2f);
            _hits.Add((new RectangleF(left, cy - bh / 2, w, bh), $"{_items[i].Label}: {F(_items[i].Value)}{_unit}"));
        }
    }

    private void PaintDonut(Graphics g)
    {
        _donutSegs.Clear();
        double total = _items.Sum(i => i.Value);
        float size = Math.Min(Height - 24 * K, Width * 0.46f);
        var rect = new RectangleF(14 * K, (Height - size) / 2, size, size);
        _donutRect = rect;
        using var white = new Pen(Color.White, 2f * K);
        using var txt = new SolidBrush(Color.FromArgb(0x33, 0x3b, 0x35));
        using var muted = new SolidBrush(Color.FromArgb(0x7a, 0x84, 0x7c));
        using var bold = new Font(Font.FontFamily, 9f, FontStyle.Bold);

        if (total <= 0)
        {
            using var empty = new SolidBrush(Color.FromArgb(0xe6, 0xea, 0xe5));
            g.FillEllipse(empty, rect);
        }
        else
        {
            float start = -90f;
            double cum = 0;
            for (int i = 0; i < _items.Length; i++)
            {
                float sweep = (float)(_items[i].Value / total * 360.0);
                using var b = new SolidBrush(_colors[i % _colors.Length]);
                g.FillPie(b, rect.X, rect.Y, rect.Width, rect.Height, start, sweep);
                g.DrawPie(white, rect.X, rect.Y, rect.Width, rect.Height, start, sweep);
                _donutSegs.Add((cum, cum + _items[i].Value / total * 360.0, $"{_items[i].Label}: {F(_items[i].Value)}{_unit}  ({_items[i].Value / total * 100:0.#}%)"));
                cum += _items[i].Value / total * 360.0;
                start += sweep;
            }
        }
        float hole = size * 0.58f;
        using (var holeBrush = new SolidBrush(BackColor))
            g.FillEllipse(holeBrush, rect.X + (size - hole) / 2, rect.Y + (size - hole) / 2, hole, hole);

        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var big = new Font(Font.FontFamily, 12f, FontStyle.Bold);
        g.DrawString(total <= 0 ? "No data" : F(total), big, txt, new RectangleF(rect.X, rect.Y, size, size - 14 * K), center);
        if (total > 0) g.DrawString(_unit.Trim(), Font, muted, new RectangleF(rect.X, rect.Y + 14 * K, size, size), center);

        // legend on the right
        float nameH = Font.GetHeight(g), valH = bold.GetHeight(g);
        float lx = rect.Right + 22 * K, rowH = nameH + valH + 4 * K, gapY = 6 * K;
        float ly = Math.Max(8 * K, (Height - (rowH + gapY) * Math.Min(_items.Length, 9)) / 2);
        for (int i = 0; i < _items.Length && i < 9; i++)
        {
            using var b = new SolidBrush(_colors[i % _colors.Length]);
            g.FillEllipse(b, lx, ly + 5 * K, 11 * K, 11 * K);
            int maxName = Math.Max(10, (int)((Width - lx - 24 * K) / (6.2f * K)));
            string name = _items[i].Label.Length > maxName ? _items[i].Label[..maxName] + "…" : _items[i].Label;
            g.DrawString(name, Font, txt, lx + 17 * K, ly + 1 * K);
            string val = F(_items[i].Value) + (total > 0 ? $"  ({_items[i].Value / total * 100:0}%)" : "");
            g.DrawString(val, bold, muted, lx + 17 * K, ly + nameH + 1 * K);
            ly += rowH + gapY;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string text = "";
        if (_kind == ChartKind.Donut && _donutSegs.Count > 0)
        {
            double cx = _donutRect.X + _donutRect.Width / 2, cy = _donutRect.Y + _donutRect.Height / 2;
            double dx = e.X - cx, dy = e.Y - cy, dist = Math.Sqrt(dx * dx + dy * dy), r = _donutRect.Width / 2;
            if (dist <= r && dist >= r * 0.58)
            {
                double ang = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
                foreach (var (lo, hi, t) in _donutSegs)
                    if (ang >= lo && ang < hi) { text = t; break; }
            }
        }
        else
            foreach (var (rect, t) in _hits)
                if (rect.Contains(e.Location)) { text = t; break; }
        if (text != _lastTip)
        {
            _lastTip = text;
            _tip.SetToolTip(this, text);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
