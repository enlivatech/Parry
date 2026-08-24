using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Parry;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly ObservableCollection<AppRule> _apps;
    private bool _loading = true;

    public event Action? SettingsChanged;

    internal SettingsWindow(AppSettings settings)
    {
        _settings = settings;
        _apps = new ObservableCollection<AppRule>(settings.Apps);
        InitializeComponent();
        WindowIcon.Apply(this);
        VersionLabel.Text = $"划选文字时出现的小工具条  ·  {GetVersion()}";
        AppList.ItemsSource = _apps;
        LoadFromSettings();
        _loading = false;
    }

    private void LoadFromSettings()
    {
        EnabledBox.IsChecked = _settings.Enabled;
        StartupBox.IsChecked = Startup.IsEnabled() || _settings.StartWithWindows;
        SizeSmall.IsChecked = _settings.ToolbarSize == ToolbarSize.Small;
        SizeMedium.IsChecked = _settings.ToolbarSize == ToolbarSize.Medium;
        SizeLarge.IsChecked = _settings.ToolbarSize == ToolbarSize.Large;
        DictAuto.IsChecked = _settings.Dictionary == DictionaryProvider.Auto;
        DictEudic.IsChecked = _settings.Dictionary == DictionaryProvider.Eudic;
        DictYoudao.IsChecked = _settings.Dictionary == DictionaryProvider.Youdao;
        ModeBlacklist.IsChecked = _settings.AppListMode == AppListMode.Blacklist;
        ModeWhitelist.IsChecked = _settings.AppListMode == AppListMode.Whitelist;
        UpdateHint();
    }

    private void Persist()
    {
        if (_loading) return;
        _settings.Enabled = EnabledBox.IsChecked == true;
        _settings.StartWithWindows = StartupBox.IsChecked == true;
        _settings.ToolbarSize =
            SizeSmall.IsChecked == true ? ToolbarSize.Small :
            SizeLarge.IsChecked == true ? ToolbarSize.Large :
            ToolbarSize.Medium;
        _settings.Dictionary =
            DictEudic.IsChecked == true ? DictionaryProvider.Eudic :
            DictYoudao.IsChecked == true ? DictionaryProvider.Youdao :
            DictionaryProvider.Auto;
        _settings.AppListMode = ModeWhitelist.IsChecked == true ? AppListMode.Whitelist : AppListMode.Blacklist;
        _settings.Apps = _apps.ToList();
        _settings.Save();
        Startup.SetEnabled(_settings.StartWithWindows);
        UpdateHint();
        SettingsChanged?.Invoke();
    }

    private void UpdateHint()
    {
        ModeHint.Text = ModeWhitelist.IsChecked == true
            ? "只在列表里的程序中出现。列表为空时，工具条不会显示。"
            : "在所有程序中出现，下列除外。适合 Cursor、游戏等已经有自己选区菜单的程序。";
    }

    private void OnGeneralChanged(object sender, RoutedEventArgs e) => Persist();
    private void OnSizeChanged(object sender, RoutedEventArgs e) => Persist();
    private void OnDictChanged(object sender, RoutedEventArgs e) => Persist();
    private void OnModeChanged(object sender, RoutedEventArgs e) => Persist();

    private void OnAddRunning(object sender, RoutedEventArgs e)
    {
        var running = ProcessNames.RunningWithWindows();
        if (running.Count == 0)
        {
            System.Windows.MessageBox.Show(this, "没有找到带窗口的程序。", "Parry", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var pick = new Window
        {
            Title = "正在运行的程序",
            Owner = this,
            Width = 360,
            Height = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Background,
            FontFamily = FontFamily,
            FontSize = FontSize
        };
        var list = new System.Windows.Controls.ListBox { Margin = new Thickness(12), DisplayMemberPath = "Label", ItemsSource = running };
        var add = new System.Windows.Controls.Button { Content = "添加", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new System.Windows.Controls.Button { Content = "取消", Width = 80, Height = 30, IsCancel = true };
        var bar = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12)
        };
        bar.Children.Add(add);
        bar.Children.Add(cancel);
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom);
        root.Children.Add(bar);
        root.Children.Add(list);
        pick.Content = root;
        add.Click += (_, _) => pick.DialogResult = list.SelectedItem is not null;
        list.MouseDoubleClick += (_, _) =>
        {
            if (list.SelectedItem is not null)
                pick.DialogResult = true;
        };
        if (pick.ShowDialog() == true && list.SelectedItem is AppRule rule)
            AddRule(rule);
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "程序 (*.exe)|*.exe",
            Title = "选择程序"
        };
        if (dialog.ShowDialog(this) == true)
            AddRule(ProcessNames.FromPath(dialog.FileName));
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (AppList.SelectedItem is AppRule rule)
        {
            _apps.Remove(rule);
            Persist();
        }
    }

    private void AddRule(AppRule rule)
    {
        var name = AppSettings.Normalize(rule.ProcessName);
        if (string.IsNullOrWhiteSpace(name))
            return;
        if (_apps.Any(a => string.Equals(AppSettings.Normalize(a.ProcessName), name, StringComparison.OrdinalIgnoreCase)))
            return;
        rule.ProcessName = name;
        _apps.Add(rule);
        Persist();
        AppList.SelectedItem = rule;
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();

    private static string GetVersion()
    {
        var info = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? typeof(App).Assembly.GetName().Version?.ToString(3)
                   ?? "?";
        var plus = info.IndexOf('+');
        return plus > 0 ? info[..plus] : info;
    }
}
