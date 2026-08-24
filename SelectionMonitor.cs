using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Threading;

namespace Parry;

public sealed class SelectionInfo
{
    public required string Text { get; init; }
    public Rect? Bounds { get; init; }
    public int CursorX { get; init; }
    public int CursorY { get; init; }
    public bool CanEdit { get; init; }
    public AutomationElement? Element { get; init; }
    public TextPatternRange? Range { get; init; }
}

internal sealed class SelectionMonitor : IDisposable
{
    private static readonly HashSet<string> IgnoredClasses =
    [
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "Progman",
        "WorkerW",
        "IME",
        "MSCTFIME UI"
    ];

    private readonly Dispatcher _ui;
    private readonly IntPtr _overlayHwnd;
    private readonly ManualResetEventSlim _ready = new(false);

    private NativeMethods.LowLevelProc? _mouseProc;
    private NativeMethods.LowLevelProc? _keyProc;
    private IntPtr _mouseHook;
    private IntPtr _keyHook;
    private Thread? _hookThread;
    private Dispatcher? _hookDispatcher;
    private DispatcherTimer? _debounce;
    private NativeMethods.POINT _downPoint;
    private NativeMethods.POINT _lastUpPoint;
    private uint _lastUpTime;
    private bool _downValid;
    private bool _disposed;

    public Func<string?, bool>? IsProcessAllowed { get; set; }
    public event Action<SelectionInfo>? SelectionReady;
    public event Action? DismissRequested;
    public string? StartError { get; private set; }

    public SelectionMonitor(Dispatcher uiDispatcher, IntPtr overlayHwnd)
    {
        _ui = uiDispatcher;
        _overlayHwnd = overlayHwnd;
    }

    public void Start()
    {
        _hookThread = new Thread(HookThread)
        {
            IsBackground = true,
            Name = "Parry.Hooks"
        };
        _hookThread.SetApartmentState(ApartmentState.STA);
        _hookThread.Start();
        if (!_ready.Wait(3000) && StartError is null)
            StartError = "钩子线程启动超时。";
    }

    private void HookThread()
    {
        try
        {
            _hookDispatcher = Dispatcher.CurrentDispatcher;
            _mouseProc = MouseHook;
            _keyProc = KeyHook;

            var module = NativeMethods.GetModuleHandle(null);
            _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, module, 0);
            _keyHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyProc, module, 0);

