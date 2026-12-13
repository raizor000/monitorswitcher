using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace MonitorSwitcher;

internal static class Theme
{
    public static bool Dark { get; private set; } = true;

    public static Color Bg, Sidebar, Card, Input, Border, Text, Muted, Accent, AccentHover,
        AccentPressed, Danger, Success, Hover, Selected, Track;

    private static readonly Dictionary<(float, FontStyle), Font> Fonts = new();
    private static string? _family;

    static Theme() => Set(true);

    public static void Set(bool dark)
    {
        Dark = dark;
        if (dark)
        {
            Bg = Color.FromArgb(16, 17, 21);
            Sidebar = Color.FromArgb(22, 23, 28);
            Card = Color.FromArgb(28, 30, 37);
            Input = Color.FromArgb(21, 22, 27);
            Border = Color.FromArgb(45, 48, 59);
            Text = Color.FromArgb(236, 238, 244);
            Muted = Color.FromArgb(138, 145, 161);
            Accent = Color.FromArgb(91, 127, 255);
            AccentHover = Color.FromArgb(118, 150, 255);
            AccentPressed = Color.FromArgb(70, 104, 232);
            Danger = Color.FromArgb(242, 105, 105);
            Success = Color.FromArgb(62, 207, 142);
            Hover = Color.FromArgb(38, 41, 51);
            Selected = Color.FromArgb(37, 45, 76);
            Track = Color.FromArgb(62, 66, 80);
        }
        else
        {
            Bg = Color.FromArgb(240, 242, 247);
            Sidebar = Color.FromArgb(250, 251, 253);
            Card = Color.White;
            Input = Color.FromArgb(244, 246, 250);
            Border = Color.FromArgb(222, 226, 235);
            Text = Color.FromArgb(24, 27, 34);
            Muted = Color.FromArgb(108, 115, 130);
            Accent = Color.FromArgb(59, 102, 245);
            AccentHover = Color.FromArgb(85, 125, 250);
            AccentPressed = Color.FromArgb(44, 84, 215);
            Danger = Color.FromArgb(214, 69, 69);
            Success = Color.FromArgb(30, 160, 100);
            Hover = Color.FromArgb(236, 239, 246);
            Selected = Color.FromArgb(225, 234, 255);
            Track = Color.FromArgb(200, 205, 216);
        }
    }

    public static Font UiFont(float size = 9.5f, FontStyle style = FontStyle.Regular)
    {
        _family ??= ResolveFamily();
        if (!Fonts.TryGetValue((size, style), out var font))
        {
            font = new Font(_family, size, style, GraphicsUnit.Point);
            Fonts[(size, style)] = font;
        }
        return font;
    }

    private static string ResolveFamily()
    {
        using var fc = new InstalledFontCollection();
        return fc.Families.Any(f => f.Name == "Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
    }

    public static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }
}

internal static class Gfx
{
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            p.AddRectangle(r);
            return p;
        }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static void Fill(Graphics g, Color c, RectangleF r, float radius)
    {
        using var path = Round(r, radius);
        using var brush = new SolidBrush(c);
        g.FillPath(brush, path);
    }

    public static void Stroke(Graphics g, Color c, RectangleF r, float radius, float width = 1f)
    {
        using var path = Round(r, radius);
        using var pen = new Pen(c, width);
        g.DrawPath(pen, path);
    }

    public static float Dpi(Control c) => c.DeviceDpi / 96f;
}

internal static class Native
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    private static void SetAttr(IntPtr h, int attr, int value) =>
        DwmSetWindowAttribute(h, attr, ref value, sizeof(int));

    public static void StyleWindow(IntPtr h, bool dark, Color caption, Color text)
    {
        try
        {
            SetAttr(h, 20, dark ? 1 : 0);
            SetAttr(h, 33, 2);
            SetAttr(h, 34, ColorRef(caption));
            SetAttr(h, 35, ColorRef(caption));
            SetAttr(h, 36, ColorRef(text));
        }
        catch {  }
    }

    public static void ThemeControl(Control c, bool dark, bool combo)
    {
        try
        {
            string name = combo
                ? (dark ? "DarkMode_CFD" : "CFD")
                : (dark ? "DarkMode_Explorer" : "Explorer");
            SetWindowTheme(c.Handle, name, null);
        }
        catch { }
    }
}

internal class CardPanel : Panel
{
    public int Radius { get; set; } = 14;
    public bool DrawBorder { get; set; } = true;
    public bool Highlight { get; set; }

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Radius <= 0)
        {
            g.Clear(BackColor);
            return;
        }
        Gfx.Smooth(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Gfx.Fill(g, BackColor, rect, Radius);
        if (DrawBorder || Highlight)
            Gfx.Stroke(g, Highlight ? Theme.Accent : Theme.Border, rect, Radius);
    }
}

