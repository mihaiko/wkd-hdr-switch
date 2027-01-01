// Per-monitor HDR enumeration + toggle.
//
// We try the Win11 24H2 modern API (SET_HDR_STATE = 16) first and fall back
// to the legacy SET_ADVANCED_COLOR_STATE = 10 if the modern call returns
// non-success. The API targets a specific (adapterId, id) pair, so toggling
// one monitor never disturbs the others.

using System.Runtime.InteropServices;
using static WkdHdrSwitch.NativeStructs;

namespace WkdHdrSwitch;

public sealed record MonitorInfo(
    string FriendlyName,
    string Alias,
    LUID   AdapterId,
    uint   TargetId,
    bool   SupportsHdr,
    bool   IsHdrEnabled,
    string DevicePath,
    string Serial = "")
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Alias) ? FriendlyName : Alias;
}

public sealed class DisplayHdrException : Exception
{
    public int    Win32ErrorCode { get; }
    public string ApiCalled      { get; }

    public DisplayHdrException(string api, int rc, string message)
        : base($"{api} failed ({rc}): {message}")
    {
        ApiCalled = api;
        Win32ErrorCode = rc;
    }
}

public static class DisplayHdr
{
    private static readonly object _logLock = new();
    private static readonly string _logPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WkdHdrSwitch", "wkdhdrswitch.log");
    private const long LogRotateBytes = 1_000_000;
    private static long _logSizeApprox = -1;

    public static IReadOnlyList<MonitorInfo> EnumerateMonitors(
        IReadOnlyDictionary<string, string>? aliases = null,
        IReadOnlyList<string>? order = null)
    {
        if (!QueryActivePaths(out var paths)) return Array.Empty<MonitorInfo>();

        var found = new List<MonitorInfo>(paths.Length);
        foreach (var path in paths)
        {
            var t = path.targetInfo;
            if (t.targetAvailable == 0) continue;

            string friendly = "", devicePath = "";
            if (TryGetTargetName(t.adapterId, t.id, out var name))
            {
                friendly   = (name.monitorFriendlyDeviceName ?? "").Trim('\0', ' ');
                devicePath = (name.monitorDevicePath         ?? "").Trim('\0', ' ');
            }
            if (string.IsNullOrWhiteSpace(friendly)) friendly = $"Display {t.id}";

            var hdr = QueryHdr(t.adapterId, t.id);

            found.Add(new MonitorInfo(
                FriendlyName : friendly,
                Alias        : "",
                AdapterId    : t.adapterId,
                TargetId     : t.id,
                SupportsHdr  : hdr.supported,
                IsHdrEnabled : hdr.enabled,
                DevicePath   : devicePath,
                Serial       : MonitorMatcher.ReadSerial(devicePath)));
        }
        return Arrange(found, aliases, order);
    }

    // Puts the saved names on the monitors and sorts them in the saved order.
    public static IReadOnlyList<MonitorInfo> Arrange(
        IReadOnlyList<MonitorInfo> monitors,
        IReadOnlyDictionary<string, string>? aliases,
        IReadOnlyList<string>? order)
    {
        var result = monitors.Select(m => m with
        {
            Alias = aliases is not null && aliases.TryGetValue(m.DevicePath, out var alias) ? alias : "",
        }).ToList();

        if (order is not null && order.Count > 0)
        {
            // Sort by user order; anything not in the list goes to the end so
            // newly-connected monitors keep their natural OS position.
            var rank = new Dictionary<string, int>(order.Count);
            for (int i = 0; i < order.Count; i++) rank[order[i]] = i;
            result.Sort((a, b) =>
            {
                int ra = rank.TryGetValue(a.DevicePath, out var r1) ? r1 : int.MaxValue;
                int rb = rank.TryGetValue(b.DevicePath, out var r2) ? r2 : int.MaxValue;
                return ra.CompareTo(rb);
            });
        }
        return result;
    }

