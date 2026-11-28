using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Parry;

/// <summary>
/// 托盘用的单色图标：照应用图标的三条竖纹画成细线圆角方框分三栏，中间一栏实心。
/// 颜色跟随任务栏：浅色任务栏画黑色、深色任务栏画白色，和系统托盘里其他单色图标一致。
/// </summary>
internal static class TrayIconRenderer
{
    private const int Supersample = 4;

    public static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
        }
        catch
        {
            return false;
        }
    }

    /// 托盘图标的实际像素尺寸：系统 DPI 下的小图标尺寸（100% 为 16，125% 为 20，150% 为 24，200% 为 32）。
    public static int TraySize()
    {
        try
        {
            return GetSystemMetricsForDpi(SM_CXSMICON, GetDpiForSystem());
        }
        catch
        {
            return System.Windows.Forms.SystemInformation.SmallIconSize.Width;
        }
    }

    public static System.Drawing.Icon CreateIcon(int size, bool lightTaskbar)
    {
        var alpha = Render(size);
        nint handle = ToHIcon(size, alpha, lightTaskbar ? (byte)0 : (byte)255);
        using var borrowed = System.Drawing.Icon.FromHandle(handle);
        var icon = (System.Drawing.Icon)borrowed.Clone();
        DestroyIcon(handle);
        return icon;
    }

    // 画法照 Tokenbar 的托盘图标（AZ 2026-11-27 指定为范本）：36 网格、线宽 2 的半透明细外框，框内淡底，
    // 要强调的部分实心。
    private const double Canvas = 36, Stroke = 2, TrackFill = 0.28, TrackStroke = 0.55;

    /// 每个像素的不透明度（0–1），行优先。预览工具也用它。
    public static float[] Render(int size)
    {
        // 圆角方框分三栏（应用图标的三条竖纹）：外框和两道分隔线是细线，中间一栏实心（原图中间是深色），两侧淡底。
        const double box = 3, side = 30, radius = 7;
        double col = side / 3;
        double scale = size / Canvas;
        var alpha = new float[size * size];
        int n = Supersample;
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double acc = 0;
            for (int sy = 0; sy < n; sy++)
            for (int sx = 0; sx < n; sx++)
            {
                double x = (px + (sx + 0.5) / n) / scale;
                double y = (py + (sy + 0.5) / n) / scale;
                if (!InRoundRect(x, y, box, box, side, side, radius)) continue;
                double transparent = 1 - TrackFill;
                bool inner = InRoundRect(x, y, box + Stroke, box + Stroke, side - 2 * Stroke, side - 2 * Stroke, radius - Stroke);
                double local = x - box;
                bool divider = Math.Abs(local - col) <= Stroke / 2 || Math.Abs(local - 2 * col) <= Stroke / 2;
                if (!inner || divider) transparent *= 1 - TrackStroke;
                if (inner && local > col + Stroke / 2 && local < 2 * col - Stroke / 2) transparent = 0;
                acc += 1 - transparent;
            }
            alpha[py * size + px] = (float)(acc / (n * n));
        }
        return alpha;
    }

    private static bool InRoundRect(double x, double y, double rx, double ry, double w, double h, double r)
    {
        if (w <= 0 || h <= 0) return false;
        if (x < rx || x > rx + w || y < ry || y > ry + h) return false;
        double cx = Math.Clamp(x, rx + r, rx + w - r);
        double cy = Math.Clamp(y, ry + r, ry + h - r);
        double dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    private static nint ToHIcon(int size, float[] alpha, byte shade)
    {
        var header = new BITMAPV5HEADER
        {
            bV5Size = Marshal.SizeOf<BITMAPV5HEADER>(),
            bV5Width = size,
            bV5Height = -size,
            bV5Planes = 1,
            bV5BitCount = 32,
            bV5Compression = 3, // BI_BITFIELDS
            bV5RedMask = 0x00FF0000,
            bV5GreenMask = 0x0000FF00,
            bV5BlueMask = 0x000000FF,
            bV5AlphaMask = 0xFF000000,
        };
        nint color = CreateDIBSection(0, ref header, 0, out nint bits, 0, 0);
        var pixels = new int[alpha.Length];
        for (int i = 0; i < alpha.Length; i++)
        {
            uint a = (uint)Math.Round(Math.Clamp(alpha[i], 0, 1) * 255);
            uint c = shade; // 图标的 32 位位图是非预乘 Alpha，颜色通道保持纯黑或纯白。
            pixels[i] = unchecked((int)((a << 24) | (c << 16) | (c << 8) | c));
        }
        Marshal.Copy(pixels, 0, bits, pixels.Length);

        nint mask = CreateBitmap(size, size, 1, 1, 0);
        var info = new ICONINFO { fIcon = true, hbmColor = color, hbmMask = mask };
        nint icon = CreateIconIndirect(ref info);
        DeleteObject(color);
        DeleteObject(mask);
        return icon;
    }

    private const int SM_CXSMICON = 49;

    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] private static extern nint CreateIconIndirect(ref ICONINFO info);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint hdc, ref BITMAPV5HEADER header, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint CreateBitmap(int width, int height, uint planes, uint bitCount, nint bits);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public nint hbmMask;
        public nint hbmColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPV5HEADER
    {
        public int bV5Size;
        public int bV5Width;
        public int bV5Height;
        public short bV5Planes;
        public short bV5BitCount;
        public int bV5Compression;
        public int bV5SizeImage;
        public int bV5XPelsPerMeter;
        public int bV5YPelsPerMeter;
        public int bV5ClrUsed;
        public int bV5ClrImportant;
        public uint bV5RedMask;
        public uint bV5GreenMask;
        public uint bV5BlueMask;
        public uint bV5AlphaMask;
        public int bV5CSType;
        public int bV5Endpoints_1x, bV5Endpoints_1y, bV5Endpoints_1z;
        public int bV5Endpoints_2x, bV5Endpoints_2y, bV5Endpoints_2z;
        public int bV5Endpoints_3x, bV5Endpoints_3y, bV5Endpoints_3z;
        public int bV5GammaRed;
        public int bV5GammaGreen;
        public int bV5GammaBlue;
        public int bV5Intent;
        public int bV5ProfileData;
        public int bV5ProfileSize;
        public int bV5Reserved;
    }
}
