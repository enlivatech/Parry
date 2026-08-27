using System.Diagnostics;
using System.Net.Http;
using System.Text;
using Microsoft.Win32;

namespace Parry;

internal static class Actions
{
    private static readonly HttpClient NextAiHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(2)
    };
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
        StartDetached(() => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
    }

    public static void Google(string text)
    {
        var query = text.Length > 1500 ? text[..1500] : text;
        OpenUrl("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
    }

    public static void Notepad(string text)
    {
        StartDetached(() =>
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Parry");
            System.IO.Directory.CreateDirectory(dir);
            var file = System.IO.Path.Combine(dir, $"note-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            System.IO.File.WriteAllText(file, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = true });
        });
    }

    public static bool HasEudic() => FindEudic() is not null;

    public static void Lookup(string text, DictionaryProvider provider)
    {
        var word = text.Trim();
        if (word.Length > 80)
            word = word[..80];
        if (string.IsNullOrWhiteSpace(word))
            return;

        var useEudic = provider switch
        {
            DictionaryProvider.Eudic => true,
            DictionaryProvider.Youdao => false,
            _ => FindEudic() is not null
        };

        if (useEudic)
        {
            var exe = FindEudic();
            if (exe is null)
                throw new InvalidOperationException("没有找到欧路词典。可在设置里改成有道网页。");

            StartDetached(() =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo("eudic://dict/" + Uri.EscapeDataString(word))
                    {
                        UseShellExecute = true
                    });
                    return;
                }
                catch
                {
                }

                Process.Start(new ProcessStartInfo(exe, "-w " + Quote(word))
                {
                    UseShellExecute = true
                });
            });
            return;
        }

        OpenUrl("https://dict.youdao.com/result?word=" + Uri.EscapeDataString(word) + "&lang=en");
    }

    public static string DictionaryTooltip(DictionaryProvider provider) =>
        provider switch
        {
            DictionaryProvider.Eudic => "欧路词典",
            DictionaryProvider.Youdao => "有道词典",
            _ => HasEudic() ? "欧路词典" : "有道词典"
        };

    public static async Task OpenNextAiTranslator(string text)
    {
        var clip = (text ?? "").Trim();
        if (clip.Length == 0)
            return;
        if (clip.Length > 8000)
            clip = clip[..8000];

        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(clip));
        using var response = await NextAiHttp.PostAsync("http://127.0.0.1:62007/", content);
        response.EnsureSuccessStatusCode();
    }

    private static void StartDetached(Action start)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                start();
            }
            catch
            {
            }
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
