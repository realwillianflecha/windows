namespace Talkeo.Windows.UI;

using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

public sealed partial class TooltipWindow : Window
{
    private const int GWL_STYLE        = -16;
    private const int GWL_EXSTYLE      = -20;
    private const int WS_CAPTION       = 0x00C00000;
    private const int WS_THICKFRAME    = 0x00040000;
    private const int WS_EX_TOOLWINDOW = 0x0080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const int CollapsedSize = 44;
    private const int ExpandedW    = 260;
    private const int ExpandedH    = 220;

    [DllImport("user32.dll")] static extern int  GetWindowLong(IntPtr hWnd, int n);
    [DllImport("user32.dll")] static extern int  SetWindowLong(IntPtr hWnd, int n, int dw);
    [DllImport("dwmapi.dll")] static extern int  DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_SHOWWINDOW   = 0x0040;
    private const uint SWP_HIDEWINDOW   = 0x0080;
    private const uint SWP_NOACTIVATE   = 0x0010;
    private const uint SWP_NOSIZE       = 0x0001;
    private const uint SWP_NOMOVE       = 0x0002;
    private const uint SWP_NOZORDER     = 0x0004;
    private const uint SWP_FRAMECHANGED = 0x0020;

    private bool                 _initialized;
    private string               _pendingText   = "";
    private System.Drawing.Point _pendingCursor;

    public TooltipWindow()
    {
        InitializeComponent();

        AppWindow.Move(new global::Windows.Graphics.PointInt32(-32000, -32000));

        // Presenter primero — SetPresenter() resetea el estado del title bar de WinUI 3,
        // por eso ExtendsContentIntoTitleBar debe llamarse DESPUÉS de SetPresenter.
        var presenter = OverlappedPresenter.CreateForToolWindow();
        presenter.SetBorderAndTitleBar(hasTitleBar: false, hasBorder: false);
        presenter.IsResizable     = false;
        presenter.IsMaximizable   = false;
        presenter.IsMinimizable   = false;
        AppWindow.SetPresenter(presenter);

        // DESPUÉS del presenter: elimina la franja blanca que WinUI 3 dibuja cuando
        // no hay drag region explícita ("fallback title bar"). SetTitleBar() con un
        // elemento de Height=0 satisface la API sin ocupar espacio visible.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragRegion);

        SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

        // ExtendsContentIntoTitleBar restaura WS_CAPTION internamente en AppWindow.
        // Lo removemos explícitamente para que DWM no renderice shadow de ventana.
        int style = GetWindowLong(hwnd, GWL_STYLE);
        SetWindowLong(hwnd, GWL_STYLE, style & ~WS_CAPTION & ~WS_THICKFRAME);

        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

        // FRAMECHANGED hace que DWM recalcule el frame con los estilos ya definitivos
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED | SWP_NOACTIVATE);

        int pref = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));

        Activated += (s, e) =>
        {
            if (_initialized) return;
            _initialized = true;
            AppWindow.Move(new global::Windows.Graphics.PointInt32(-32000, -32000));
        };
    }

    public void ShowCollapsed(string text, System.Drawing.Point cursor)
    {
        _pendingText   = text;
        _pendingCursor = cursor;

        CollapsedView.Visibility = Visibility.Visible;
        ExpandedView.Visibility  = Visibility.Collapsed;

        var (x, y) = Clamp(cursor.X + 14, cursor.Y + 14, CollapsedSize, CollapsedSize, cursor);
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, CollapsedSize, CollapsedSize, SWP_SHOWWINDOW | SWP_NOACTIVATE);
    }

    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _transparent =
        new(Microsoft.UI.Colors.Transparent);
    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _hoverBrush =
        new(Microsoft.UI.ColorHelper.FromArgb(25, 128, 128, 128));
    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush _pressedBrush =
        new(Microsoft.UI.ColorHelper.FromArgb(50, 128, 128, 128));

    private void TriggerArea_PointerEntered(object s, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        => TriggerArea.Background = _hoverBrush;
    private void TriggerArea_PointerExited(object s, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        => TriggerArea.Background = _transparent;
    private void TriggerArea_PointerPressed(object s, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        => TriggerArea.Background = _pressedBrush;
    private void TriggerArea_PointerReleased(object s, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        => TriggerArea.Background = _hoverBrush;

    private void TriggerArea_Tapped(object s, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        PreviewText.Text = _pendingText.Length > 140 ? _pendingText[..140] + "…" : _pendingText;

        CollapsedView.Visibility = Visibility.Collapsed;
        ExpandedView.Visibility  = Visibility.Visible;

        var (x, y) = Clamp(_pendingCursor.X + 14, _pendingCursor.Y + 14, ExpandedW, ExpandedH, _pendingCursor);
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, ExpandedW, ExpandedH, SWP_SHOWWINDOW | SWP_NOACTIVATE);
    }

    public void HideTooltip()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_HIDEWINDOW | SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER);

        CollapsedView.Visibility = Visibility.Visible;
        ExpandedView.Visibility  = Visibility.Collapsed;
    }

    private static (int x, int y) Clamp(int x, int y, int w, int h, System.Drawing.Point cursor)
    {
        var display = DisplayArea.GetFromPoint(
            new global::Windows.Graphics.PointInt32(cursor.X, cursor.Y),
            DisplayAreaFallback.Nearest);
        var work = display.WorkArea;

        if (x + w > work.X + work.Width)  x = cursor.X - w - 14;
        if (y + h > work.Y + work.Height) y = cursor.Y - h - 14;
        if (x < work.X + 4) x = work.X + 4;
        if (y < work.Y + 4) y = work.Y + 4;

        return (x, y);
    }

    private void BtnClose_Click(object s, RoutedEventArgs e) => HideTooltip();

    private void Action_Click(object s, RoutedEventArgs e)
    {
        var btn = (Button)s;
        System.Diagnostics.Debug.WriteLine($"[Talkeo] {btn.Content}");
    }
}
