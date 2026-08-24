using System.Text.Json;
using System.Text.Json.Serialization;

namespace Parry;

internal enum DictionaryProvider
{
    Auto,
    Eudic,
    Youdao
}

internal enum ToolbarSize
{
    Small,
    Medium,
    Large
}

internal enum AppListMode
{
    Blacklist,
    Whitelist
}

internal sealed class AppRule
{
    public string ProcessName { get; set; } = "";
    public string Title { get; set; } = "";

    [JsonIgnore]
    public string Label =>
        string.IsNullOrWhiteSpace(Title) || Title.Equals(ProcessName, StringComparison.OrdinalIgnoreCase)
            ? ProcessName
            : $"{Title}  ({ProcessName})";
}

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: true) }
    };

    public bool Enabled { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public ToolbarSize ToolbarSize { get; set; } = ToolbarSize.Medium;
    public DictionaryProvider Dictionary { get; set; } = DictionaryProvider.Auto;
    public AppListMode AppListMode { get; set; } = AppListMode.Blacklist;
    public List<AppRule> Apps { get; set; } = [];

    public static string FilePath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Parry", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (System.IO.File.Exists(FilePath))
            {
                var json = System.IO.File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                loaded.Apps ??= [];
                return loaded;
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
        }
    }

    public bool AllowsProcess(string? processName)
    {
        if (!Enabled)
            return false;
        if (string.IsNullOrWhiteSpace(processName))
            return AppListMode != AppListMode.Whitelist;

        var name = Normalize(processName);
        var listed = Apps.Any(app => string.Equals(Normalize(app.ProcessName), name, StringComparison.OrdinalIgnoreCase));
        return AppListMode == AppListMode.Whitelist ? listed : !listed;
    }

    public static string Normalize(string name) =>
        name.Trim().EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? name.Trim()[..^4]
            : name.Trim();
}
