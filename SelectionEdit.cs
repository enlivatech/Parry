using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Parry;

internal static class SelectionEdit
{
    public static void Cut(string text, AutomationElement? element, TextPatternRange? range)
    {
        try
        {
            ClipboardText.SetText(text);
        }
        catch
        {
        }

        if (element is not null && range is not null && TryRemoveRange(element, range))
            return;

        try
        {
            range?.Select();
        }
        catch
        {
        }

        NativeMethods.SendCtrlKey('X');
    }

    private static bool TryRemoveRange(AutomationElement element, TextPatternRange range)
    {
        try
        {
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out var tpRaw) || tpRaw is not TextPattern text)
                return false;
            if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out var vpRaw) || vpRaw is not ValuePattern value)
                return false;
            if (value.Current.IsReadOnly)
                return false;

            var selected = range.GetText(-1) ?? "";
            if (selected.Length == 0)
                return false;

            var prefixRange = text.DocumentRange.Clone();
            prefixRange.MoveEndpointByRange(TextPatternRangeEndpoint.End, range, TextPatternRangeEndpoint.Start);
            var prefix = prefixRange.GetText(-1) ?? "";
            var full = value.Current.Value ?? "";
            if (!TryRemove(full, prefix, selected, out var next))
                return false;

            value.SetValue(next);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryRemove(string full, string prefix, string selected, out string next)
    {
        if (TryRemoveExact(full, prefix, selected, out next))
            return true;

        var fullN = Normalize(full);
        var prefixN = Normalize(prefix);
        var selectedN = Normalize(selected);
        if (!TryRemoveExact(fullN, prefixN, selectedN, out var nextN))
            return false;

        next = full.Contains("\r\n") ? nextN.Replace("\n", "\r\n") : nextN;
        return true;
    }

    private static bool TryRemoveExact(string full, string prefix, string selected, out string next)
    {
        next = full;
        if (prefix.Length + selected.Length <= full.Length
            && full.StartsWith(prefix, StringComparison.Ordinal)
            && string.CompareOrdinal(full, prefix.Length, selected, 0, selected.Length) == 0)
        {
            next = full.Remove(prefix.Length, selected.Length);
            return true;
        }

        return false;
    }

    private static string Normalize(string value) =>
        value.Replace("\r\n", "\n").Replace('\r', '\n');
}
