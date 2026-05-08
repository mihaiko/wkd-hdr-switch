// Entry point: single-instance mutex, first-run autostart, run the tray.
// Unhandled exceptions are written to fatal.log and surfaced via MessageBox
// before the process dies.

namespace WkdHdrSwitch;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Sentinel mutex; ownership doesn't matter because we only check
        // createdNew. Disposed by `using` when the process exits.
        using var mutex = new Mutex(initiallyOwned: false,
            @"Local\WkdHdrSwitch.SingleInstance", out bool createdNew);
        if (!createdNew) return;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) HandleFatalError(ex);
        };

        if (!SettingsStore.WasEverConfigured())
        {
            try { Autostart.SetEnabled(true); } catch { }
            SettingsStore.MarkConfigured();
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }

    private static void HandleFatalError(Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WkdHdrSwitch");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "fatal.log"),
                $"=== {DateTime.Now:O} ==={Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }

        try
        {
            MessageBox.Show(
                $"WKD HDR Switch hit an unexpected error and may be unstable:\n\n{ex.Message}\n\nDetails written to %LOCALAPPDATA%\\WkdHdrSwitch\\fatal.log",
                "WKD HDR Switch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch { }
    }
}
