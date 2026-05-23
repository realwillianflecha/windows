namespace Talkeo.Windows.UI;

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

public sealed class TooltipPopup : System.Windows.Window, IDisposable
{
    // ── Win32 ──────────────────────────────────────────────────────────────
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int n, int v);
    private const int GWL_EXSTYLE      = -20;
    private const int WS_EX_TOOLWINDOW = 0x0080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    // ── Layout ─────────────────────────────────────────────────────────────
    private const double CSz    = 44;
    private const double W      = 280;
    private const double PadY   = 8;
    private const double RowH   = 62;
    private const double IconSz = 28;
    private const double IconX0 = 12;
    private const double Radius = 10;
    private static readonly double H = PadY * 2 + RowH * 4;

    // ── Colors ─────────────────────────────────────────────────────────────
    private static readonly Color BgColor   = Color.FromRgb(28,  28,  30);
    private static readonly Color RowHover  = Color.FromRgb(48,  48,  52);
    private static readonly Color IconBg    = Color.FromRgb(58,  58,  62);
    private static readonly Color FgPrimary = Color.FromRgb(242, 242, 247);
    private static readonly Color FgSub     = Color.FromRgb(142, 142, 147);
    private static readonly Color SepColor  = Color.FromRgb(50,  50,  54);
    private static readonly Color IconClr   = Color.FromRgb(210, 210, 215);

    // ── Menu ───────────────────────────────────────────────────────────────
    private static readonly (string Title, string Sub)[] Menu =
    {
        ("Capture text",      "OCR on a screen region"),
        ("Switch language",   "Auto ES ⇄ EN"),
        ("Improve copy",      "Polish the selected text"),
        ("Open TalkeoSelect", "Settings & history"),
    };

    // ── State ──────────────────────────────────────────────────────────────
    private BitmapImage?          _logo;
    private bool                  _expanded;
    private System.Drawing.Point  _cursor;
    private readonly Grid         _root;

    // DPI scale: logical/physical (= 96/dpi). Set on first show, used everywhere.
    private double _sx = 1.0, _sy = 1.0;

    // Thread-safe hit-test state (written on WPF thread, read on hook thread)
    private volatile bool _isVisible;
    private volatile bool _expandedVol;
    private double _cacheLeft, _cacheTop;

    // ── Public API ─────────────────────────────────────────────────────────

    public bool IsTooltipVisible => _isVisible;

    public bool ContainsScreenPoint(System.Drawing.Point pt)
    {
        if (!_isVisible) return false;
        // pt is physical; _cacheLeft/Top are logical. _sx = logical/physical.
        double lx = pt.X * _sx - _cacheLeft;
        double ly = pt.Y * _sy - _cacheTop;
        if (!_expandedVol)
        {
            // Window is CSz*_sx logical wide; radius in logical coords
            double r = CSz * _sx / 2;
            return (lx - r) * (lx - r) + (ly - r) * (ly - r) <= r * r;
        }
        return lx >= 0 && lx < W * _sx && ly >= 0 && ly < H * _sy;
    }

    public void ShowCollapsed(string text, System.Drawing.Point cursor)
    {
        _cursor = cursor; _expanded = false; _expandedVol = false;
        if (!IsVisible) { Left = -32000; Top = -32000; Show(); }
        RefreshScale();
        Width = CSz * _sx; Height = CSz * _sy;
        UpdateContent();
        PositionWindow(cursor.X + 14, cursor.Y + 14, Width, Height);
        _isVisible = true;
    }

    public void HideTooltip()
    {
        _isVisible = false;
        Hide();
        _expanded = false; _expandedVol = false;
    }

    public void Dispose() => Close();

    // ── Constructor ────────────────────────────────────────────────────────

    public TooltipPopup()
    {
        WindowStyle        = WindowStyle.None;
        AllowsTransparency = true;
        Background         = Brushes.Transparent;
        ShowInTaskbar      = false;
        Topmost            = true;
        ShowActivated      = false;
        Width              = CSz;
        Height             = CSz;
        Left               = -32000;
        Top                = -32000;

        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "icon.png");
        if (System.IO.File.Exists(iconPath))
            _logo = new BitmapImage(new Uri(iconPath, UriKind.Absolute));

        _root = new Grid();
        Content = _root;

        SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        };
    }

    // ── Internal ───────────────────────────────────────────────────────────

    private void Expand()
    {
        _expanded = true; _expandedVol = true;
        RefreshScale();
        Width = W * _sx; Height = H * _sy;
        UpdateContent();
        PositionWindow(_cursor.X + 14, _cursor.Y + 14, Width, Height);
    }

    // Computes DPI scale from PresentationSource (falls back to Graphics.FromHwnd),
    // caches it in _sx/_sy, and applies LayoutTransform so content renders at
    // design-pixel size regardless of the display's scale factor.
    private void RefreshScale()
    {
        var src = PresentationSource.FromVisual(this);
        if (src != null)
        {
            _sx = src.CompositionTarget.TransformFromDevice.M11;
            _sy = src.CompositionTarget.TransformFromDevice.M22;
        }
        else
        {
            using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
            _sx = _sy = 96.0 / g.DpiX;
        }
        _root.LayoutTransform = new System.Windows.Media.ScaleTransform(_sx, _sy);
    }

    private void PositionWindow(int px, int py, double logW, double logH)
    {
        double lx = px * _sx, ly = py * _sy;

        var wa = System.Windows.Forms.Screen.FromPoint(_cursor).WorkingArea;
        double waR = wa.Right  * _sx, waB = wa.Bottom * _sy;
        double waL = wa.Left   * _sx, waT = wa.Top    * _sy;

        if (lx + logW > waR)  lx = _cursor.X * _sx - logW - 14 * _sx;
        if (ly + logH > waB)  ly = _cursor.Y * _sy - logH - 14 * _sy;
        if (lx < waL) lx = waL + 4;
        if (ly < waT) ly = waT + 4;

        Left = lx; Top = ly;
        _cacheLeft = lx; _cacheTop = ly;
    }

    private void UpdateContent()
    {
        _root.Children.Clear();
        if (_expanded) BuildExpanded();
        else           BuildCollapsed();
    }

    // ── Collapsed ──────────────────────────────────────────────────────────

    private void BuildCollapsed()
    {
        var container = new Grid { Cursor = Cursors.Hand };

        var bg = new Ellipse { Width = CSz, Height = CSz, Fill = new SolidColorBrush(BgColor) };
        container.Children.Add(bg);

        if (_logo != null)
        {
            var e = new Ellipse { Width = CSz - 6, Height = CSz - 6, Margin = new Thickness(3) };
            RenderOptions.SetBitmapScalingMode(e, BitmapScalingMode.HighQuality);
            e.Fill = new ImageBrush(_logo) { Stretch = Stretch.UniformToFill };
            container.Children.Add(e);
        }
        else
        {
            container.Children.Add(new TextBlock
            {
                Text                = "T",
                FontSize            = 14,
                FontWeight          = FontWeights.Bold,
                Foreground          = new SolidColorBrush(FgPrimary),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center,
            });
        }

        container.MouseEnter          += (_, _) => bg.Fill = new SolidColorBrush(RowHover);
        container.MouseLeave          += (_, _) => bg.Fill = new SolidColorBrush(BgColor);
        container.MouseLeftButtonDown += (_, _) => Expand();

        _root.Children.Add(container);
    }

    // ── Expanded ───────────────────────────────────────────────────────────

    private void BuildExpanded()
    {
        var outer = new Border
        {
            CornerRadius = new CornerRadius(Radius),
            Background   = new SolidColorBrush(BgColor),
            Padding      = new Thickness(0, PadY, 0, PadY),
        };

        var stack = new StackPanel();
        for (int i = 0; i < Menu.Length; i++)
            stack.Children.Add(BuildRow(i));

        outer.Child = stack;
        _root.Children.Add(outer);
    }

    private UIElement BuildRow(int idx)
    {
        var (title, sub) = Menu[idx];

        var container = new Grid { Height = RowH, Cursor = Cursors.Hand };

        if (idx > 0)
        {
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) });
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var sep = new Rectangle
            {
                Fill   = new SolidColorBrush(SepColor),
                Margin = new Thickness(IconX0, 0, IconX0, 0),
            };
            Grid.SetRow(sep, 0);
            container.Children.Add(sep);
        }
        else
        {
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        }

        var hover = new Border
        {
            CornerRadius = new CornerRadius(8),
            Margin       = new Thickness(6, 1, 6, 1),
            Background   = Brushes.Transparent,
        };
        Grid.SetRow(hover, idx > 0 ? 1 : 0);

        var content = new DockPanel
        {
            // 6px left puts icon at exactly IconX0=12 (6 hover margin + 6 content margin)
            Margin            = new Thickness(6, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            LastChildFill     = true,
        };

        var iconBorder = new Border
        {
            Width        = IconSz,
            Height       = IconSz,
            CornerRadius = new CornerRadius(7),
            Background   = new SolidColorBrush(IconBg),
            Margin       = new Thickness(0, 0, 11, 0),
        };
        DockPanel.SetDock(iconBorder, Dock.Left);

        if (idx == Menu.Length - 1 && _logo != null)
        {
            var e = new Ellipse { Width = IconSz, Height = IconSz };
            RenderOptions.SetBitmapScalingMode(e, BitmapScalingMode.HighQuality);
            e.Fill            = new ImageBrush(_logo) { Stretch = Stretch.UniformToFill };
            iconBorder.Child       = e;
            iconBorder.Background  = Brushes.Transparent;
        }
        else
        {
            iconBorder.Child = BuildIconCanvas(idx);
        }

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text       = title,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize   = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(FgPrimary),
        });
        texts.Children.Add(new TextBlock
        {
            Text       = sub,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize   = 10.5,
            Foreground = new SolidColorBrush(FgSub),
        });

        content.Children.Add(iconBorder);
        content.Children.Add(texts);
        hover.Child = content;
        container.Children.Add(hover);

        container.MouseEnter          += (_, _) => hover.Background = new SolidColorBrush(RowHover);
        container.MouseLeave          += (_, _) => hover.Background = Brushes.Transparent;
        container.MouseLeftButtonDown += (_, _) =>
        {
            System.Diagnostics.Debug.WriteLine($"[Talkeo] {title}");
            HideTooltip();
        };

        return container;
    }

    // ── Icons ──────────────────────────────────────────────────────────────

    private static Canvas BuildIconCanvas(int idx)
    {
        var c      = new Canvas { Width = IconSz, Height = IconSz };
        var stroke = new SolidColorBrush(IconClr);
        switch (idx)
        {
            case 0: BuildCaptureIcon(c, stroke);  break;
            case 1: BuildLanguageIcon(c, stroke); break;
            case 2: BuildImproveIcon(c, stroke);  break;
            default: BuildLogoIcon(c);            break;
        }
        return c;
    }

    private static Line L(double x1, double y1, double x2, double y2, Brush s, double t) =>
        new() { X1=x1, Y1=y1, X2=x2, Y2=y2, Stroke=s, StrokeThickness=t,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round };

    private static void BuildCaptureIcon(Canvas c, Brush s)
    {
        double m = 5, cs = 4;
        var rect = new Rectangle { Width = 18, Height = 18, Stroke = s, StrokeThickness = 1.5 };
        Canvas.SetLeft(rect, m); Canvas.SetTop(rect, m);
        c.Children.Add(rect);

        var ell = new Ellipse { Width = 7, Height = 7, Stroke = s, StrokeThickness = 1.5 };
        Canvas.SetLeft(ell, 10.5); Canvas.SetTop(ell, 10.5);
        c.Children.Add(ell);

        double o = m;
        c.Children.Add(L(o, o+cs, o, o, s, 1.5));       // TL vertical
        c.Children.Add(L(o, o, o+cs, o, s, 1.5));        // TL horizontal
        c.Children.Add(L(28-o-cs, o, 28-o, o, s, 1.5));  // TR horizontal
        c.Children.Add(L(28-o, o, 28-o, o+cs, s, 1.5));  // TR vertical
        c.Children.Add(L(28-o, 28-o-cs, 28-o, 28-o, s, 1.5)); // BR vertical
        c.Children.Add(L(28-o, 28-o, 28-o-cs, 28-o, s, 1.5)); // BR horizontal
        c.Children.Add(L(o+cs, 28-o, o, 28-o, s, 1.5));  // BL horizontal
        c.Children.Add(L(o, 28-o, o, 28-o-cs, s, 1.5));  // BL vertical
    }

    private static void BuildLanguageIcon(Canvas c, Brush s)
    {
        double x1 = 5, x2 = 23, y1 = 9, y2 = 19;
        c.Children.Add(L(x1,   y1, x2-1, y1,   s, 1.8));
        c.Children.Add(L(x2-6, y1-4, x2-1, y1, s, 1.8));
        c.Children.Add(L(x2-6, y1+4, x2-1, y1, s, 1.8));
        c.Children.Add(L(x1+1, y2, x2,   y2,   s, 1.8));
        c.Children.Add(L(x1+6, y2-4, x1+1, y2, s, 1.8));
        c.Children.Add(L(x1+6, y2+4, x1+1, y2, s, 1.8));
    }

    private static void BuildImproveIcon(Canvas c, Brush s)
    {
        c.Children.Add(L(8, 20, 20, 8, s, 1.6));
        void Star(double sx, double sy, double sz)
        {
            c.Children.Add(L(sx-sz, sy, sx+sz, sy, s, 1.6));
            c.Children.Add(L(sx, sy-sz, sx, sy+sz, s, 1.6));
        }
        Star(7, 8, 2.5);
        Star(21, 14, 2);
        Star(16, 20, 2);
    }

    private static void BuildLogoIcon(Canvas c)
    {
        var e = new Ellipse
        {
            Width           = 20,
            Height          = 20,
            Stroke          = new SolidColorBrush(Color.FromRgb(100, 160, 230)),
            StrokeThickness = 1.8,
        };
        Canvas.SetLeft(e, 4); Canvas.SetTop(e, 4);
        c.Children.Add(e);
    }
}
