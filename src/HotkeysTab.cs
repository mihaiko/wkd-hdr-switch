// "Hotkeys" tab in Settings: ListView of bindings + Add/Edit/Remove.

namespace WkdHdrSwitch;

public sealed class HotkeysTab : UserControl
{
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
    };
    private readonly Button _add    = new() { Text = "Add...",   Width = 90 };
    private readonly Button _edit   = new() { Text = "Edit...",  Width = 90 };
    private readonly Button _remove = new() { Text = "Remove",   Width = 90 };

    private readonly List<HotkeyBinding> _bindings;
    private readonly Func<IReadOnlyList<MonitorInfo>> _monitorsProvider;
    private readonly Func<string, string> _aliasOf;

    public HotkeysTab(
        IReadOnlyList<HotkeyBinding> initial,
        Func<IReadOnlyList<MonitorInfo>> monitorsProvider,
        Func<string, string> aliasOf)
    {
        _bindings = initial.Select(b => b.Clone()).ToList();
        _monitorsProvider = monitorsProvider;
        _aliasOf = aliasOf;

        _list.Columns.Add("Name",     180);
        _list.Columns.Add("Shortcut", 140);
        _list.Columns.Add("Type",      70);
        _list.Columns.Add("Effect",   260);

        _add.Click    += (_, _) => OnAdd();
        _edit.Click   += (_, _) => OnEdit();
        _remove.Click += (_, _) => OnRemove();
        _list.DoubleClick += (_, _) => OnEdit();

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true, Padding = new Padding(0, 8, 0, 0),
        };
        bottom.Controls.Add(_add);
        bottom.Controls.Add(_edit);
        bottom.Controls.Add(_remove);

        Controls.Add(_list);
        Controls.Add(bottom);

        Repopulate();
    }

    public IReadOnlyList<HotkeyBinding> CurrentBindings => _bindings;

    // Connected monitors plus the ones this hotkey uses that are off right now,
    // so editing a hotkey doesn't drop them.
    private IReadOnlyList<MonitorInfo> MonitorsFor(HotkeyBinding b)
    {
        var monitors = _monitorsProvider();
        var off = b.TargetDevicePaths
            .Concat(b.PresetEntries.Select(e => e.DevicePath))
            .Distinct()
            .Where(path => monitors.All(m => m.DevicePath != path))
            .Select(path => new MonitorInfo(
                FriendlyName : $"{_aliasOf(path)} (disconnected)".Trim(),
                Alias        : "",
                AdapterId    : default,
                TargetId     : 0,
                SupportsHdr  : true,
                IsHdrEnabled : false,
                DevicePath   : path));
        return monitors.Concat(off).ToList();
    }

    private void Repopulate()
    {
        _list.Items.Clear();
        foreach (var b in _bindings)
        {
            var (typeText, effectText) = DescribeBinding(b, MonitorsFor(b));
            var item = new ListViewItem(new[]
            {
                b.Name,
                b.ShortcutDisplay,
                typeText,
                effectText,
            }) { Tag = b };
            _list.Items.Add(item);
        }
    }

    private static (string typeText, string effectText) DescribeBinding(HotkeyBinding b, IReadOnlyList<MonitorInfo> monitors)
    {
        string LabelOf(string devicePath) =>
            monitors.FirstOrDefault(m => m.DevicePath == devicePath)?.DisplayLabel
            ?? "(disconnected)";

        if (b.Kind == BindingKind.Action)
        {
            var targets = string.Join(", ", b.TargetDevicePaths.Select(LabelOf));
            return ("Action", $"{b.Action} -> {targets}");
        }
        else
        {
            var entries = string.Join(", ", b.PresetEntries
                .Select(e => $"{LabelOf(e.DevicePath)}={(e.On ? "On" : "Off")}"));
            return ("Preset", entries);
        }
    }

    private void OnAdd()
    {
        var draft = new HotkeyBinding { Name = "New hotkey", Action = HdrAction.Toggle, Kind = BindingKind.Action };
        using var dlg = new HotkeyEditDialog(draft, _monitorsProvider(), _bindings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _bindings.Add(dlg.Result);
            Repopulate();
        }
    }

    private void OnEdit()
    {
        if (_list.SelectedItems.Count == 0) return;
        var existing = (HotkeyBinding)_list.SelectedItems[0].Tag!;
        using var dlg = new HotkeyEditDialog(existing, MonitorsFor(existing), _bindings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            int idx = _bindings.FindIndex(b => b.Id == existing.Id);
            if (idx >= 0) _bindings[idx] = dlg.Result;
            Repopulate();
        }
    }

    private void OnRemove()
    {
        if (_list.SelectedItems.Count == 0) return;
        var existing = (HotkeyBinding)_list.SelectedItems[0].Tag!;
        _bindings.RemoveAll(b => b.Id == existing.Id);
        Repopulate();
    }
}
