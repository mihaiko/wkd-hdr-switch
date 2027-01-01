using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WkdHdrSwitch;

public sealed class TrayContext : ApplicationContext
{
    private const int VerifyDelayMs = 1500;

    // NotifyIcon's built-in right-click auto-show has a foreground-window bug
    // where the first menu show per session gets dismissed because the process
    // isn't the active window. Calling the internal ShowContextMenu does the
    // SetForegroundWindow dance properly, so we use that for both buttons.
    private static readonly MethodInfo? _showContextMenu = typeof(NotifyIcon).GetMethod(
        "ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly NotifyIcon       _tray;
    private readonly ContextMenuStrip _menu;
    private readonly MessageWindow    _msgWindow;
    private readonly HotkeyManager    _hotkeys;
    private readonly System.Windows.Forms.Timer _refreshDebounce;

    private AppSettings _settings;
    private List<MonitorInfo> _monitors = new();

    private readonly HashSet<Guid> _inFlightHotkeys = new();
    private readonly Dictionary<string, System.Windows.Forms.Timer> _pendingVerifies = new();
    private bool _disposed;

    public TrayContext()
    {
        _settings = SettingsStore.Load();

        _menu = new ContextMenuStrip();
        _menu.Opening += (_, e) =>
        {
            RebuildMenu();
            // WinForms cancels opening a menu that was empty before this event,
            // which made the first left click after every start do nothing.
            e.Cancel = false;
        };

        _tray = new NotifyIcon
        {
            Icon = BuildTrayIcon(),
            Text = "WKD HDR Switch",
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _tray.MouseClick += OnTrayClick;

        _msgWindow = new MessageWindow();
        _msgWindow.DisplayChanged += DebounceRefresh;

        _hotkeys = new HotkeyManager(_msgWindow);
        _hotkeys.Triggered += OnHotkeyTriggered;
        _hotkeys.BindingFailed += (b, msg) =>
            ShowBalloon($"Hotkey '{b.Name}' not registered", msg, ToolTipIcon.Warning);

        _refreshDebounce = new System.Windows.Forms.Timer { Interval = 250 };
        _refreshDebounce.Tick += (_, _) =>
        {
            _refreshDebounce.Stop();
            RefreshMonitors();
        };

        RefreshMonitors();
        _hotkeys.ApplyBindings(_settings.Hotkeys);
    }

    private void DebounceRefresh()
    {
        _refreshDebounce.Stop();
        _refreshDebounce.Start();
    }

    private void RefreshMonitors()
    {
        var found = DisplayHdr.EnumerateMonitors();
        if (MonitorMatcher.Relink(_settings, found) && !SettingsStore.LoadFailed)
        {
            try { SettingsStore.Save(_settings); }
            catch (Exception ex) { DisplayHdr.Log($"Settings not saved after a monitor change: {ex.Message}"); }
        }
        _monitors = DisplayHdr.Arrange(found, _settings.MonitorAliases, _settings.MonitorOrder).ToList();
    }

    private void OnTrayClick(object? sender, MouseEventArgs e)
    {
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right)) return;

        if (_showContextMenu is not null)
            _showContextMenu.Invoke(_tray, null);
        else
            _menu.Show(Cursor.Position);
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();
        RefreshMonitors();

        if (_monitors.Count == 0)
        {
            _menu.Items.Add(new ToolStripMenuItem("No monitors detected") { Enabled = false });
        }
        else
        {
            foreach (var m in _monitors)
            {
                var label = m.SupportsHdr
                    ? $"{m.DisplayLabel} - HDR {(m.IsHdrEnabled ? "On" : "Off")}"
                    : $"{m.DisplayLabel} - HDR Off (no HDR support)";
                var item = new ToolStripMenuItem(label)
                {
                    Checked = m.SupportsHdr && m.IsHdrEnabled,
                    Enabled = m.SupportsHdr,
                    Tag = m,
                };
                item.Click += OnMonitorMenuClick;
                _menu.Items.Add(item);
            }
        }

        _menu.Items.Add(new ToolStripSeparator());

        if (_settings.Hotkeys.Count > 0)
        {
            var sub = new ToolStripMenuItem("Run hotkey");
            foreach (var b in _settings.Hotkeys)
            {
                var entry = new ToolStripMenuItem($"{b.Name}  ({b.ShortcutDisplay})") { Tag = b };
                entry.Click += OnRunHotkeyClick;
                sub.DropDownItems.Add(entry);
            }
            _menu.Items.Add(sub);
            _menu.Items.Add(new ToolStripSeparator());
        }

        _menu.Items.Add("Refresh", null, (_, _) => RefreshMonitors());

        var autostart = new ToolStripMenuItem("Start with Windows")
        {
            Checked = Autostart.IsEnabled(),
            CheckOnClick = false,
        };
        autostart.Click += (_, _) => Autostart.SetEnabled(!Autostart.IsEnabled());
        _menu.Items.Add(autostart);

        _menu.Items.Add("Settings...", null, (_, _) => OpenSettings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private async void OnMonitorMenuClick(object? sender, EventArgs e)
    {
        if (sender is not ToolStripMenuItem item || item.Tag is not MonitorInfo m) return;
        bool desired = !m.IsHdrEnabled;
        try
        {
            await Task.Run(() => DisplayHdr.SetHdrState(m, desired));
            if (_disposed) return;
            ScheduleStateVerify(m, desired);
        }
        catch (DisplayHdrException ex)
        {
            if (_disposed) return;
            ShowBalloon("HDR toggle failed", ex.Message, ToolTipIcon.Error);
        }
    }

    private void OnRunHotkeyClick(object? sender, EventArgs e)
    {
        if (sender is ToolStripMenuItem item && item.Tag is HotkeyBinding b)
            OnHotkeyTriggered(b);
    }

    private void ScheduleStateVerify(MonitorInfo monitor, bool desired)
    {
        // Only one pending verify per monitor; later ones replace earlier.
        if (_pendingVerifies.TryGetValue(monitor.DevicePath, out var existing))
        {
            existing.Stop();
            existing.Dispose();
        }
        var t = new System.Windows.Forms.Timer { Interval = VerifyDelayMs };
        _pendingVerifies[monitor.DevicePath] = t;
        t.Tick += (_, _) =>
        {
            t.Stop();
            t.Dispose();
            if (_disposed) return;
            if (_pendingVerifies.TryGetValue(monitor.DevicePath, out var reg) && reg == t)
                _pendingVerifies.Remove(monitor.DevicePath);
            RefreshMonitors();
            var still = _monitors.FirstOrDefault(x => x.DevicePath == monitor.DevicePath);
            if (still is not null && still.IsHdrEnabled != desired)
            {
                ShowBalloon("HDR didn't activate",
                    $"HDR didn't change on {monitor.DisplayLabel}. Check the display mode (resolution/refresh).",
                    ToolTipIcon.Warning);
            }
        };
        t.Start();
    }

    private async void OnHotkeyTriggered(HotkeyBinding b)
    {
        // Drop repeat presses while the previous one is still applying. With
        // Toggle especially, two near-simultaneous presses both see the same
        // pre-toggle state and end up no-oping.
        if (!_inFlightHotkeys.Add(b.Id)) return;
        try
        {
            RefreshMonitors();

            var workItems = new List<(MonitorInfo m, bool desired)>();
            int missed = 0;

            if (b.Kind == BindingKind.Action)
            {
                foreach (var dp in b.TargetDevicePaths)
                {
                    var m = _monitors.FirstOrDefault(x => x.DevicePath == dp);
                    if (m is null || !m.SupportsHdr) { missed++; continue; }
                    bool desired = b.Action switch
                    {
                        HdrAction.On     => true,
                        HdrAction.Off    => false,
                        HdrAction.Toggle => !m.IsHdrEnabled,
                        _ => m.IsHdrEnabled,
                    };
                    workItems.Add((m, desired));
                }
            }
            else
            {
                foreach (var entry in b.PresetEntries)
                {
                    var m = _monitors.FirstOrDefault(x => x.DevicePath == entry.DevicePath);
                    if (m is null || !m.SupportsHdr) { missed++; continue; }
                    workItems.Add((m, entry.On));
                }
            }

            var failures = new List<string>();
            foreach (var (m, desired) in workItems)
            {
                if (desired == m.IsHdrEnabled) continue;
                try
                {
                    await Task.Run(() => DisplayHdr.SetHdrState(m, desired));
                    if (_disposed) return;
                    ScheduleStateVerify(m, desired);
                }
                catch (DisplayHdrException ex)
                {
                    failures.Add($"{m.DisplayLabel}: {ex.Message}");
                }
            }

            if (_disposed) return;
            if (failures.Count > 0)
            {
                ShowBalloon($"Hotkey '{b.Name}'",
                    string.Join(Environment.NewLine, failures), ToolTipIcon.Error);
            }
            if (missed > 0)
            {
                ShowBalloon($"Hotkey '{b.Name}'",
                    $"{missed} target(s) not connected or HDR-incapable.", ToolTipIcon.Info);
            }
        }
        finally
        {
            _inFlightHotkeys.Remove(b.Id);
        }
    }

    private void OpenSettings()
    {
        using var dlg = new SettingsForm(_settings);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            _settings = dlg.Result;
            try
            {
                SettingsStore.Save(_settings);
            }
            catch (Exception ex)
            {
                ShowBalloon("Settings not saved",
                    $"Couldn't write settings.json: {ex.Message}", ToolTipIcon.Error);
            }
            RefreshMonitors();
            _hotkeys.ApplyBindings(_settings.Hotkeys);
        }
    }

    private void ShowBalloon(string title, string text, ToolTipIcon icon)
    {
        _tray.BalloonTipTitle = title;
        _tray.BalloonTipText  = text;
        _tray.BalloonTipIcon  = icon;
        _tray.ShowBalloonTip(3500);
    }

    private static Icon BuildTrayIcon()
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using var bg = new SolidBrush(Color.FromArgb(0xFF, 0x10, 0x73, 0xC8));
            g.FillRectangle(bg, 1, 1, size - 2, size - 2);

            using var fg = new SolidBrush(Color.White);
            using var font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString("HDR", font, fg, new RectangleF(0, 0, size, size), sf);
        }
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Set the flag first so any in-flight async continuations short-
            // circuit before they touch disposed UI.
            _disposed = true;
            _refreshDebounce.Stop();
            _refreshDebounce.Dispose();
            foreach (var t in _pendingVerifies.Values)
            {
                t.Stop();
                t.Dispose();
            }
            _pendingVerifies.Clear();
            _hotkeys.Dispose();
            _msgWindow.Dispose();
            _tray.Visible = false;
            _tray.Icon?.Dispose();
            _tray.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