    public static void SetHdrState(MonitorInfo m, bool enable)
    {
        if (!m.SupportsHdr)
            throw new DisplayHdrException("SetHdrState", 0, $"Monitor '{m.DisplayLabel}' does not support HDR.");

        var set16 = new DISPLAYCONFIG_SET_HDR_STATE
        {
            header = MakeHeader(
                DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE,
                Marshal.SizeOf<DISPLAYCONFIG_SET_HDR_STATE>(),
                m.AdapterId, m.TargetId),
        };
        set16.SetEnableHdr(enable);
        int rc16 = NativeMethods.DisplayConfigSetDeviceInfo(ref set16);
        Log($"SetHdrState modern (SET_HDR_STATE) on '{m.DisplayLabel}' enable={enable}: rc={rc16}");
        if (rc16 == ERROR_SUCCESS) return;

        var set10 = new DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
        {
            header = MakeHeader(
                DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE,
                Marshal.SizeOf<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(),
                m.AdapterId, m.TargetId),
        };
        set10.SetEnableAdvancedColor(enable);
        int rc10 = NativeMethods.DisplayConfigSetDeviceInfo(ref set10);
        Log($"SetHdrState legacy (SET_ADVANCED_COLOR_STATE) on '{m.DisplayLabel}' enable={enable}: rc={rc10}");
        if (rc10 == ERROR_SUCCESS) return;

        throw new DisplayHdrException("DisplayConfigSetDeviceInfo", rc10,
            $"Both modern (rc={rc16}) and legacy (rc={rc10}) HDR set calls failed.");
    }

    private static bool QueryActivePaths(out DISPLAYCONFIG_PATH_INFO[] paths)
    {
        paths = Array.Empty<DISPLAYCONFIG_PATH_INFO>();

        int rc = NativeMethods.GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS,
            out uint pathCount, out uint modeCount);
        if (rc != ERROR_SUCCESS)
        {
            Log($"GetDisplayConfigBufferSizes: rc={rc}");
            return false;
        }

        var localPaths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes      = new DISPLAYCONFIG_MODE_INFO[modeCount];
        rc = NativeMethods.QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS,
            ref pathCount, localPaths, ref modeCount, modes, IntPtr.Zero);
        if (rc != ERROR_SUCCESS)
        {
            Log($"QueryDisplayConfig: rc={rc}");
            return false;
        }

        if (pathCount < localPaths.Length)
            Array.Resize(ref localPaths, (int)pathCount);
        paths = localPaths;
        return true;
    }

    private static bool TryGetTargetName(LUID adapter, uint id, out DISPLAYCONFIG_TARGET_DEVICE_NAME name)
    {
        name = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = MakeHeader(
                DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                adapter, id),
        };
        int rc = NativeMethods.DisplayConfigGetDeviceInfo(ref name);
        if (rc != ERROR_SUCCESS)
        {
            Log($"GetTargetName id={id}: rc={rc}");
            return false;
        }
        return true;
    }

    private static (bool supported, bool enabled) QueryHdr(LUID adapter, uint id)
    {
        var info2 = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2
        {
            header = MakeHeader(
                DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO_2,
                Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>(),
                adapter, id),
        };
        int rc2 = NativeMethods.DisplayConfigGetDeviceInfo(ref info2);
        if (rc2 == ERROR_SUCCESS)
        {
            bool active = info2.activeColorMode == DISPLAYCONFIG_ADVANCED_COLOR_MODE.HDR;
            Log($"QueryHdr modern id={id}: supported={info2.HighDynamicRangeSupported} active={active}");
            return (info2.HighDynamicRangeSupported, active);
        }

        var info = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
        {
            header = MakeHeader(
                DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO,
                Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(),
                adapter, id),
        };
        int rc = NativeMethods.DisplayConfigGetDeviceInfo(ref info);
        if (rc == ERROR_SUCCESS)
        {
            Log($"QueryHdr legacy id={id}: supported={info.AdvancedColorSupported} enabled={info.AdvancedColorEnabled}");
            return (info.AdvancedColorSupported, info.AdvancedColorEnabled);
        }

        Log($"QueryHdr both calls failed id={id}: rc2={rc2} rc={rc}");
        return (false, false);
    }

    private static DISPLAYCONFIG_DEVICE_INFO_HEADER MakeHeader(
        DISPLAYCONFIG_DEVICE_INFO_TYPE type, int size, LUID adapter, uint id)
        => new()
        {
            type      = type,
            size      = (uint)size,
            adapterId = adapter,
            id        = id,
        };

    internal static void Log(string line)
    {
        try
        {
            var dir = Path.GetDirectoryName(_logPath);
            if (dir is not null) Directory.CreateDirectory(dir);
            lock (_logLock)
            {
                if (_logSizeApprox < 0)
                {
                    _logSizeApprox = File.Exists(_logPath) ? new FileInfo(_logPath).Length : 0;
                }
                if (_logSizeApprox > LogRotateBytes)
                {
                    try
                    {
                        var oldPath = _logPath + ".old";
                        if (File.Exists(oldPath)) File.Delete(oldPath);
                        if (File.Exists(_logPath)) File.Move(_logPath, oldPath);
                    }
                    catch { }
                    _logSizeApprox = 0;
                }
                var entry = $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}";
                File.AppendAllText(_logPath, entry);
                _logSizeApprox += entry.Length;
            }
        }
        catch { }
    }
}
