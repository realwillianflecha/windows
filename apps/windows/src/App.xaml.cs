using Microsoft.UI.Xaml;
using Talkeo.Windows.Hooks;
using Talkeo.Windows.Selection;
using Talkeo.Windows.Tray;
using Talkeo.Windows.UI;

namespace Talkeo.Windows;

public partial class App : Application
{
    private TrayIcon?        _tray;
    private MouseHook?       _hook;
    private SelectionReader? _reader;
    private TooltipWindow?   _tooltip;

    public App()
    {
        Microsoft.Windows.ApplicationModel.DynamicDependency.Bootstrap.Initialize(0x00010006);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _reader  = new SelectionReader();
        _tray    = new TrayIcon(onQuit: QuitApp);
        _tooltip = new TooltipWindow();
        _tooltip.Activate();

        _hook = new MouseHook(onGesture: OnSelectionGesture, onAnyDown: OnAnyMouseDown);
        _hook.Install();
    }

    private void OnSelectionGesture(System.Drawing.Point cursorPos)
    {
        _tooltip!.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal,
            async () =>
            {
                await System.Threading.Tasks.Task.Delay(80);
                string? text = _reader!.ReadSelectedText();
                if (string.IsNullOrWhiteSpace(text)) { _tooltip.HideTooltip(); return; }
                _tooltip.ShowCollapsed(text, cursorPos);
            });
    }

    private void OnAnyMouseDown(System.Drawing.Point pt)
    {
        if (_tooltip == null || !_tooltip.IsVisible) return;

        // Si el click cayó dentro del area del tooltip/button, no hacer nada —
        // el propio XAML maneja el input. Si cayó fuera, cerrar.
        if (!_tooltip.ContainsScreenPoint(pt))
            _tooltip.DispatcherQueue.TryEnqueue(() => _tooltip.HideTooltip());
    }

    private void QuitApp()
    {
        _hook?.Uninstall();
        _tray?.Dispose();
        _reader?.Dispose();
        Exit();
    }
}
