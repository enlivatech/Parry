using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Size = System.Windows.Size;

namespace Parry;

public partial class OverlayWindow : Window
{
    private string _text = "";
    private HwndSource? _source;

    public static readonly DependencyProperty HoverBrushProperty =
        DependencyProperty.Register(nameof(HoverBrush), typeof(System.Windows.Media.Brush), typeof(OverlayWindow),
            new PropertyMetadata(new SolidColorBrush(Color.FromArgb(28, 0, 0, 0))));

    public static readonly DependencyProperty ButtonCornerRadiusProperty =
        DependencyProperty.Register(nameof(ButtonCornerRadius), typeof(CornerRadius), typeof(OverlayWindow),
            new PropertyMetadata(new CornerRadius(7)));

    public System.Windows.Media.Brush HoverBrush
    {
        get => (System.Windows.Media.Brush)GetValue(HoverBrushProperty);
        set => SetValue(HoverBrushProperty, value);
    }

    public CornerRadius ButtonCornerRadius
    {
        get => (CornerRadius)GetValue(ButtonCornerRadiusProperty);
        set => SetValue(ButtonCornerRadiusProperty, value);
    }

    public event Action<string>? CopyRequested;
    public event Action? CutRequested;
    public event Action? PasteRequested;
    public event Action<string>? SearchRequested;
    public event Action<string>? DictRequested;
    public event Action<string>? NotepadRequested;
    public event Action<string>? LinkRequested;

    private System.Windows.Controls.Button[] ActionButtons =>
        [CopyButton, CutButton, PasteButton, SearchButton, DictButton, NoteButton, LinkButton];

    private System.Windows.Controls.TextBlock[] Glyphs =>
        [CopyGlyph, CutGlyph, PasteGlyph, SearchGlyph, DictGlyph, NoteGlyph, LinkGlyph];

