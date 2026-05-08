// Hidden message-only window for WM_DISPLAYCHANGE / WM_DEVICECHANGE / WM_HOTKEY.
// Created with HWND_MESSAGE as parent so it never shows in alt-tab or taskbar.

namespace WkdHdrSwitch;

public sealed class MessageWindow : NativeWindow, IDisposable
{
    private bool _disposed;

    public event Action? DisplayChanged;
    public event Action<int>? HotkeyPressed;

    public MessageWindow()
    {
        var cp = new CreateParams
        {
            Caption  = "WkdHdrSwitchMsgWindow",
            X = 0, Y = 0, Width = 0, Height = 0,
            Style    = 0,
            ExStyle  = 0,
            Parent   = NativeMethods.HWND_MESSAGE,
        };
        CreateHandle(cp);
    }

    protected override void WndProc(ref Message m)
    {
        if (_disposed) { base.WndProc(ref m); return; }

        switch (m.Msg)
        {
            case NativeMethods.WM_DISPLAYCHANGE:
            case NativeMethods.WM_DEVICECHANGE:
                DisplayChanged?.Invoke();
                break;
            case NativeMethods.WM_HOTKEY:
                HotkeyPressed?.Invoke(m.WParam.ToInt32());
                break;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        _disposed = true;
        DisplayChanged = null;
        HotkeyPressed = null;
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
