// "Monitors" tab in Settings. Editable Alias column, Move-up / Move-down
// reorder buttons. Order applies everywhere (tray menu, hotkey target picker).

namespace WkdHdrSwitch;

public sealed class MonitorsTab : UserControl
{
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AutoGenerateColumns = false,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        BackgroundColor = SystemColors.Window,
        BorderStyle = BorderStyle.None,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        EditMode = DataGridViewEditMode.EditOnEnter,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
    };

    private readonly Button _moveUp   = new() { Text = "Move up",   Width = 110, Enabled = false };
    private readonly Button _moveDown = new() { Text = "Move down", Width = 110, Enabled = false };
    private readonly Button _refresh  = new() { Text = "Refresh",   Width = 100 };

    private List<MonitorInfo> _monitors = new();
    private Dictionary<string, string> _aliases;
    private IReadOnlyList<string> _storedOrder = Array.Empty<string>();

    public MonitorsTab(IReadOnlyDictionary<string, string> initialAliases, IReadOnlyList<string> initialOrder)
    {
        _aliases = new Dictionary<string, string>(initialAliases);

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Friendly", HeaderText = "Detected name",
            ReadOnly = true, Width = 220,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Alias", HeaderText = "Alias",
            Width = 160,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Hdr", HeaderText = "HDR",
            ReadOnly = true, Width = 60,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "State", HeaderText = "State",
            ReadOnly = true, Width = 80,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });

        _grid.CellValueChanged += OnCellValueChanged;
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.SelectionChanged += (_, _) => UpdateMoveButtons();

        _moveUp.Click   += (_, _) => MoveSelected(-1);
        _moveDown.Click += (_, _) => MoveSelected(+1);
        _refresh.Click  += (_, _) => Refresh(_aliases, CurrentOrder);

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true, Padding = new Padding(0, 8, 0, 0),
        };
        bottom.Controls.Add(_moveUp);
        bottom.Controls.Add(_moveDown);
        bottom.Controls.Add(_refresh);
        bottom.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Padding = new Padding(8, 6, 0, 0),
            Text = "Order and aliases persist per-monitor across replug.",
        });

        Controls.Add(_grid);
        Controls.Add(bottom);

        Refresh(_aliases, initialOrder);
    }

    public IReadOnlyDictionary<string, string> CurrentAliases => _aliases;
    public IReadOnlyList<MonitorInfo> CurrentMonitors => _monitors;
    public IReadOnlyList<string> CurrentOrder =>
        MonitorMatcher.MergeOrder(_storedOrder, _monitors.Select(m => m.DevicePath).ToList());

    public void Refresh(IReadOnlyDictionary<string, string> latestAliases, IReadOnlyList<string> latestOrder)
    {
        _aliases = new Dictionary<string, string>(latestAliases);
        _storedOrder = latestOrder.ToList();
        _monitors = DisplayHdr.EnumerateMonitors(_aliases, latestOrder).ToList();
        Populate();
    }

    private void Populate()
    {
        string? wasSelected = (_grid.CurrentRow?.Tag as string);
        _grid.Rows.Clear();
        foreach (var m in _monitors)
        {
            int idx = _grid.Rows.Add(
                m.FriendlyName,
                m.Alias,
                m.SupportsHdr ? "Yes" : "No",
                !m.SupportsHdr ? "-" : m.IsHdrEnabled ? "On" : "Off");
            _grid.Rows[idx].Tag = m.DevicePath;
            if (wasSelected is not null && m.DevicePath == wasSelected)
            {
                _grid.ClearSelection();
                _grid.Rows[idx].Selected = true;
                _grid.CurrentCell = _grid.Rows[idx].Cells[0];
            }
        }
        UpdateMoveButtons();
    }

    private void OnCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != _grid.Columns["Alias"]!.Index) return;
        var row = _grid.Rows[e.RowIndex];
        if (row.Tag is not string devicePath || string.IsNullOrEmpty(devicePath)) return;
        var newAlias = (row.Cells["Alias"].Value as string ?? "").Trim();
        if (string.IsNullOrEmpty(newAlias))
            _aliases.Remove(devicePath);
        else
            _aliases[devicePath] = newAlias;

        // Keep _monitors in sync so the alias is visible immediately.
        int idx = _monitors.FindIndex(m => m.DevicePath == devicePath);
        if (idx >= 0)
        {
            var m = _monitors[idx];
            _monitors[idx] = m with { Alias = newAlias };
        }
    }

    private void UpdateMoveButtons()
    {
        int row = _grid.CurrentRow?.Index ?? -1;
        _moveUp.Enabled   = row > 0;
        _moveDown.Enabled = row >= 0 && row < _grid.Rows.Count - 1;
    }

    private void MoveSelected(int delta)
    {
        int row = _grid.CurrentRow?.Index ?? -1;
        if (row < 0) return;
        int target = row + delta;
        if (target < 0 || target >= _monitors.Count) return;

        (_monitors[row], _monitors[target]) = (_monitors[target], _monitors[row]);
        Populate();
        if (target < _grid.Rows.Count)
        {
            _grid.ClearSelection();
            _grid.Rows[target].Selected = true;
            _grid.CurrentCell = _grid.Rows[target].Cells[0];
        }
    }
}
