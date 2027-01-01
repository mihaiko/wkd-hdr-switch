// Finds a monitor again after Windows gave it a new device path.
//
// Names, order and hotkey targets are stored by device path, and that path
// also holds the graphics card instance and the output number. A driver
// update, another graphics card or a swapped cable changes it. Relink moves
// the stored data to the new path, using the model (part of the path) and the
// serial number from the monitor's EDID.
//
// It never picks between two monitors it can't tell apart, because a wrong
// pick would switch HDR on the wrong screen.

using Microsoft.Win32;

namespace WkdHdrSwitch;

public sealed class KnownMonitor
{
    public string DevicePath { get; set; } = "";
    public string Serial     { get; set; } = "";
}

public static class MonitorMatcher
{
    private const string PathPrefix = @"\\?\DISPLAY#";
    private const string MovedSuffix = "#moved";

    // Returns true when settings changed and should be saved.
    public static bool Relink(AppSettings s, IReadOnlyList<MonitorInfo> connected)
    {
        var now = connected.Where(m => ModelOf(m.DevicePath) is not null)
                           .DistinctBy(m => m.DevicePath).ToList();

        // Usual case: every monitor is where it was last time.
        if (now.All(m => s.KnownMonitors.Any(k =>
                k.DevicePath == m.DevicePath && (m.Serial == "" || m.Serial == k.Serial))))
            return false;

        var saved = SavedPaths(s);
        var moves = new Dictionary<string, string>(); // stored path -> current path
        var placed = new HashSet<string>();           // current paths that have their data

        // 1. Same model and serial number, as long as only one monitor has them.
        foreach (var m in now.Where(m => m.Serial != ""))
        {
            bool IsSame(string path, string serial) => serial == m.Serial && SameModel(path, m.DevicePath);

            if (now.Count(x => IsSame(x.DevicePath, x.Serial)) != 1) continue;
            var known = s.KnownMonitors.Where(k => IsSame(k.DevicePath, k.Serial)).ToList();
            if (known.Count != 1) continue;
            moves[known[0].DevicePath] = m.DevicePath;
            placed.Add(m.DevicePath);
        }

        // 2. Same path, unless that data just went to another monitor.
        foreach (var m in now)
        {
            if (placed.Contains(m.DevicePath) || !saved.Contains(m.DevicePath)) continue;
            if (moves.TryAdd(m.DevicePath, m.DevicePath)) placed.Add(m.DevicePath);
        }

        // 3. Settings from 0.1.0 have no serial numbers. Go by model alone when
        //    there is exactly one stored and one connected monitor of it, and
        //    the new path has no name or hotkey of its own yet.
        foreach (var m in now)
        {
            if (s.KnownMonitors.Any(k => k.DevicePath == m.DevicePath)) continue;
            if (moves.Any(x => x.Value == m.DevicePath && x.Key != m.DevicePath)) continue;
            if (HasNameOrHotkey(s, m.DevicePath)) continue;
            if (now.Count(x => SameModel(x.DevicePath, m.DevicePath)) != 1) continue;

            var others = saved.Where(p => p != m.DevicePath && SameModel(p, m.DevicePath)).ToList();
            if (others.Count != 1) continue;
            var otherSerial = s.KnownMonitors.FirstOrDefault(k => k.DevicePath == others[0])?.Serial ?? "";
            if (otherSerial != "" && m.Serial != "") continue;
            moves[others[0]] = m.DevicePath;
        }

        // A path now used by another monitor: keep the absent one's data aside
        // until it shows up again.
        foreach (var m in now)
        {
            if (!saved.Contains(m.DevicePath) || moves.ContainsKey(m.DevicePath)) continue;
            var aside = m.DevicePath + MovedSuffix;
            while (saved.Contains(aside)) aside += MovedSuffix;
            moves[m.DevicePath] = aside;
        }

        Apply(s, moves);

        foreach (var m in now)
        {
            var known = s.KnownMonitors.FirstOrDefault(k => k.DevicePath == m.DevicePath);
            if (known is null)
                s.KnownMonitors.Add(new KnownMonitor { DevicePath = m.DevicePath, Serial = m.Serial });
            else if (m.Serial != "")
                known.Serial = m.Serial;
        }

        foreach (var (from, to) in moves)
            if (from != to) DisplayHdr.Log($"Monitor path changed: {from} -> {to}");
        return true;
    }