            if (_mouseHook == IntPtr.Zero || _keyHook == IntPtr.Zero)
                StartError = "无法安装鼠标/键盘钩子。";
        }
        finally
        {
            _ready.Set();
        }

        Dispatcher.Run();
    }

    private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                var msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_LBUTTONDOWN)
                    OnLeftDown(data.pt);
                else if (msg == NativeMethods.WM_LBUTTONUP)
                    OnLeftUp(data.pt, data.time);
                else if (msg == NativeMethods.WM_MOUSEWHEEL)
                    RequestDismiss();
            }
            catch
            {
                // Low-level hooks must not throw.
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var msg = wParam.ToInt32();
            if (msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN)
            {
                var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                if (data.vkCode == NativeMethods.VK_ESCAPE)
                    RequestDismiss();
            }
        }

        return NativeMethods.CallNextHookEx(_keyHook, nCode, wParam, lParam);
    }

    private void OnLeftDown(NativeMethods.POINT pt)
    {
        if (IsOnOverlay(pt))
            return;

        RequestDismiss();
        _downPoint = pt;
        _downValid = true;
    }

    private void OnLeftUp(NativeMethods.POINT pt, uint time)
    {
        if (!_downValid || IsOnOverlay(pt))
        {
            _downValid = false;
            return;
        }

        var dragged = Distance(_downPoint, pt) >= 6;
        var doubleClick = time - _lastUpTime <= NativeMethods.GetDoubleClickTime()
                          && Distance(_lastUpPoint, pt) <= 6;
        _lastUpPoint = pt;
        _lastUpTime = time;
        _downValid = false;

        if (!dragged && !doubleClick)
            return;

        _ui.BeginInvoke(() => DebounceRead(pt));
    }

    private void DebounceRead(NativeMethods.POINT cursor)
    {
        _debounce?.Stop();
        _debounce = new DispatcherTimer(DispatcherPriority.Background, _ui)
        {
            Interval = TimeSpan.FromMilliseconds(40)
        };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            TryRead(cursor);
        };
        _debounce.Start();
    }

    private void TryRead(NativeMethods.POINT cursor)
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || hwnd == _overlayHwnd)
            return;

        var className = NativeMethods.GetWindowClass(hwnd);
        if (IgnoredClasses.Contains(className))
            return;

        if (NativeMethods.IsImeComposing(hwnd))
            return;

        var processName = ProcessNames.FromWindow(hwnd);
        if (IsProcessAllowed is not null && !IsProcessAllowed(processName))
            return;

        var info = ReadFocusedSelection(cursor);
        if (info is null)
            return;

        SelectionReady?.Invoke(info);
    }

    private static SelectionInfo? ReadFocusedSelection(NativeMethods.POINT cursor)
    {
        try
        {
            var current = AutomationElement.FocusedElement;
            var depth = 0;
            while (current is not null && depth++ < 12)
            {
                if (current.Current.IsPassword)
                    return null;

                if (current.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)
                    && pattern is TextPattern textPattern)
                {
                    var ranges = textPattern.GetSelection();
                    if (ranges.Length == 0)
                        return null;

                    var text = ranges[0].GetText(8000)?.Trim();
                    if (string.IsNullOrWhiteSpace(text))
                        return null;

                    Rect? bounds = null;
                    var rects = ranges[0].GetBoundingRectangles();
                    if (rects is { Length: > 0 })
                        bounds = rects[0];

                    return new SelectionInfo
                    {
                        Text = text,
                        Bounds = bounds,
                        CursorX = cursor.X,
                        CursorY = cursor.Y,
                        CanEdit = IsEditable(current),
                        Element = current,
                        Range = ranges[0]
                    };
                }

                current = TreeWalker.ControlViewWalker.GetParent(current);
            }
        }
        catch (ElementNotAvailableException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (COMException)
        {
        }

        return null;
    }

    private static bool IsEditable(AutomationElement element)
    {
        try
        {
            if (!element.Current.IsEnabled)
                return false;

            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var raw) && raw is ValuePattern value)
                return !value.Current.IsReadOnly;

            var type = element.Current.ControlType;
            if (type == ControlType.Edit || type == ControlType.ComboBox)
                return true;

            var cls = NativeMethods.GetWindowClass(NativeMethods.GetForegroundWindow());
            if (cls is "Chrome_WidgetWin_1" or "MozillaWindowClass")
                return false;

            return type == ControlType.Document;
        }
        catch
        {
            return false;
        }
    }

    private bool IsOnOverlay(NativeMethods.POINT pt)
    {
        if (_overlayHwnd == IntPtr.Zero) return false;
        var hit = NativeMethods.WindowFromPoint(pt);
        return hit == _overlayHwnd || NativeMethods.IsChild(_overlayHwnd, hit);
    }

    private void RequestDismiss() => _ui.BeginInvoke(() => DismissRequested?.Invoke());

    private static double Distance(NativeMethods.POINT a, NativeMethods.POINT b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _debounce?.Stop();

        void Teardown()
        {
            if (_mouseHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_mouseHook);
            if (_keyHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_keyHook);
            _mouseHook = _keyHook = IntPtr.Zero;
            _hookDispatcher?.BeginInvokeShutdown(DispatcherPriority.Normal);
        }

        if (_hookDispatcher is not null)
            _hookDispatcher.BeginInvoke(Teardown);
        else
            _hookThread?.Join(200);

        _ready.Dispose();
    }
}
