// Domain types for hotkey bindings. The Kind discriminator picks which set of
// fields is in use:
//   Action  : Action + TargetDevicePaths
//   Preset  : PresetEntries

using System.Text.Json.Serialization;

namespace WkdHdrSwitch;

public enum HdrAction { On, Off, Toggle }

public enum BindingKind { Action, Preset }

public sealed class PresetEntry
{
    public string DevicePath { get; set; } = "";
    public bool   On         { get; set; }
}

public sealed class HotkeyBinding
{
    public Guid       Id        { get; init; } = Guid.NewGuid();
    public string     Name      { get; set; } = "";
    public Keys       Modifiers { get; set; }
    public Keys       Key       { get; set; }
    public BindingKind Kind     { get; set; } = BindingKind.Action;

    public HdrAction     Action            { get; set; }
    public List<string>  TargetDevicePaths { get; set; } = new();

    public List<PresetEntry> PresetEntries { get; set; } = new();

    [JsonIgnore]
    public string ShortcutDisplay => HotkeyShortcut.Format(Modifiers, Key);

    public bool IsValid
    {
        get
        {
            // Modifiers must contain a real modifier flag. Just checking
            // != Keys.None lets values like Keys.Tab through.
            const Keys ModifierMask = Keys.Control | Keys.Alt | Keys.Shift | Keys.LWin | Keys.RWin;
            if (Key == Keys.None || (Modifiers & ModifierMask) == Keys.None) return false;
            return Kind switch
            {
                BindingKind.Action => TargetDevicePaths.Count > 0,
                BindingKind.Preset => PresetEntries.Count > 0,
                _ => false,
            };
        }
    }

    public HotkeyBinding Clone() => new()
    {
        Id        = Id,
        Name      = Name,
        Modifiers = Modifiers,
        Key       = Key,
        Kind      = Kind,
        Action    = Action,
        TargetDevicePaths = new List<string>(TargetDevicePaths),
        PresetEntries     = PresetEntries.Select(e => new PresetEntry { DevicePath = e.DevicePath, On = e.On }).ToList(),
    };
}

public static class HotkeyShortcut
{
    public static string Format(Keys modifiers, Keys key)
    {
        if (key == Keys.None) return "(none)";
        var parts = new List<string>(4);
        if ((modifiers & Keys.Control) != 0) parts.Add("Ctrl");
        if ((modifiers & Keys.Alt)     != 0) parts.Add("Alt");
        if ((modifiers & Keys.Shift)   != 0) parts.Add("Shift");
        if ((modifiers & Keys.LWin)    != 0 || (modifiers & Keys.RWin) != 0) parts.Add("Win");
        parts.Add(FormatKey(key));
        return string.Join("+", parts);
    }

    private static string FormatKey(Keys key) => key switch
    {
        >= Keys.D0 and <= Keys.D9 => ((int)key - (int)Keys.D0).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "Num" + ((int)key - (int)Keys.NumPad0),
        Keys.Oemtilde         => "`",
        Keys.OemMinus         => "-",
        Keys.Oemplus          => "=",
        Keys.OemOpenBrackets  => "[",
        Keys.OemCloseBrackets => "]",
        Keys.OemPipe          => "\\",
        Keys.OemSemicolon     => ";",
        Keys.OemQuotes        => "'",
        Keys.Oemcomma         => ",",
        Keys.OemPeriod        => ".",
        Keys.OemQuestion      => "/",
        // Shares its value with Oem102, and ToString() picks a different one of
        // the two names on .NET 8 and .NET 10. Keep the label from 0.1.0.
        Keys.OemBackslash     => "OemBackslash",
        _ => key.ToString(),
    };

    public static uint ToWin32Modifiers(Keys modifiers)
    {
        uint mod = 0;
        if ((modifiers & Keys.Control) != 0) mod |= NativeMethods.MOD_CONTROL;
        if ((modifiers & Keys.Alt)     != 0) mod |= NativeMethods.MOD_ALT;
        if ((modifiers & Keys.Shift)   != 0) mod |= NativeMethods.MOD_SHIFT;
        if ((modifiers & Keys.LWin) != 0 || (modifiers & Keys.RWin) != 0) mod |= NativeMethods.MOD_WIN;
        return mod | NativeMethods.MOD_NOREPEAT;
    }
}
