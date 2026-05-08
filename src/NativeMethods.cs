// P/Invoke entry points for DisplayConfig, RegisterHotKey, and message-only
// window constants.

using System.Runtime.InteropServices;

namespace WkdHdrSwitch;

internal static partial class NativeMethods
{
    [LibraryImport("user32.dll")]
    public static partial int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [LibraryImport("user32.dll")]
    public static partial int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] NativeStructs.DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] NativeStructs.DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    // DllImport instead of LibraryImport: TARGET_DEVICE_NAME has inline strings
    // which the source generator doesn't support.
    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(
        ref NativeStructs.DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(
        ref NativeStructs.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(
        ref NativeStructs.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2 requestPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigSetDeviceInfo(
        ref NativeStructs.DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE setPacket);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigSetDeviceInfo(
        ref NativeStructs.DISPLAYCONFIG_SET_HDR_STATE setPacket);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterHotKey(IntPtr hWnd, int id);

    public const uint MOD_ALT      = 0x0001;
    public const uint MOD_CONTROL  = 0x0002;
    public const uint MOD_SHIFT    = 0x0004;
    public const uint MOD_WIN      = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    public const int WM_DISPLAYCHANGE = 0x007E;
    public const int WM_DEVICECHANGE  = 0x0219;
    public const int WM_HOTKEY        = 0x0312;

    public static readonly IntPtr HWND_MESSAGE = new(-3);
}
