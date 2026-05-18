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

        _hook = new MouseHook(onGesture: OnSelectionGesture);
        _hook.Install();
    }

    private static readonly string LogFile = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(), "talkeo-debug.txt");

    private void Log(string msg) =>
        System.IO.File.AppendAllText(LogFile, $"{DateTime.Now:HH:mm:ss.fff} {msg}\n");

    private void OnSelectionGesture(System.Drawing.Point cursorPos)
    {
        Log($"GESTURE detected at {cursorPos.X},{cursorPos.Y}");
        _tooltip!.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal,
            async () =>
            {
                await System.Threading.Tasks.Task.Delay(80);
                string? text = _reader!.ReadSelectedText();
                Log($"TEXT read: '{text ?? "(null)"}'");
                if (string.IsNullOrWhiteSpace(text)) { _tooltip.HideTooltip(); return; }
                _tooltip.Show(text, cursorPos);
                Log("TOOLTIP shown");
            });
    }

    private void QuitApp()
    {
        _hook?.Uninstall();
        _tray?.Dispose();
        _reader?.Dispose();
        Exit();
    }
}
