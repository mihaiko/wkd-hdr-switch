using System.Diagnostics;

namespace WkdHdrSwitch;

public sealed class HotkeyEditDialog : Form
{
    private const string ShortcutPlaceholder = "Click here, then press your shortcut";

    private readonly TextBox _nameBox      = new() { Width = 320 };
    private readonly TextBox _shortcutBox  = new() { Width = 320, ReadOnly = true, Cursor = Cursors.IBeam };

    private readonly RadioButton _kindActionRadio = new() { Text = "Action  (apply one On/Off/Toggle to chosen monitors)", AutoSize = true, Checked = true };
    private readonly RadioButton _kindPresetRadio = new() { Text = "Preset  (set each monitor to a specific On or Off state)", AutoSize = true };

    private readonly Panel        _actionPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
    private readonly RadioButton  _onRadio     = new() { Text = "Turn HDR On",  AutoSize = true };
    private readonly RadioButton  _offRadio    = new() { Text = "Turn HDR Off", AutoSize = true };
    private readonly RadioButton  _toggleRadio = new() { Text = "Toggle HDR",   AutoSize = true, Checked = true };
    private readonly CheckedListBox _actionTargets = new() { Width = 380, Height = 130, CheckOnClick = true };

    private readonly Panel _presetPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Visible = false };
    private readonly TableLayoutPanel _presetGrid = new()
    {
        ColumnCount = 4, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(0), Margin = new Padding(0),
    };
    private readonly List<PresetRow> _presetRows = new();

    private readonly Label  _error  = new() { AutoSize = true, ForeColor = Color.Firebrick, MaximumSize = new Size(540, 0) };
    private readonly Button _ok     = new() { Text = "OK",     DialogResult = DialogResult.None,   Width = 90 };
    private readonly Button _cancel = new() { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };

    private Keys _capturedModifiers = Keys.None;
    private Keys _capturedKey       = Keys.None;
    private readonly IReadOnlyList<MonitorInfo> _monitors;
    private readonly IReadOnlyList<HotkeyBinding> _otherBindings;

    public HotkeyBinding Result { get; private set; }

    public HotkeyEditDialog(
        HotkeyBinding binding,
        IReadOnlyList<MonitorInfo> currentMonitors,
        IReadOnlyList<HotkeyBinding> allBindings)
    {
        Text = "Edit hotkey";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Padding = new Padding(12);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AcceptButton = _ok;
        CancelButton = _cancel;

        _monitors      = currentMonitors;
        _otherBindings = allBindings.Where(b => b.Id != binding.Id).ToList();

        Result = binding.Clone();

        _nameBox.Text = binding.Name;
        _capturedModifiers = binding.Modifiers;
        _capturedKey       = binding.Key;

        _kindActionRadio.Checked = binding.Kind == BindingKind.Action;
        _kindPresetRadio.Checked = binding.Kind == BindingKind.Preset;
        _onRadio.Checked     = binding.Action == HdrAction.On;
        _offRadio.Checked    = binding.Action == HdrAction.Off;
        _toggleRadio.Checked = binding.Action == HdrAction.Toggle;

        BuildActionTargets(binding.TargetDevicePaths);
        BuildPresetGrid(binding.PresetEntries);

        _kindActionRadio.CheckedChanged += (_, _) => UpdateModeVisibility();
        _kindPresetRadio.CheckedChanged += (_, _) => UpdateModeVisibility();

        WireShortcutBox();
        UpdateShortcutText();
        UpdateModeVisibility();

        BuildLayout();
    }

    private void BuildActionTargets(List<string> alreadyTargeted)
    {
        foreach (var m in _monitors)
        {
            var label = m.SupportsHdr
                ? m.DisplayLabel
                : $"{m.DisplayLabel}  (no HDR support)";
            _actionTargets.Items.Add(new MonitorListEntry(m, label),
                isChecked: m.SupportsHdr && alreadyTargeted.Contains(m.DevicePath));
        }
        _actionTargets.ItemCheck += (_, e) =>
        {
            if (_actionTargets.Items[e.Index] is MonitorListEntry me && !me.Monitor.SupportsHdr)
                e.NewValue = CheckState.Unchecked;
        };
    }

    private void BuildPresetGrid(List<PresetEntry> existing)
    {
        _presetGrid.ColumnCount = 3;
        _presetGrid.ColumnStyles.Clear();
        _presetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _presetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _presetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var bold = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold);
        _presetGrid.Controls.Add(new Label { Text = "Include",      AutoSize = true, Font = bold, Margin = new Padding(0, 4, 16, 6) }, 0, 0);
        _presetGrid.Controls.Add(new Label { Text = "Monitor",      AutoSize = true, Font = bold, Margin = new Padding(0, 4, 16, 6) }, 1, 0);
        _presetGrid.Controls.Add(new Label { Text = "Target state", AutoSize = true, Font = bold, Margin = new Padding(0, 4,  0, 6) }, 2, 0);

        for (int i = 0; i < _monitors.Count; i++)
        {
            var m = _monitors[i];
            var include = new CheckBox { AutoSize = true, Enabled = m.SupportsHdr, Margin = new Padding(0, 4, 16, 4) };
            var label   = new Label
            {
                Text = m.SupportsHdr ? m.DisplayLabel : $"{m.DisplayLabel}  (no HDR support)",
                AutoSize = true,
                ForeColor = m.SupportsHdr ? SystemColors.ControlText : SystemColors.GrayText,
                Margin = new Padding(0, 6, 16, 4),
            };

            // RadioButtons auto-group by their immediate parent. Putting both
            // in one FlowLayoutPanel per row keeps each row as its own group;
            // adding them straight to _presetGrid would group every row's
            // radios together.
            var rowRadios = new FlowLayoutPanel
            {
                AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false, Margin = new Padding(0),
            };
            var onRadio  = new RadioButton { Text = "On",  AutoSize = true, Margin = new Padding(0, 4, 16, 4) };
            var offRadio = new RadioButton { Text = "Off", AutoSize = true, Margin = new Padding(0, 4,  0, 4) };
            rowRadios.Controls.Add(onRadio);
            rowRadios.Controls.Add(offRadio);

            var prior = existing.FirstOrDefault(e => e.DevicePath == m.DevicePath);
            if (prior is not null && m.SupportsHdr)
            {
                include.Checked = true;
                onRadio.Checked  = prior.On;
                offRadio.Checked = !prior.On;
            }
            else
            {
                onRadio.Checked  = true;
                offRadio.Checked = false;
            }

            void SyncEnable()
            {
                bool on = include.Checked && m.SupportsHdr;
                onRadio.Enabled  = on;
                offRadio.Enabled = on;
            }
            include.CheckedChanged += (_, _) => SyncEnable();
            SyncEnable();

            int row = i + 1;
            _presetGrid.Controls.Add(include,   0, row);
            _presetGrid.Controls.Add(label,     1, row);
            _presetGrid.Controls.Add(rowRadios, 2, row);

            _presetRows.Add(new PresetRow(m, include, onRadio, offRadio));
        }
    }

    private void UpdateModeVisibility()
    {
        bool action = _kindActionRadio.Checked;
        _actionPanel.Visible = action;
        _presetPanel.Visible = !action;
    }

    private void WireShortcutBox()
    {
        _shortcutBox.KeyDown   += OnShortcutKeyDown;
        _shortcutBox.KeyPress  += (_, e) => e.Handled = true;
        _shortcutBox.GotFocus  += (_, _) =>
        {
            _shortcutBox.BackColor = Color.LightYellow;
            if (!HasCapturedShortcut()) _shortcutBox.Text = "";
        };
        _shortcutBox.LostFocus += (_, _) =>
        {
            _shortcutBox.BackColor = SystemColors.Window;
            UpdateShortcutText();
        };
    }

    private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Back or Keys.Delete)
        {
            _capturedModifiers = Keys.None;
            _capturedKey       = Keys.None;
            UpdateShortcutText();
            e.SuppressKeyPress = true;
            return;
        }

        // Tab navigates, Enter triggers OK, Escape triggers Cancel: don't
        // capture them and don't suppress them.
        if (e.KeyCode is Keys.Tab or Keys.Enter or Keys.Return or Keys.Escape) return;

        var modOnly = e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu
                      or Keys.LWin or Keys.RWin
                      or Keys.LControlKey or Keys.RControlKey
                      or Keys.LShiftKey or Keys.RShiftKey;
        if (modOnly)
        {
            _capturedModifiers = e.Modifiers;
            _shortcutBox.Text  = ModifiersOnlyDisplay(_capturedModifiers);
            e.SuppressKeyPress = true;
            return;
        }

        _capturedModifiers = e.Modifiers;
        _capturedKey       = e.KeyCode;
        UpdateShortcutText();
        e.SuppressKeyPress = true;
    }

    private static string ModifiersOnlyDisplay(Keys mods)
    {
        var parts = new List<string>(4);
        if ((mods & Keys.Control) != 0) parts.Add("Ctrl");
        if ((mods & Keys.Alt)     != 0) parts.Add("Alt");
        if ((mods & Keys.Shift)   != 0) parts.Add("Shift");
        if ((mods & Keys.LWin) != 0 || (mods & Keys.RWin) != 0) parts.Add("Win");
        return parts.Count == 0 ? "" : string.Join("+", parts) + "+...";
    }

    private bool HasCapturedShortcut() => _capturedKey != Keys.None;

    private void UpdateShortcutText()
    {
        if (HasCapturedShortcut())
        {
            _shortcutBox.Text = HotkeyShortcut.Format(_capturedModifiers, _capturedKey);
            return;
        }
        _shortcutBox.Text = _shortcutBox.Focused ? "" : ShortcutPlaceholder;
    }

    private void BuildLayout()
    {
        var header = new TableLayoutPanel
        {
            ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            ColumnStyles = { new ColumnStyle(SizeType.AutoSize), new ColumnStyle(SizeType.AutoSize) },
        };
        header.Controls.Add(new Label { Text = "Name:",     AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        header.Controls.Add(_nameBox,                                                                       1, 0);
        header.Controls.Add(new Label { Text = "Shortcut:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        var shortcutCol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        shortcutCol.Controls.Add(_shortcutBox);
        shortcutCol.Controls.Add(new Label
        {
            Text = "At least one modifier (Ctrl, Alt, Shift, or Win) plus a key. Backspace clears.",
            AutoSize = true, ForeColor = SystemColors.GrayText,
        });
        header.Controls.Add(shortcutCol, 1, 1);

        var kindGroup = new GroupBox
        {
            Text = "Type", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top, Padding = new Padding(8, 6, 8, 8),
        };
        var kindFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill };
        kindFlow.Controls.Add(_kindActionRadio);
        kindFlow.Controls.Add(_kindPresetRadio);
        kindGroup.Controls.Add(kindFlow);

        var actionFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        actionFlow.Controls.Add(_onRadio);
        actionFlow.Controls.Add(_offRadio);
        actionFlow.Controls.Add(_toggleRadio);
        actionFlow.Controls.Add(new Label
        {
            Text = "Toggle flips each target independently.",
            AutoSize = true, ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 4, 0, 0),
        });
        var actionLay = new TableLayoutPanel
        {
            ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            ColumnStyles = { new ColumnStyle(SizeType.AutoSize), new ColumnStyle(SizeType.AutoSize) },
        };
        actionLay.Controls.Add(new Label { Text = "Action:",  AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        actionLay.Controls.Add(actionFlow,                                                                    1, 0);
        actionLay.Controls.Add(new Label { Text = "Targets:", AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top }, 0, 1);
        actionLay.Controls.Add(_actionTargets,                                                                                  1, 1);
        _actionPanel.Controls.Add(actionLay);

        var presetLay = new TableLayoutPanel
        {
            ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        presetLay.Controls.Add(new Label
        {
            Text = "Pick monitors to include and their target HDR state when this hotkey fires.",
            AutoSize = true, ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 0, 0, 6),
        }, 0, 0);
        presetLay.Controls.Add(_presetGrid, 0, 1);
        _presetPanel.Controls.Add(presetLay);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(_ok);
        buttons.Controls.Add(_cancel);
        _ok.Click += OnOkClick;

        var root = new TableLayoutPanel
        {
            ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        root.Controls.Add(header,        0, 0);
        root.Controls.Add(kindGroup,     0, 1);
        root.Controls.Add(_actionPanel,  0, 2);
        root.Controls.Add(_presetPanel,  0, 3);
        root.Controls.Add(_error,        0, 4);
        root.Controls.Add(buttons,       0, 5);
        Controls.Add(root);
    }

    private void OnOkClick(object? sender, EventArgs e)
    {
        _error.Text = "";

        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        { ShowError("Name is required."); return; }

        if (_capturedKey == Keys.None || _capturedModifiers == Keys.None)
        { ShowError("Pick a shortcut with at least one modifier (Ctrl, Alt, Shift, or Win) plus a key."); return; }

        var conflict = _otherBindings.FirstOrDefault(o =>
            o.Modifiers == _capturedModifiers &&
            o.Key       == _capturedKey);
        if (conflict is not null)
        {
            ShowError($"Shortcut '{HotkeyShortcut.Format(_capturedModifiers, _capturedKey)}' is already used by '{conflict.Name}'. Pick a different one or remove the other binding first.");
            return;
        }

        Result.Name      = _nameBox.Text.Trim();
        Result.Modifiers = _capturedModifiers;
        Result.Key       = _capturedKey;

        if (_kindActionRadio.Checked)
        {
            Result.Kind = BindingKind.Action;
            Result.Action = _onRadio.Checked  ? HdrAction.On
                          : _offRadio.Checked ? HdrAction.Off
                          : HdrAction.Toggle;
            var picked = new List<string>();
            foreach (var item in _actionTargets.CheckedItems)
                if (item is MonitorListEntry e2) picked.Add(e2.Monitor.DevicePath);
            if (picked.Count == 0) { ShowError("Pick at least one target monitor."); return; }
            Result.TargetDevicePaths = picked;
            Result.PresetEntries = new List<PresetEntry>();
        }
        else
        {
            Result.Kind = BindingKind.Preset;
            var entries = new List<PresetEntry>();
            foreach (var row in _presetRows)
            {
                if (!row.Include.Checked || !row.Monitor.SupportsHdr) continue;
                entries.Add(new PresetEntry
                {
                    DevicePath = row.Monitor.DevicePath,
                    On = row.OnRadio.Checked,
                });
            }
            if (entries.Count == 0) { ShowError("Include at least one monitor in the preset."); return; }
            Result.PresetEntries = entries;
            Result.TargetDevicePaths = new List<string>();
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowError(string msg)
    {
        _error.Text = msg;
        Debug.WriteLine($"HotkeyEditDialog validation: {msg}");
    }

    private sealed class MonitorListEntry
    {
        public MonitorInfo Monitor { get; }
        private readonly string _label;
        public MonitorListEntry(MonitorInfo m, string label) { Monitor = m; _label = label; }
        public override string ToString() => _label;
    }

    private sealed record PresetRow(MonitorInfo Monitor, CheckBox Include, RadioButton OnRadio, RadioButton OffRadio);
}
