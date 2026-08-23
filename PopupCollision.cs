using System.Diagnostics;

namespace Parry;

internal static class PopupCollision
{
    private static readonly HashSet<string> IgnoredClasses =
    [
        "tooltips_class32",
        "IME",
        "MSCTFIME UI",
        "SysShadow",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd"
    ];

    public static NativeMethods.RECT? FindToolbarAboveSelection(
        int selectionLeft,
        int selectionRight,
        int selectionTop,
        IntPtr overlayHwnd,
        IntPtr foregroundHwnd)
    {
        var band = new NativeMethods.RECT
        {
            Left = selectionLeft - 32,
            Right = selectionRight + 32,
            Top = selectionTop - 100,
            Bottom = selectionTop + 12
        };

        NativeMethods.RECT? occupant = null;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (hwnd == overlayHwnd || hwnd == foregroundHwnd)
                return true;
            if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsCloaked(hwnd))
                return true;

            var className = NativeMethods.GetWindowClass(hwnd);
            if (IgnoredClasses.Contains(className))
                return true;

            if (!NativeMethods.GetWindowRect(hwnd, out var rect))
                return true;

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width is < 72 or > 1600 || height is < 22 or > 90)
                return true;

            if (!Intersects(rect, band))
                return true;

            if (occupant is null || rect.Bottom > occupant.Value.Bottom)
                occupant = rect;

            return true;
        }, IntPtr.Zero);

        return occupant;
    }

    public static int ExtraLiftForHost(IntPtr foregroundHwnd, double scale)
    {
        if (foregroundHwnd == IntPtr.Zero) return 0;
        NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out var pid);
        if (pid == 0) return 0;
        try
        {
            var name = Process.GetProcessById((int)pid).ProcessName;
            // These apps paint their own selection chrome inside the window (often not a real HWND).
            if (name is "Cursor" or "Code" or "Code - Insiders" or "devenv")
                return (int)(44 * scale);
        }
        catch
        {
            // Process may have exited.
        }

        return 0;
    }

    public static bool Intersects(NativeMethods.RECT a, NativeMethods.RECT b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    public static bool Intersects(int x, int y, int width, int height, NativeMethods.RECT other) =>
        Intersects(new NativeMethods.RECT { Left = x, Top = y, Right = x + width, Bottom = y + height }, other);
}