internal enum BtnStyle { Primary, Secondary, Danger }

internal sealed class ModernButton : Button
{
    private bool _hover, _down;
    public BtnStyle Kind { get; set; } = BtnStyle.Secondary;

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Font = Theme.UiFont(9.5f);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Smooth(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        float s = Gfx.Dpi(this);

        Color fill, border, fg;
        switch (Kind)
        {
            case BtnStyle.Primary:
                fill = !Enabled ? Theme.Track : _down ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
                border = fill;
                fg = Color.White;
                break;
            case BtnStyle.Danger:
                fill = Color.FromArgb(_down ? 70 : _hover ? 45 : 0, Theme.Danger);
                border = Color.FromArgb(120, Theme.Danger);
                fg = Theme.Danger;
                break;
            default:
                fill = _down ? Theme.Selected : _hover ? Theme.Hover : Theme.Input;
                border = Theme.Border;
                fg = Theme.Text;
                break;
        }
        if (!Enabled) fg = Theme.Muted;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Gfx.Fill(g, fill, rect, 9 * s);
        if (Kind != BtnStyle.Primary) Gfx.Stroke(g, border, rect, 9 * s);

        var font = Kind == BtnStyle.Primary ? Theme.UiFont(9.5f, FontStyle.Bold) : Font;
        TextRenderer.DrawText(g, Text, font, ClientRectangle, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

internal sealed class ToggleSwitch : CheckBox
{
    private float _pos;
    private bool _ready;
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = true;
        Cursor = Cursors.Hand;
        Font = Theme.UiFont(9.5f);
        _anim.Tick += (_, _) =>
        {
            float target = Checked ? 1f : 0f;
            _pos += Math.Sign(target - _pos) * 0.2f;
            if (Math.Abs(target - _pos) < 0.2f)
            {
                _pos = target;
                _anim.Stop();
            }
            Invalidate();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _ready = true;
        _pos = Checked ? 1f : 0f;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (_ready) _anim.Start();
        else _pos = Checked ? 1f : 0f;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        float s = Gfx.Dpi(this);
        var ts = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        return new Size((int)(38 * s + 12 * s + ts.Width + 6), (int)(32 * s));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Smooth(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        float s = Gfx.Dpi(this);

        float tw = 38 * s, th = 22 * s;
        var track = new RectangleF(1, (Height - th) / 2f, tw, th);
        Gfx.Fill(g, Theme.Lerp(Theme.Track, Theme.Accent, _pos), track, th / 2f);

        float d = th - 6 * s;
        float x = track.X + 3 * s + (tw - d - 6 * s) * _pos;
        using (var thumb = new SolidBrush(Color.White))
            g.FillEllipse(thumb, x, track.Y + 3 * s, d, d);

        int textX = (int)(tw + 12 * s);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 0, Math.Max(0, Width - textX), Height),
            Enabled ? Theme.Text : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _anim.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class Stepper : Control
{
    private int _value;
    private int _hot;

    public int Minimum { get; set; }
    public int Maximum { get; set; } = 100;
    public int Increment { get; set; } = 1;
    public string Suffix { get; set; } = "";
    public event EventHandler? ValueChanged;

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Stepper()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = Theme.UiFont(9.5f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hot = e.X < Height ? -1 : e.X > Width - Height ? 1 : 0;
        if (hot != _hot) { _hot = hot; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hot = 0; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (e.X < Height) Value -= Increment;
            else if (e.X > Width - Height) Value += Increment;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Value += e.Delta > 0 ? Increment : -Increment;
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Smooth(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        float s = Gfx.Dpi(this);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Gfx.Fill(g, Theme.Input, rect, 8 * s);
        Gfx.Stroke(g, Theme.Border, rect, 8 * s);

        float z = Height - 6 * s;
        var left = new RectangleF(3 * s, 3 * s, z, z);
        var right = new RectangleF(Width - 3 * s - z, 3 * s, z, z);
        if (_hot == -1) Gfx.Fill(g, Theme.Hover, left, 6 * s);
        if (_hot == 1) Gfx.Fill(g, Theme.Hover, right, 6 * s);

        using var pen = new Pen(Theme.Text, 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float len = 4.5f * s;
        float lcx = left.X + left.Width / 2, lcy = left.Y + left.Height / 2;
        float rcx = right.X + right.Width / 2, rcy = right.Y + right.Height / 2;
        g.DrawLine(pen, lcx - len, lcy, lcx + len, lcy);
        g.DrawLine(pen, rcx - len, rcy, rcx + len, rcy);
        g.DrawLine(pen, rcx, rcy - len, rcx, rcy + len);

        TextRenderer.DrawText(g, $"{Value}{Suffix}", Font,
            new Rectangle(Height, 0, Math.Max(0, Width - 2 * Height), Height), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class PresetListBox : ListBox
{
    private int _hover = -1;
    public Func<DisplayPreset?, bool>? IsActive { get; set; }

    public PresetListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        DoubleBuffered = true;
        Font = Theme.UiFont(10f);
        ItemHeight = (int)(54 * DeviceDpi / 96f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = IndexFromPoint(e.Location);
        if (i != _hover) { _hover = i; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var g = e.Graphics;
        using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, e.Bounds);
        if (e.Index < 0 || e.Index >= Items.Count) return;

        Gfx.Smooth(g);
        float s = Gfx.Dpi(this);
        var r = new RectangleF(e.Bounds.X + 4 * s, e.Bounds.Y + 3 * s, e.Bounds.Width - 8 * s, e.Bounds.Height - 6 * s);
        bool sel = (e.State & DrawItemState.Selected) != 0;

        if (sel)
        {
            Gfx.Fill(g, Theme.Selected, r, 10 * s);
            Gfx.Fill(g, Theme.Accent, new RectangleF(r.X + 1.5f * s, r.Y + 11 * s, 3 * s, r.Height - 22 * s), 1.5f * s);
        }
        else if (e.Index == _hover)
        {
            Gfx.Fill(g, Theme.Hover, r, 10 * s);
        }

        var preset = Items[e.Index] as DisplayPreset;
        string name = preset?.Name ?? Items[e.Index]?.ToString() ?? "";
        string hotkey = preset?.HotkeyText ?? "";
        bool active = IsActive?.Invoke(preset) ?? false;

        float dot = 8 * s;
        using (var b = new SolidBrush(active ? Theme.Success : Theme.Track))
            g.FillEllipse(b, r.X + 18 * s, r.Y + (r.Height - dot) / 2f, dot, dot);

        float textLeft = r.X + 18 * s + dot + 12 * s;
        float textRight = r.Right - 12 * s;

        if (!string.IsNullOrEmpty(hotkey))
        {
            var pf = Theme.UiFont(8.5f);
            var ts = TextRenderer.MeasureText(hotkey, pf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            float pw = ts.Width + 16 * s, ph = 22 * s;
            var pill = new RectangleF(r.Right - pw - 12 * s, r.Y + (r.Height - ph) / 2f, pw, ph);
            Gfx.Fill(g, Theme.Bg, pill, ph / 2f);
            Gfx.Stroke(g, Theme.Border, pill, ph / 2f);
            TextRenderer.DrawText(g, hotkey, pf, Rectangle.Round(pill), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            textRight = pill.X - 8 * s;
        }

        var nameRect = new Rectangle((int)textLeft, (int)r.Y, Math.Max(0, (int)(textRight - textLeft)), (int)r.Height);
        TextRenderer.DrawText(g, name, Font, nameRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

internal sealed class MonitorListView : ListView
{
    private static readonly float[] Weights = { 0.06f, 0.32f, 0.14f, 0.22f, 0.14f, 0.12f };

    public MonitorListView()
    {
        View = View.Details;
        OwnerDraw = true;
        FullRowSelect = true;
        BorderStyle = BorderStyle.None;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        MultiSelect = false;
        HideSelection = true;
        DoubleBuffered = true;
        Font = Theme.UiFont(9.5f);
        SmallImageList = new ImageList { ImageSize = new Size(1, (int)(38 * DeviceDpi / 96f)) };
    }

    public void FitColumns()
    {
        if (Columns.Count != Weights.Length || ClientSize.Width <= 0) return;
        int w = ClientSize.Width;
        for (int i = 0; i < Weights.Length; i++)
            Columns[i].Width = (int)(w * Weights[i]);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitColumns();
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        using (var bg = new SolidBrush(Theme.Card)) g.FillRectangle(bg, e.Bounds);
        using (var pen = new Pen(Theme.Border))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height - 1);
        TextRenderer.DrawText(g, e.Header?.Text ?? "", Theme.UiFont(8.5f, FontStyle.Bold), rect, Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        e.DrawDefault = false;
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Smooth(g);
        using (var bg = new SolidBrush(Theme.Card)) g.FillRectangle(bg, e.Bounds);
        using (var pen = new Pen(Color.FromArgb(80, Theme.Border)))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        bool active = false, primary = false;
        if (e.Item?.Tag is ValueTuple<bool, bool> t) (active, primary) = t;

        string text = e.SubItem?.Text ?? "";
        var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height - 1);
        Color fg = active ? Theme.Text : Theme.Muted;
        var font = Font;
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                      TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        float s = Gfx.Dpi(this);

        switch (e.ColumnIndex)
        {
            case 0:
                fg = Theme.Muted;
                break;

            case 2:
            {
                float d = 8 * s;
                using (var b = new SolidBrush(active ? Theme.Success : Theme.Track))
                    g.FillEllipse(b, rect.X, rect.Y + (rect.Height - d) / 2f, d, d);
                rect.X += (int)(d + 8 * s);
                rect.Width = Math.Max(0, rect.Width - (int)(d + 8 * s));
                fg = active ? Theme.Success : Theme.Muted;
                break;
            }

            case 5:
                if (primary)
                {
                    var bf = Theme.UiFont(8.5f, FontStyle.Bold);
                    var ts = TextRenderer.MeasureText(text, bf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                    float pw = ts.Width + 16 * s, ph = 22 * s;
                    var pill = new RectangleF(rect.X, rect.Y + (rect.Height - ph) / 2f, pw, ph);
                    Gfx.Fill(g, Color.FromArgb(48, Theme.Accent), pill, ph / 2f);
                    TextRenderer.DrawText(g, text, bf, Rectangle.Round(pill), Theme.Accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    return;
                }
                fg = Theme.Muted;
                break;
        }

        TextRenderer.DrawText(g, text, font, rect, fg, flags);
    }
}

internal sealed class LayoutPreview : Control
{
    private IList<PresetMonitorConfig>? _monitors;
    private PresetMonitorConfig? _dragging;
    private Point _dragMouseStart;
    private int _dragMonStartX;
    private int _dragMonStartY;
    private float _dragScale = 1f;
    private readonly List<(PresetMonitorConfig Mon, RectangleF Rect)> _hitRects = new();
    private float _lastScale = 1f;

    public event EventHandler? LayoutChanged;

    public LayoutPreview()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetMonitors(IList<PresetMonitorConfig>? monitors)
    {
        _monitors = monitors;
        _dragging = null;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _monitors == null) return;

        for (int i = _hitRects.Count - 1; i >= 0; i--)
        {
            if (_hitRects[i].Rect.Contains(e.Location))
            {
                _dragging = _hitRects[i].Mon;
                _dragMouseStart = e.Location;
                _dragMonStartX = _dragging.PosX;
                _dragMonStartY = _dragging.PosY;
                _dragScale = Math.Max(0.01f, _lastScale);
                Capture = true;
                Cursor = Cursors.SizeAll;
                break;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging != null && _monitors != null)
        {
            int newX = _dragMonStartX + (int)Math.Round((e.X - _dragMouseStart.X) / _dragScale);
            int newY = _dragMonStartY + (int)Math.Round((e.Y - _dragMouseStart.Y) / _dragScale);

            const int snap = 45;
            foreach (var other in _monitors)
            {
                if (other == _dragging || !other.Enabled) continue;

                if (Math.Abs(newX - (other.PosX + (int)other.Width)) < snap) newX = other.PosX + (int)other.Width;
                else if (Math.Abs((newX + (int)_dragging.Width) - other.PosX) < snap) newX = other.PosX - (int)_dragging.Width;
                else if (Math.Abs(newX - other.PosX) < snap) newX = other.PosX;

                if (Math.Abs(newY - (other.PosY + (int)other.Height)) < snap) newY = other.PosY + (int)other.Height;
                else if (Math.Abs((newY + (int)_dragging.Height) - other.PosY) < snap) newY = other.PosY - (int)_dragging.Height;
                else if (Math.Abs(newY - other.PosY) < snap) newY = other.PosY;
            }

            if (_dragging.PosX != newX || _dragging.PosY != newY)
            {
                _dragging.PosX = newX;
                _dragging.PosY = newY;
                Invalidate();
            }
            return;
        }

        bool over = false;
        for (int i = _hitRects.Count - 1; i >= 0; i--)
        {
            if (_hitRects[i].Rect.Contains(e.Location))
            {
                over = true;
                break;
            }
        }
        Cursor = over ? Cursors.SizeAll : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging != null)
        {
            _dragging = null;
            Capture = false;
            Cursor = Cursors.Default;
            Invalidate();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Smooth(g);
        float s = Gfx.Dpi(this);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Gfx.Fill(g, Theme.Input, box, 10 * s);
        Gfx.Stroke(g, Theme.Border, box, 10 * s);

        _hitRects.Clear();
        if (_monitors == null) return;

        var shown = new List<(int Index, PresetMonitorConfig Mon)>();
        for (int i = 0; i < _monitors.Count; i++)
        {
            var m = _monitors[i];
            if (m.Enabled && m.Width > 0 && m.Height > 0) shown.Add((i, m));
        }
        if (shown.Count == 0) return;

        float minX = shown.Min(t => (float)t.Mon.PosX);
        float minY = shown.Min(t => (float)t.Mon.PosY);
        float maxX = shown.Max(t => (float)t.Mon.PosX + t.Mon.Width);
        float maxY = shown.Max(t => (float)t.Mon.PosY + t.Mon.Height);
        float totalW = Math.Max(1f, maxX - minX);
        float totalH = Math.Max(1f, maxY - minY);

        float pad = 22 * s;
        float scale = Math.Min((Width - 2 * pad) / totalW, (Height - 2 * pad) / totalH);
        if (scale <= 0) return;
        _lastScale = scale;

        float ox = (Width - totalW * scale) / 2f - minX * scale;
        float oy = (Height - totalH * scale) / 2f - minY * scale;

        foreach (var (idx, mon) in shown)
        {
            var r = new RectangleF(ox + mon.PosX * scale, oy + mon.PosY * scale, mon.Width * scale, mon.Height * scale);
            r.Inflate(-2 * s, -2 * s);
            if (r.Width < 4 || r.Height < 4) continue;
            _hitRects.Add((mon, r));

            float radius = Math.Min(8 * s, Math.Min(r.Width, r.Height) / 4f);
            if (mon.IsPrimary)
            {
                Gfx.Fill(g, Color.FromArgb(70, Theme.Accent), r, radius);
                Gfx.Stroke(g, Theme.Accent, r, radius, 2f * s);
            }
            else
            {
                Gfx.Fill(g, Theme.Card, r, radius);
                Gfx.Stroke(g, Theme.Muted, r, radius, 1.2f * s);
            }

            bool tall = r.Height > 52 * s;
            var numRect = new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)(r.Height - (tall ? 14 * s : 0)));
            TextRenderer.DrawText(g, (idx + 1).ToString(), Theme.UiFont(tall ? 15f : 10f, FontStyle.Bold), numRect,
                mon.IsPrimary ? Theme.Accent : Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (tall && r.Width > 70 * s)
            {
                var resRect = new Rectangle((int)r.X, (int)(r.Bottom - 26 * s), (int)r.Width, (int)(20 * s));
                TextRenderer.DrawText(g, $"{mon.Width}×{mon.Height}", Theme.UiFont(8f), resRect, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}

internal sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
{
    public ModernMenuRenderer() : base(new ModernColorTable()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Muted;
        base.OnRenderArrow(e);
    }

    private sealed class ModernColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.Hover;
        public override Color MenuItemSelected => Theme.Hover;
        public override Color MenuItemSelectedGradientBegin => Theme.Hover;
        public override Color MenuItemSelectedGradientEnd => Theme.Hover;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Border;
        public override Color CheckBackground => Theme.Selected;
        public override Color CheckSelectedBackground => Theme.Selected;
        public override Color CheckPressedBackground => Theme.Selected;
    }
}

internal sealed class ModernComboBox : ComboBox
{
    private const int WM_PAINT = 0x000F;

    public ModernComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 24;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        Color bg = selected ? Theme.Selected : Theme.Card;
        Color fg = Theme.Text;

        using (var br = new SolidBrush(bg))
            e.Graphics.FillRectangle(br, e.Bounds);

        string text = GetItemText(Items[e.Index]) ?? "";
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, text, Font, textRect, fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_PAINT)
        {
            using var g = Graphics.FromHwnd(Handle);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using var bgBrush = new SolidBrush(BackColor);
            g.FillRectangle(bgBrush, ClientRectangle);

            string text = SelectedIndex >= 0 ? (GetItemText(Items[SelectedIndex]) ?? "") : "";
            var textRect = new Rectangle(4, 0, Math.Max(0, Width - 24), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int cx = Width - 12;
            int cy = Height / 2 - 2;
            using var pen = new Pen(Theme.Muted, 1.6f)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round
            };
            g.DrawLines(pen, [new Point(cx - 4, cy), new Point(cx, cy + 4), new Point(cx + 4, cy)]);
        }
    }
}