    // Puts the connected monitors into the stored order without dropping the
    // ones that are switched off right now.
    public static List<string> MergeOrder(IReadOnlyList<string> stored, IReadOnlyList<string> connected)
    {
        var next = new Queue<string>(connected);
        var isConnected = connected.ToHashSet();
        var merged = stored.Distinct().Select(p => isConnected.Contains(p) ? next.Dequeue() : p).ToList();
        merged.AddRange(next);
        return merged;
    }

    // Serial number from the monitor's EDID, or "" if Windows has none.
    public static string ReadSerial(string devicePath)
    {
        if (ModelOf(devicePath) is null) return "";
        var parts = devicePath.Split('#');
        if (parts.Length < 3) return "";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{parts[1]}\{parts[2]}\Device Parameters");
            return key?.GetValue("EDID") is byte[] edid ? SerialFromEdid(edid) : "";
        }
        catch
        {
            return "";
        }
    }

    // EDID has a 4-byte number and, on many monitors, a text serial too. Some
    // fill only one of them properly, so use both.
    public static string SerialFromEdid(byte[] edid)
    {
        if (edid.Length < 128) return "";
        var number = BitConverter.ToUInt32(edid, 12);
        var text = "";
        for (int at = 54; at <= 108; at += 18)
        {
            bool isSerialText = edid[at] == 0 && edid[at + 1] == 0 && edid[at + 2] == 0 && edid[at + 3] == 0xFF;
            if (!isSerialText) continue;
            text = System.Text.Encoding.ASCII.GetString(edid, at + 5, 13).Split('\n')[0].Trim('\0', ' ', '\r');
            break;
        }
        return number == 0 && text == "" ? "" : $"{number:X8}-{text}";
    }

    private static void Apply(AppSettings s, Dictionary<string, string> moves)
    {
        string To(string path) => moves.TryGetValue(path, out var to) ? to : path;
        bool Stays(string path) => To(path) == path;

        // When two stored paths end up as one, the one that stays wins.
        var staying = s.MonitorOrder.Where(Stays).ToHashSet();
        s.MonitorOrder = s.MonitorOrder
            .Where(p => Stays(p) || !staying.Contains(To(p)))
            .Select(To).Distinct().ToList();

        var aliases = s.MonitorAliases.Where(a => Stays(a.Key)).ToDictionary(a => a.Key, a => a.Value);
        foreach (var (path, alias) in s.MonitorAliases)
            aliases.TryAdd(To(path), alias);
        s.MonitorAliases = aliases;

        foreach (var b in s.Hotkeys)
        {
            b.TargetDevicePaths = b.TargetDevicePaths.Select(To).Distinct().ToList();
            foreach (var e in b.PresetEntries) e.DevicePath = To(e.DevicePath);
            b.PresetEntries = b.PresetEntries.DistinctBy(e => e.DevicePath).ToList();
        }

        // Nothing to recognise a set-aside monitor by: no point in keeping it.
        s.KnownMonitors.RemoveAll(k => k.Serial == "" && To(k.DevicePath).EndsWith(MovedSuffix));
        foreach (var k in s.KnownMonitors) k.DevicePath = To(k.DevicePath);
        s.KnownMonitors = s.KnownMonitors.DistinctBy(k => k.DevicePath).ToList();
    }

    private static HashSet<string> SavedPaths(AppSettings s) =>
        s.MonitorOrder
            .Concat(s.MonitorAliases.Keys)
            .Concat(s.Hotkeys.SelectMany(b => b.TargetDevicePaths))
            .Concat(s.Hotkeys.SelectMany(b => b.PresetEntries).Select(e => e.DevicePath))
            .Concat(s.KnownMonitors.Select(k => k.DevicePath))
            .ToHashSet();

    private static bool HasNameOrHotkey(AppSettings s, string path) =>
        s.MonitorAliases.ContainsKey(path)
        || s.Hotkeys.Any(b => b.TargetDevicePaths.Contains(path)
                              || b.PresetEntries.Any(e => e.DevicePath == path));

    private static bool SameModel(string a, string b) =>
        ModelOf(a) is { } model && string.Equals(model, ModelOf(b), StringComparison.OrdinalIgnoreCase);

    // "\\?\DISPLAY#DELA179#5&..." -> "DELA179". Null for Windows' stand-in
    // monitor, which can be any screen.
    private static string? ModelOf(string path)
    {
        if (!path.StartsWith(PathPrefix, StringComparison.OrdinalIgnoreCase)) return null;
        var model = path[PathPrefix.Length..].Split('#')[0];
        return model == "" || model.Equals("Default_Monitor", StringComparison.OrdinalIgnoreCase) ? null : model;
    }
}
