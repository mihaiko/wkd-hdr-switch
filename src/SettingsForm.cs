// Tabbed Settings dialog. Holds in-memory copies of settings and only commits
// them to Result on Apply, so Cancel is a true revert.

using System.Diagnostics;

namespace WkdHdrSwitch;

public sealed class SettingsForm : Form
{
    private readonly MonitorsTab _monitorsTab;
    private readonly HotkeysTab  _hotkeysTab;

    public AppSettings Result { get; }

    public SettingsForm(AppSettings current)
    {
        Text = "WKD HDR Switch - Settings";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(680, 500);
        MinimumSize = new Size(560, 420);

        Result = new AppSettings
        {
            SchemaVersion  = current.SchemaVersion,
            MonitorOrder   = new List<string>(current.MonitorOrder),
            MonitorAliases = new Dictionary<string, string>(current.MonitorAliases),
            Hotkeys        = current.Hotkeys.Select(b => b.Clone()).ToList(),
            KnownMonitors  = current.KnownMonitors
                .Select(k => new KnownMonitor { DevicePath = k.DevicePath, Serial = k.Serial }).ToList(),
        };

        _monitorsTab = new MonitorsTab(Result.MonitorAliases, Result.MonitorOrder) { Dock = DockStyle.Fill };
        _hotkeysTab  = new HotkeysTab(Result.Hotkeys, () => _monitorsTab.CurrentMonitors,
                                      path => _monitorsTab.CurrentAliases.GetValueOrDefault(path, ""))
                        { Dock = DockStyle.Fill };

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var monitorsPage = new TabPage("Monitors") { Padding = new Padding(8) };
        var hotkeysPage  = new TabPage("Hotkeys")  { Padding = new Padding(8) };
        var aboutPage    = new TabPage("About")    { Padding = new Padding(8) };
        monitorsPage.Controls.Add(_monitorsTab);
        hotkeysPage.Controls.Add(_hotkeysTab);
        aboutPage.Controls.Add(BuildAboutPanel());
        tabs.TabPages.Add(monitorsPage);
        tabs.TabPages.Add(hotkeysPage);
        tabs.TabPages.Add(aboutPage);

        var apply = new Button { Text = "Apply",  DialogResult = DialogResult.OK,     Width = 100 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 100 };
        apply.Click += (_, _) =>
        {
            Result.MonitorAliases = new Dictionary<string, string>(_monitorsTab.CurrentAliases);
            Result.MonitorOrder   = new List<string>(_monitorsTab.CurrentOrder);
            Result.Hotkeys        = _hotkeysTab.CurrentBindings.ToList();
        };
        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true, Padding = new Padding(8),
        };
        bottom.Controls.Add(apply);
        bottom.Controls.Add(cancel);

        Controls.Add(tabs);
        Controls.Add(bottom);
        AcceptButton = apply;
        CancelButton = cancel;
    }

    private static Control BuildAboutPanel()
    {
        var lay = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, AutoSize = true,
        };
        lay.Controls.Add(new Label
        {
            Text = "WKD HDR Switch",
            Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 14, FontStyle.Bold),
            AutoSize = true,
        });
        lay.Controls.Add(new Label
        {
            Text = $"Version {typeof(SettingsForm).Assembly.GetName().Version}",
            AutoSize = true,
        });
        lay.Controls.Add(new Label
        {
            Text = "Per-monitor HDR toggle for Windows 11.",
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
        });
        lay.Controls.Add(new Label
        {
            Text = "By WKD",
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
        });
        lay.Controls.Add(MakeLink("Website: wkd.gg",                                 "https://wkd.gg"));
        lay.Controls.Add(MakeLink("Source: github.com/mihaiko/wkd-hdr-switch",       "https://github.com/mihaiko/wkd-hdr-switch"));
        lay.Controls.Add(MakeLink("Ko-fi: ko-fi.com/V7V4Q4TFW",                      "https://ko-fi.com/V7V4Q4TFW"));
        lay.Controls.Add(MakeLink("Patreon: patreon.com/wkdgg",                      "https://patreon.com/wkdgg"));
        lay.Controls.Add(new Label
        {
            Text = "Released under GPL-3.0-or-later.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 8, 0, 0),
        });
        return lay;
    }

    private static LinkLabel MakeLink(string text, string url)
    {
        var lbl = new LinkLabel { Text = text, AutoSize = true };
        lbl.LinkClicked += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                // No default browser, or shell failed; nothing useful to do.
            }
        };
        return lbl;
    }
}
