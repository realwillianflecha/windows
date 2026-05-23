namespace Talkeo.Windows.UI;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

public sealed class TooltipForm : Form
{
    private const int WS_EX_TOOLWINDOW = 0x0080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private const int CollapsedSize = 44;
    private const int ExpandedW    = 260;
    private const int ExpandedH    = 200;
    private const int Radius       = 10;

    private static readonly Color BgColor     = Color.FromArgb(40, 40, 42);
    private static readonly Color HoverColor  = Color.FromArgb(62, 62, 65);
    private static readonly Color SepColor    = Color.FromArgb(72, 72, 75);
    private static readonly Color FgColor     = Color.FromArgb(230, 230, 230);
    private static readonly Color SubColor    = Color.FromArgb(140, 140, 145);

    private static readonly (string Label, string Icon)[] Actions =
    {
        ("Translate",  "🌐"),
        ("Improve",    "✨"),
        ("Define",     "📖"),
        ("Pronounce",  "🔊"),
    };

    private bool   _expanded;
    private string _text    = "";
    private Point  _cursor;
    private int    _hovered = -1; // -1=none, 0=close/tap, 1..4=action

    public bool IsTooltipVisible => Visible;

    public bool ContainsScreenPoint(Point pt)
        => Visible && new Rectangle(Left, Top, Width, Height).Contains(pt);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public TooltipForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar   = false;
        TopMost         = true;
        BackColor       = BgColor;
        DoubleBuffered  = true;
        Size            = new Size(CollapsedSize, CollapsedSize);
        Location        = new Point(-32000, -32000);
    }

    // ── Public API ────────────────────────────────────────────────────────

    public void ShowCollapsed(string text, Point cursor)
    {
        _text     = text;
        _cursor   = cursor;
        _expanded = false;
        _hovered  = -1;

        ApplySize(CollapsedSize, CollapsedSize);

        var (x, y) = Clamp(cursor.X + 14, cursor.Y + 14, CollapsedSize, CollapsedSize, cursor);
        Location = new Point(x, y);
        if (!Visible) Show();
        Invalidate();
    }

    public void HideTooltip()
    {
        Hide();
        _expanded = false;
        _hovered  = -1;
    }

    // ── Internal ──────────────────────────────────────────────────────────

    private void Expand()
    {
        _expanded = true;
        _hovered  = -1;

        ApplySize(ExpandedW, ExpandedH);

        var (x, y) = Clamp(_cursor.X + 14, _cursor.Y + 14, ExpandedW, ExpandedH, _cursor);
        Location = new Point(x, y);
        Invalidate();
    }

    private void ApplySize(int w, int h)
    {
        Size = new Size(w, h);
        var path = new GraphicsPath();
        int d = Radius * 2;
        path.AddArc(0, 0, d, d, 180, 90);
        path.AddArc(w - d, 0, d, d, 270, 90);
        path.AddArc(w - d, h - d, d, d, 0, 90);
        path.AddArc(0, h - d, d, d, 90, 90);
        path.CloseFigure();
        Region = new Region(path);
    }

    private static (int x, int y) Clamp(int x, int y, int w, int h, Point cursor)
    {
        var area = Screen.FromPoint(cursor).WorkingArea;
        if (x + w > area.Right)  x = cursor.X - w - 14;
        if (y + h > area.Bottom) y = cursor.Y - h - 14;
        if (x < area.Left) x = area.Left + 4;
        if (y < area.Top)  y = area.Top  + 4;
        return (x, y);
    }

    // ── Painting ──────────────────────────────────────────────────────────

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (_expanded) PaintExpanded(g);
        else           PaintCollapsed(g);
    }

    private void PaintCollapsed(Graphics g)
    {
        if (_hovered == 0)
        {
            using var hb = new SolidBrush(HoverColor);
            g.FillRectangle(hb, 0, 0, CollapsedSize, CollapsedSize);
        }

        using var font  = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
        using var brush = new SolidBrush(FgColor);
        var fmt = new StringFormat
            { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("T", font, brush,
            new RectangleF(0, 0, CollapsedSize, CollapsedSize), fmt);
    }

    private void PaintExpanded(Graphics g)
    {
        const int padX    = 10;
        const int preH    = 42;
        const int sepY    = preH + 2;
        const int firstY  = sepY + 6;
        const int btnH    = 36;

        // Preview text
        string preview = _text.Length > 90 ? _text[..90] + "…" : _text;
        using var smallFont   = new Font("Segoe UI", 9f, GraphicsUnit.Point);
        using var subBrush    = new SolidBrush(SubColor);
        g.DrawString(preview, smallFont, subBrush,
            new RectangleF(padX, 7, ExpandedW - padX * 2 - 18, preH - 7));

        // Close button
        var closeRect = new Rectangle(ExpandedW - 20, 6, 14, 14);
        if (_hovered == 0)
        {
            using var hb = new SolidBrush(HoverColor);
            g.FillEllipse(hb, closeRect);
        }
        using var closeFont  = new Font("Segoe UI", 7f, GraphicsUnit.Point);
        using var closeBrush = new SolidBrush(SubColor);
        var cFmt = new StringFormat
            { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("✕", closeFont, closeBrush, closeRect, cFmt);

        // Separator
        using var sepPen = new Pen(SepColor, 1f);
        g.DrawLine(sepPen, padX, sepY, ExpandedW - padX, sepY);

        // Action buttons
        using var actionFont  = new Font("Segoe UI", 10.5f, GraphicsUnit.Point);
        using var actionBrush = new SolidBrush(FgColor);

        for (int i = 0; i < Actions.Length; i++)
        {
            int y = firstY + i * btnH;
            if (_hovered == i + 1)
            {
                using var hb = new SolidBrush(HoverColor);
                using var rp = RoundedRect(new Rectangle(6, y, ExpandedW - 12, btnH - 2), 6);
                g.FillPath(hb, rp);
            }
            g.DrawString($"{Actions[i].Icon}  {Actions[i].Label}",
                actionFont, actionBrush,
                new PointF(14, y + (btnH - 18) / 2f));
        }
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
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

        int h = HitTest(e.Location);

        if (!_expanded) { Expand(); return; }

        if (h == 0) { HideTooltip(); return; }

        if (h >= 1)
        {
            System.Diagnostics.Debug.WriteLine($"[Talkeo] {Actions[h - 1].Label}");
            HideTooltip();
        }
    }

    private int HitTest(Point pt)
    {
        if (!_expanded) return 0;

        const int preH   = 42;
        const int sepY   = preH + 2;
        const int firstY = sepY + 6;
        const int btnH   = 36;

        if (new Rectangle(ExpandedW - 20, 6, 14, 14).Contains(pt)) return 0;

        for (int i = 0; i < Actions.Length; i++)
        {
            int y = firstY + i * btnH;
            if (new Rectangle(6, y, ExpandedW - 12, btnH - 2).Contains(pt))
                return i + 1;
        }
        return -1;
    }
}
