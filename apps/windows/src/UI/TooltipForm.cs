namespace Talkeo.Windows.UI;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

public sealed class TooltipForm : Form
{
    private const int WS_EX_TOOLWINDOW = 0x0080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    // Collapsed trigger button
    private const int CSz = 44;

    // Expanded panel
    private const int W      = 280;
    private const int PadY   = 8;
    private const int RowH   = 62;
    private const int IconSz = 28;
    private const int IconX0 = 12;
    private const int TextX0 = IconX0 + IconSz + 11;
    private const int Radius = 10;
    private static readonly int H = PadY * 2 + RowH * 4;

    // TransparencyKey — unique near-black used as "window background = transparent".
    // Must not appear anywhere in actual painted content.
    private static readonly Color KeyColor = Color.FromArgb(1, 1, 1);

    // Apple dark-mode palette
    private static readonly Color BgColor   = Color.FromArgb(28,  28,  30);
    private static readonly Color RowHover  = Color.FromArgb(48,  48,  52);
    private static readonly Color IconBg    = Color.FromArgb(58,  58,  62);
    private static readonly Color FgPrimary = Color.FromArgb(242, 242, 247);
    private static readonly Color FgSub     = Color.FromArgb(142, 142, 147);
    private static readonly Color SepColor  = Color.FromArgb(50,  50,  54);
    private static readonly Color IconClr   = Color.FromArgb(210, 210, 215);

    // Menu rows: (title, subtitle, icon-painter)
    private static readonly (string Title, string Sub, Action<Graphics, Rectangle> Icon)[] Menu =
    {
        ("Capture text",      "OCR on a screen region",   DrawIconCapture),
        ("Switch language",   "Auto ES ⇄ EN",             DrawIconLanguage),
        ("Improve copy",      "Polish the selected text",  DrawIconImprove),
        ("Open TalkeoSelect", "Settings & history",        DrawIconLogo),
    };

    private Image? _logo;
    private bool   _expanded;
    private string _text    = "";
    private Point  _cursor;
    private int    _hovered = -1;

    public bool IsTooltipVisible => Visible;