    public OverlayWindow()
    {
        InitializeComponent();
        ShowActivated = false;
        ApplyTheme();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyNoActivate(hwnd);
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        return IntPtr.Zero;
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    internal void ApplySize(ToolbarSize size)
    {
        var spec = size switch
        {
            ToolbarSize.Small => new SizeSpec(24, 14, 5, 3, 10, 6, 10),
            ToolbarSize.Large => new SizeSpec(34, 18, 7, 5, 12, 8, 14),
            _ => new SizeSpec(28, 16, 6, 4, 11, 7, 12)
        };

        foreach (var button in ActionButtons)
            button.Width = button.Height = spec.Button;
        foreach (var glyph in Glyphs)
        {
            glyph.FontSize = spec.Icon;
            glyph.LineHeight = spec.Icon;
        }
        Pill.Padding = new Thickness(spec.PadX, spec.PadY, spec.PadX, spec.PadY);
        Pill.CornerRadius = new CornerRadius(spec.PillRadius);
        ButtonCornerRadius = new CornerRadius(spec.ButtonRadius);
        Chrome.Margin = new Thickness(spec.Chrome);
        Hide();
    }

    public void ShowFor(SelectionInfo selection)
    {
        _text = selection.Text;
        CopyGlyph.Text = "\uE8C8";
        ApplyTheme();

        var hasLink = Actions.TryGetUrl(selection.Text, out _);
        var canPaste = selection.CanEdit && ClipboardHasText();
        CutButton.Visibility = selection.CanEdit ? Visibility.Visible : Visibility.Collapsed;
        PasteButton.Visibility = canPaste ? Visibility.Visible : Visibility.Collapsed;
        LinkButton.Visibility = hasLink ? Visibility.Visible : Visibility.Collapsed;
        DictButton.ToolTip = Actions.HasEudic() ? "欧路词典" : "有道词典";

        if (!IsVisible)
            Show();

        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.ApplyNoActivate(hwnd);

        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Arrange(new Rect(DesiredSize));

        var dpi = NativeMethods.GetDpiForWindow(hwnd);
        var scale = dpi <= 0 ? 1.0 : dpi / 96.0;
        var width = (int)Math.Ceiling(DesiredSize.Width * scale);
        var height = (int)Math.Ceiling(DesiredSize.Height * scale);

        int anchorX;
        int anchorY;
        if (selection.Bounds is { Width: > 1, Height: > 1 } bounds)
        {
            anchorX = (int)(bounds.X + bounds.Width / 2);
            anchorY = (int)bounds.Y;
        }
        else
        {
            anchorX = selection.CursorX;
            anchorY = selection.CursorY;
        }

        var extra = PopupCollision.ExtraLiftForHost(NativeMethods.GetForegroundWindow(), scale);
        var x = anchorX - width / 2;
        var y = anchorY - height - extra + (int)(6 * scale);
        var gap = (int)(6 * scale);

        var selLeft = selection.Bounds is { } sb ? (int)sb.X : anchorX - 80;
        var selRight = selection.Bounds is { } se ? (int)(se.X + se.Width) : anchorX + 80;
        var occupant = PopupCollision.FindToolbarAboveSelection(
            selLeft, selRight, anchorY, hwnd, NativeMethods.GetForegroundWindow());
        if (occupant is { } bar && PopupCollision.Intersects(x, y, width, height, bar))
            y = bar.Top - height - gap;

        var work = NativeMethods.GetWorkAreaNear(new NativeMethods.POINT { X = anchorX, Y = anchorY });
        if (y < work.Top)
            y = selection.Bounds is { } b
                ? (int)(b.Y + b.Height) + gap
                : selection.CursorY + (int)(16 * scale);
        x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - width));
        y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - height));

        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            x,
            y,
            width,
            height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    public new void Hide()
    {
        if (IsVisible)
            base.Hide();
        _text = "";
    }

    private async void OnCopy(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_text)) return;
        CopyRequested?.Invoke(_text);
        CopyGlyph.Text = "\uE73E";
        await Task.Delay(160);
        Hide();
        CopyGlyph.Text = "\uE8C8";
    }

    private void OnCut(object sender, RoutedEventArgs e)
    {
        Hide();
        CutRequested?.Invoke();
    }

    private void OnPaste(object sender, RoutedEventArgs e)
    {
        Hide();
        PasteRequested?.Invoke();
    }

    private void OnSearch(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_text)) return;
        var text = _text;
        Hide();
        SearchRequested?.Invoke(text);
    }

    private void OnDict(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_text)) return;
        var text = _text;
        Hide();
        DictRequested?.Invoke(text);
    }

    private void OnNotepad(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_text)) return;
        var text = _text;
        Hide();
        NotepadRequested?.Invoke(text);
    }

    private void OnLink(object sender, RoutedEventArgs e)
    {
        if (!Actions.TryGetUrl(_text, out var url)) return;
        Hide();
        LinkRequested?.Invoke(url);
    }

    private void ApplyTheme()
    {
        var light = IsLightTheme();
        if (light)
        {
            // Dark bar, light icons — readable on a light desktop.
            Pill.Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2C));
            Pill.BorderBrush = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255));
            var icon = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF5));
            Foreground = icon;
            foreach (var glyph in Glyphs)
                glyph.Foreground = icon;
            HoverBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        }
        else
        {
            // Light bar, dark icons — readable on a dark desktop.
            Pill.Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xF7, 0xF7));
            Pill.BorderBrush = new SolidColorBrush(Color.FromArgb(36, 0, 0, 0));
            var icon = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22));
            Foreground = icon;
            foreach (var glyph in Glyphs)
                glyph.Foreground = icon;
            HoverBrush = new SolidColorBrush(Color.FromArgb(24, 0, 0, 0));
        }
    }

    private static bool ClipboardHasText()
    {
        try
        {
            return System.Windows.Clipboard.ContainsText();
        }
        catch
        {
            return false;
        }
    }

    private static bool IsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch
        {
            return true;
        }
    }

    private readonly record struct SizeSpec(
        double Button,
        double Icon,
        double PadX,
        double PadY,
        double PillRadius,
        double ButtonRadius,
        double Chrome);
}
