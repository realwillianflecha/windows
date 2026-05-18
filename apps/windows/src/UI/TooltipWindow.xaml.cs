namespace Talkeo.Windows.UI;

using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

public sealed partial class TooltipWindow : Window
{
    private const int GWL_EXSTYLE      = -20;
    private const int WS_EX_TOOLWINDOW = 0x0080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int n);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int n, int dw);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HWND_TOPMOST   = new(-1);
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_HIDEWINDOW = 0x0080;
    private const uint SWP_NOACTIVATE = 0x0010;

    private bool _initialized;

    public TooltipWindow()
    {
        InitializeComponent();

        // Move offscreen before Activate() shows it — avoids visible flash
        AppWindow.Move(new global::Windows.Graphics.PointInt32(-32000, -32000));

        var presenter = OverlappedPresenter.CreateForToolWindow();
        presenter.SetBorderAndTitleBar(hasTitleBar: false, hasBorder: false);
        AppWindow.SetPresenter(presenter);

        SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

        int pref = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));

        Activated += (s, e) =>
        {
            if (_initialized) return;
            _initialized = true;
            // Keep window alive but invisible — 1x1 offscreen keeps the WinUI 3 message loop running
            AppWindow.Move(new global::Windows.Graphics.PointInt32(-32000, -32000));
        };
    }

    public void Show(string text, System.Drawing.Point cursor) => ShowCore(text, cursor);

    private void ShowCore(string text, System.Drawing.Point cursor)
    {
        PreviewText.Text = text.Length > 140 ? text[..140] + "…" : text;

        var display = DisplayArea.GetFromPoint(
            new global::Windows.Graphics.PointInt32(cursor.X, cursor.Y),
            DisplayAreaFallback.Nearest);
        var work = display.WorkArea;

        int w = 260, h = 220;
        int x = cursor.X + 14;
        int y = cursor.Y + 14;
        if (x + w > work.X + work.Width)  x = cursor.X - w - 14;
        if (y + h > work.Y + work.Height) y = cursor.Y - h - 14;
        if (x < work.X + 4) x = work.X + 4;
        if (y < work.Y + 4) y = work.Y + 4;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, w, h, SWP_SHOWWINDOW | SWP_NOACTIVATE);
    }

    public void HideTooltip()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_HIDEWINDOW | 0x0002 | 0x0001);
    }

    private void BtnClose_Click(object s, RoutedEventArgs e) => HideTooltip();

    private void Action_Click(object s, RoutedEventArgs e)
    {
        var btn = (Microsoft.UI.Xaml.Controls.Button)s;
        System.Diagnostics.Debug.WriteLine($"[Talkeo] {btn.Content}");
    }
}