    public bool ContainsScreenPoint(Point pt)
    {
        if (!Visible) return false;
        int lx = pt.X - Left, ly = pt.Y - Top;
        if (!_expanded)
        {
            // Circle hit-test for the collapsed button
            float cx = CSz / 2f, cy = CSz / 2f, r = CSz / 2f;
            return (lx - cx) * (lx - cx) + (ly - cy) * (ly - cy) <= r * r;
        }
        return lx >= 0 && lx < W && ly >= 0 && ly < H;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE; return cp; }
    }

    public TooltipForm()
    {
        FormBorderStyle  = FormBorderStyle.None;
        ShowInTaskbar    = false;
        TopMost          = true;
        BackColor        = KeyColor;      // transparent window background
        TransparencyKey  = KeyColor;      // OS makes KeyColor pixels see-through
        DoubleBuffered   = true;
        AutoScaleMode    = AutoScaleMode.None;
        Size             = new Size(CSz, CSz);
        Location         = new Point(-32000, -32000);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "icon.png");
        if (File.Exists(iconPath))
            _logo = Image.FromFile(iconPath);
    }

    // ── Public API ────────────────────────────────────────────────────────

    public void ShowCollapsed(string text, Point cursor)
    {
        _text = text; _cursor = cursor; _expanded = false; _hovered = -1;
        Size = new Size(CSz, CSz);
        var (x, y) = Clamp(cursor.X + 14, cursor.Y + 14, CSz, CSz, cursor);
        Location = new Point(x, y);
        if (!Visible) Show();
        Invalidate();
    }

    public void HideTooltip()
    {
        Hide(); _expanded = false; _hovered = -1;
    }

    // ── Internal ──────────────────────────────────────────────────────────

    private void Expand()
    {
        _expanded = true; _hovered = -1;
        Size = new Size(W, H);
        var (x, y) = Clamp(_cursor.X + 14, _cursor.Y + 14, W, H, _cursor);
        Location = new Point(x, y);
        Invalidate();
    }

    private static (int x, int y) Clamp(int x, int y, int w, int h, Point c)
    {
        var a = Screen.FromPoint(c).WorkingArea;
        if (x + w > a.Right)  x = c.X - w - 14;
        if (y + h > a.Bottom) y = c.Y - h - 14;
        if (x < a.Left) x = a.Left + 4;
        if (y < a.Top)  y = a.Top  + 4;
        return (x, y);
    }

    // ── Painting ──────────────────────────────────────────────────────────

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode      = SmoothingMode.AntiAlias;
        g.InterpolationMode  = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode    = PixelOffsetMode.HighQuality;
        g.TextRenderingHint  = TextRenderingHint.ClearTypeGridFit;

        // Fill window with key color first so any undrawn pixel is transparent
        g.Clear(KeyColor);

        if (_expanded) PaintExpanded(g);
        else           PaintCollapsed(g);
    }

    private void PaintCollapsed(Graphics g)
    {
        // Anti-aliased circle background painted by GDI+ — smooth edges, no Region jagging
        using var bg = new SolidBrush(_hovered == 0 ? RowHover : BgColor);
        g.FillEllipse(bg, 1, 1, CSz - 2, CSz - 2);

        if (_logo != null)
            DrawCircular(g, _logo, 3, 3, CSz - 6);
        else
        {
            using var f   = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
            using var b   = new SolidBrush(FgPrimary);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("T", f, b, new RectangleF(0, 0, CSz, CSz), fmt);
        }
    }

    private void PaintExpanded(Graphics g)
    {
        // Anti-aliased rounded-rect background
        using (var bg = new SolidBrush(BgColor))
        using (var bp = Rounded(new Rectangle(0, 0, W, H), Radius))
            g.FillPath(bg, bp);

        using var fTitle = new Font("Segoe UI", 12f,   FontStyle.Bold,    GraphicsUnit.Point);
        using var fSub   = new Font("Segoe UI", 10.5f, FontStyle.Regular,  GraphicsUnit.Point);
        using var bTitle = new SolidBrush(FgPrimary);
        using var bSub   = new SolidBrush(FgSub);
        using var sepPen = new Pen(SepColor, 1f);

        for (int i = 0; i < Menu.Length; i++)
        {
            int ry = PadY + i * RowH;
            var (title, sub, drawIcon) = Menu[i];

            // Separator above every row except the first
            if (i > 0)
                g.DrawLine(sepPen, IconX0, ry, W - IconX0, ry);

            if (_hovered == i + 1)
            {
                using var hb = new SolidBrush(RowHover);
                using var hp = Rounded(new Rectangle(6, ry + 1, W - 12, RowH - 2), 8);
                g.FillPath(hb, hp);
            }

            int ix = IconX0, iy = ry + (RowH - IconSz) / 2;
            using (var ib = new SolidBrush(IconBg))
            using (var ip = Rounded(new Rectangle(ix, iy, IconSz, IconSz), 7))
                g.FillPath(ib, ip);

            if (i == Menu.Length - 1 && _logo != null)
                DrawCircular(g, _logo, ix, iy, IconSz);
            else
                drawIcon(g, new Rectangle(ix, iy, IconSz, IconSz));

            // PointF instead of RectangleF — avoids height-based clipping of ascenders/descenders
            int titleH = (int)g.MeasureString("Ag", fTitle).Height;
            int subH   = (int)g.MeasureString("Ag", fSub).Height;
            int totalH = titleH + subH;
            float ty   = ry + (RowH - totalH) / 2f;
            g.DrawString(title, fTitle, bTitle, new PointF(TextX0, ty));
            g.DrawString(sub,   fSub,   bSub,   new PointF(TextX0, ty + titleH));
        }
    }

    // ── Icon painters ─────────────────────────────────────────────────────

    private static void DrawIconCapture(Graphics g, Rectangle r)
    {
        using var pen = new Pen(IconClr, 1.5f);
        int m = 5;
        g.DrawRectangle(pen, r.X + m, r.Y + m, r.Width - m * 2, r.Height - m * 2);
        int cc = 7, cx = r.X + r.Width / 2 - cc / 2, cy = r.Y + r.Height / 2 - cc / 2;
        g.DrawEllipse(pen, cx, cy, cc, cc);
        int cs = 4, o = m;
        g.DrawLine(pen, r.X + o, r.Y + o + cs, r.X + o, r.Y + o);
        g.DrawLine(pen, r.X + o, r.Y + o, r.X + o + cs, r.Y + o);
        g.DrawLine(pen, r.Right - o - cs, r.Y + o, r.Right - o, r.Y + o);
        g.DrawLine(pen, r.Right - o, r.Y + o, r.Right - o, r.Y + o + cs);
        g.DrawLine(pen, r.Right - o, r.Bottom - o - cs, r.Right - o, r.Bottom - o);
        g.DrawLine(pen, r.Right - o, r.Bottom - o, r.Right - o - cs, r.Bottom - o);
        g.DrawLine(pen, r.X + o + cs, r.Bottom - o, r.X + o, r.Bottom - o);
        g.DrawLine(pen, r.X + o, r.Bottom - o, r.X + o, r.Bottom - o - cs);
    }

    private static void DrawIconLanguage(Graphics g, Rectangle r)
    {
        using var pen = new Pen(IconClr, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int x1 = r.X + 5, x2 = r.Right - 5;
        int y1 = r.Y + r.Height / 2 - 5;
        int y2 = r.Y + r.Height / 2 + 5;
        g.DrawLine(pen, x1, y1, x2 - 1, y1);
        g.DrawLine(pen, x2 - 6, y1 - 4, x2 - 1, y1);
        g.DrawLine(pen, x2 - 6, y1 + 4, x2 - 1, y1);
        g.DrawLine(pen, x1 + 1, y2, x2, y2);
        g.DrawLine(pen, x1 + 6, y2 - 4, x1 + 1, y2);
        g.DrawLine(pen, x1 + 6, y2 + 4, x1 + 1, y2);
    }

    private static void DrawIconImprove(Graphics g, Rectangle r)
    {
        using var pen = new Pen(IconClr, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, r.X + 8, r.Bottom - 8, r.Right - 8, r.Y + 8);
        void Star(float sx, float sy, float sz)
        {
            g.DrawLine(pen, sx - sz, sy, sx + sz, sy);
            g.DrawLine(pen, sx, sy - sz, sx, sy + sz);
        }
        Star(r.X + 7,     r.Y + 8,      2.5f);
        Star(r.Right - 7, r.Y + 14,     2f);
        Star(r.X + 16,    r.Bottom - 8, 2f);
    }

    private static void DrawIconLogo(Graphics g, Rectangle r)
    {
        using var pen = new Pen(Color.FromArgb(100, 160, 230), 1.8f);
        g.DrawEllipse(pen, r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private static void DrawCircular(Graphics g, Image img, int x, int y, int size)
    {
        // Render image at target size into an offscreen bitmap first,
        // then fill an anti-aliased ellipse using TextureBrush.
        // This gives smooth circular edges — SetClip() clips pixel-exact (jagged).
        using var bmp = new Bitmap(size, size);
        using (var bg = Graphics.FromImage(bmp))
        {
            bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
            bg.PixelOffsetMode   = PixelOffsetMode.HighQuality;
            bg.DrawImage(img, 0, 0, size, size);
        }
        using var tb = new TextureBrush(bmp);
        tb.TranslateTransform(x, y);
        g.FillEllipse(tb, x, y, size, size);
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ── Mouse ─────────────────────────────────────────────────────────────

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitTest(e.Location);
        if (h != _hovered) { _hovered = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hovered != -1) { _hovered = -1; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (!_expanded) { Expand(); return; }
        int h = HitTest(e.Location);
        if (h >= 1)
        {
            System.Diagnostics.Debug.WriteLine($"[Talkeo] {Menu[h - 1].Title}");
            HideTooltip();
        }
    }

    private int HitTest(Point pt)
    {
        if (!_expanded) return 0;
        for (int i = 0; i < Menu.Length; i++)
        {
            int ry = PadY + i * RowH;
            if (new Rectangle(6, ry + 2, W - 12, RowH - 4).Contains(pt))
                return i + 1;
        }
        return -1;
    }
}
