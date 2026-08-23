using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace Parry;

internal static class Actions
{
    public static bool TryGetUrl(string text, out string url)
    {
        url = "";
        var raw = text.Trim();
        if (raw.Length is < 4 or > 2048)
            return false;
        if (raw.Contains(' ') || raw.Contains('\n') || raw.Contains('\t'))
            return false;

        if (raw.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            raw = "https://" + raw;

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme is not ("http" or "https" or "mailto"))
            return false;

        url = uri.AbsoluteUri;
        return true;
    }

    public static void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    public static void Google(string text)
    {
        var query = text.Length > 1500 ? text[..1500] : text;
        OpenUrl("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
    }

    public static void Notepad(string text)
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Parry");
        System.IO.Directory.CreateDirectory(dir);
        var file = System.IO.Path.Combine(dir, $"note-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        System.IO.File.WriteAllText(file, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = true });
    }

    public static void Eudic(string text)
    {
        var word = text.Trim();
        if (word.Length > 80)
            word = word[..80];
        if (string.IsNullOrWhiteSpace(word))
            return;

        var scheme = "eudic://dict/" + Uri.EscapeDataString(word);
        try
        {
            Process.Start(new ProcessStartInfo(scheme) { UseShellExecute = true });
            return;
        }
        catch
        {
            // Windows Eudic often has no URL protocol; fall back to the exe.
        }

        var exe = FindEudic();
        if (exe is null)
            throw new InvalidOperationException("没有找到欧路词典。请确认已安装 Eudic。");

        Process.Start(new ProcessStartInfo(exe, "-w " + Quote(word))
        {
            UseShellExecute = true
        });
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\"", "\\\"") + "\"";

    private static string? FindEudic()
    {
        string[] candidates =
        [
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "eudic", "eudic.exe"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "eudic", "eudic.exe"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "eudic", "eudic.exe")
        ];
        foreach (var path in candidates)
        {
            if (System.IO.File.Exists(path))
                return path;
        }

        return ReadAppPath(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\eudic.exe")
            ?? ReadAppPath(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\eudic.exe");
    }

    private static string? ReadAppPath(string keyPath)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(keyPath)
                            ?? Registry.CurrentUser.OpenSubKey(keyPath);
            if (key?.GetValue(null) is string value && System.IO.File.Exists(value.Trim('"')))
                return value.Trim('"');
        }
        catch
        {
        }

        return null;
    }
}
