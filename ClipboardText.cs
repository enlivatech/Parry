using System.Runtime.InteropServices;
using System.Text;

namespace Parry;

internal static class ClipboardText
{
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;

    public static bool HasText()
    {
        try
        {
            return IsClipboardFormatAvailable(CfUnicodeText);
        }
        catch
        {
            return false;
        }
    }

    public static void SetText(string text)
    {
        text ??= "";
        var bytes = Encoding.Unicode.GetByteCount(text) + 2;
        var hGlobal = GlobalAlloc(GmemMoveable, (UIntPtr)(uint)bytes);
        if (hGlobal == IntPtr.Zero)
            throw new InvalidOperationException("无法分配剪贴板内存。");

        var locked = GlobalLock(hGlobal);
        if (locked == IntPtr.Zero)
            throw new InvalidOperationException("无法锁定剪贴板内存。");

        try
        {
            Marshal.Copy(Encoding.Unicode.GetBytes(text + "\0"), 0, locked, bytes);
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }

        if (!TryOpenClipboard())
        {
            GlobalFree(hGlobal);
            throw new InvalidOperationException("剪贴板正忙。");
        }

        try
        {
            EmptyClipboard();
            if (SetClipboardData(CfUnicodeText, hGlobal) == IntPtr.Zero)
            {
                GlobalFree(hGlobal);
                throw new InvalidOperationException("写入剪贴板失败。");
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static bool TryOpenClipboard()
    {
        for (var i = 0; i < 6; i++)
        {
            if (OpenClipboard(IntPtr.Zero))
                return true;
            Thread.Sleep(2);
        }

        return false;
    }

    [DllImport("user32.dll")]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}
