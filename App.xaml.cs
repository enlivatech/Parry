using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using WinForms = System.Windows.Forms;

namespace Parry;

public partial class App : System.Windows.Application
{
    private WinForms.NotifyIcon? _tray;
    private System.Drawing.Icon? _trayIcon;
    private bool _ownsTrayIcon;
    private OverlayWindow? _overlay;
    private SelectionMonitor? _monitor;
    private TestWindow? _testWindow;
    private Mutex? _mutex;

    private AppSettings _settings = new();

    private void OnStartup(object sender, StartupEventArgs e)
    {
        _mutex = new Mutex(true, @"Local\Parry.SelectionBar", out var created);
        if (!created)
        {
            WinForms.MessageBox.Show("Parry 已经在运行。", "Parry",
                WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Information);
            Shutdown();
            return;
        }

        _settings = AppSettings.Load();
        if (_settings.StartWithWindows)
            global::Parry.Startup.SetEnabled(true);
        _overlay = new OverlayWindow();
        _overlay.CopyRequested += OnCopy;
        _overlay.PasteRequested += () => NativeMethods.SendCtrlKey('V');
        _overlay.SearchRequested += OnSearch;
        _overlay.DictRequested += OnDict;
        _overlay.NotepadRequested += OnNotepad;
        _overlay.SpeakRequested += OnSpeak;
        _overlay.NextAiRequested += OnNextAi;
        _overlay.LinkRequested += OnLink;
        _overlay.ApplySize(_settings.ToolbarSize);
        _overlay.Dictionary = _settings.Dictionary;
        var overlayHwnd = new WindowInteropHelper(_overlay).EnsureHandle();

        _monitor = new SelectionMonitor(Dispatcher, overlayHwnd);
        _monitor.IsProcessAllowed = name => _settings.AllowsProcess(name);
        _monitor.SelectionReady += info => _overlay?.ShowFor(info);
        _monitor.DismissRequested += () => _overlay?.Hide();
        _monitor.Start();

        _trayIcon = LoadTrayIcon();
        _tray = new WinForms.NotifyIcon
        {
            Icon = _trayIcon,
            Visible = true,
            Text = "Parry"
        };
        // 任务栏切换深浅色、改缩放时重画单色托盘图标。
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemLookChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnSystemLookChanged;
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("设置…", null, (_, _) => OpenSettings());
        menu.Items.Add("打开测试窗口", null, (_, _) => OpenTestWindow());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => Shutdown());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => OpenSettings();

        if (_monitor.StartError is not null)
            _tray.ShowBalloonTip(5000, "Parry", _monitor.StartError, WinForms.ToolTipIcon.Error);
        else
            _tray.ShowBalloonTip(4000, "Parry", "划选文字后会出现复制、剪切、粘贴、搜索、词典、朗读和记事本。", WinForms.ToolTipIcon.Info);
    }

    private SettingsWindow? _settingsWindow;

    private void OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.SettingsChanged += ApplySettings;
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void ApplySettings()
    {
        _overlay?.ApplySize(_settings.ToolbarSize);
        if (_overlay is not null)
            _overlay.Dictionary = _settings.Dictionary;
        if (!_settings.Enabled)
            _overlay?.Hide();
    }

    private void OpenTestWindow()
    {
        if (_testWindow is { IsVisible: true })
        {
            _testWindow.Activate();
            return;
        }

        _testWindow = new TestWindow();
        _testWindow.Closed += (_, _) => _testWindow = null;
        _testWindow.Show();
    }

    private static void OnCopy(string text)
    {
        try
        {
            ClipboardText.SetText(text);
        }
        catch
        {
        }
    }

    private static void OnSearch(string text)
    {
        try
        {
            Actions.Google(text);
        }
        catch
        {
        }
    }

    private void OnDict(string text)
    {
        try
        {
            Actions.Lookup(text, _settings.Dictionary);
        }
        catch (Exception ex)
        {
            _tray?.ShowBalloonTip(4000, "Parry", ex.Message, WinForms.ToolTipIcon.Warning);
        }
    }

    private static void OnNotepad(string text)
    {
        try
        {
            Actions.Notepad(text);
        }
        catch
        {
        }
    }

    private void OnSpeak(string text)
    {
        try
        {
            Speech.Speak(text);
        }
        catch (Exception ex)
        {
            _tray?.ShowBalloonTip(4000, "Parry", ex.Message, WinForms.ToolTipIcon.Warning);
        }
    }

    private async void OnNextAi(string text)
    {
        try
        {
            await Actions.OpenNextAiTranslator(text);
        }
        catch
        {
            _tray?.ShowBalloonTip(4000, "Parry", "请先打开 NextAI Translator。", WinForms.ToolTipIcon.Warning);
        }
    }

    private static void OnLink(string url)
    {
        try
        {
            Actions.OpenUrl(url);
        }
        catch
        {
        }
    }

    private void OnExit(object sender, ExitEventArgs e)
    {
        _monitor?.Dispose();
        Speech.Dispose();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemLookChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnSystemLookChanged;
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        if (_ownsTrayIcon)
            _trayIcon?.Dispose();

        try
        {
            _mutex?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
        }

        _mutex?.Dispose();
    }

    /// 托盘用单色图标（黑白跟随任务栏），画不出来时退回彩色应用图标。
    private System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var icon = TrayIconRenderer.CreateIcon(TrayIconRenderer.TraySize(), TrayIconRenderer.IsTaskbarLight());
            _ownsTrayIcon = true;
            return icon;
        }
        catch
        {
            return LoadAppIcon();
        }
    }

    private void OnSystemLookChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_tray is null) return;
            var old = _trayIcon;
            var oldOwned = _ownsTrayIcon;
            _trayIcon = LoadTrayIcon();
            _tray.Icon = _trayIcon;
            if (oldOwned) old?.Dispose();
        });
    }

    private System.Drawing.Icon LoadAppIcon()
    {
        var size = WinForms.SystemInformation.SmallIconSize;
        var stream = GetResourceStream(new Uri("pack://application:,,,/Assets/parry.ico"))?.Stream;
        if (stream is not null)
        {
            using (stream)
            using (var tmp = new System.Drawing.Icon(stream, size.Width, size.Height))
            {
                _ownsTrayIcon = true;
                return (System.Drawing.Icon)tmp.Clone();
            }
        }

        var fromExe = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? "");
        if (fromExe is not null)
        {
            _ownsTrayIcon = true;
            return fromExe;
        }

        _ownsTrayIcon = false;
        return System.Drawing.SystemIcons.Application;
    }
}
