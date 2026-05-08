// P/Invoke struct + enum definitions for the Win32 DisplayConfig API.
// Layouts mirror Windows SDK 10.0.26100.0 (Win11 24H2) wingdi.h.

using System.Runtime.InteropServices;

namespace WkdHdrSwitch;

public static class NativeStructs
{
    public const uint QDC_ALL_PATHS                  = 0x00000001;
    public const uint QDC_ONLY_ACTIVE_PATHS          = 0x00000002;
    public const uint QDC_DATABASE_CURRENT           = 0x00000004;
    public const uint QDC_VIRTUAL_MODE_AWARE         = 0x00000010;
    public const uint QDC_INCLUDE_HMD                = 0x00000020;
    public const uint QDC_VIRTUAL_REFRESH_RATE_AWARE = 0x00000040;

    public const int ERROR_SUCCESS              = 0;
    public const int ERROR_INVALID_PARAMETER    = 87;
    public const int ERROR_NOT_SUPPORTED        = 50;
    public const int ERROR_INSUFFICIENT_BUFFER  = 122;
    public const int ERROR_GEN_FAILURE          = 31;

    [StructLayout(LayoutKind.Sequential)]
    public struct LUID
    {
        public uint LowPart;
        public int  HighPart;

        public bool Equals(LUID other) => LowPart == other.LowPart && HighPart == other.HighPart;
        public override bool Equals(object? obj) => obj is LUID o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(LowPart, HighPart);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTL { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECTL { public int left, top, right, bottom; }

    public enum DISPLAYCONFIG_DEVICE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME                = 1,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME                = 2,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_PREFERRED_MODE      = 3,
        DISPLAYCONFIG_DEVICE_INFO_GET_ADAPTER_NAME               = 4,
        DISPLAYCONFIG_DEVICE_INFO_SET_TARGET_PERSISTENCE         = 5,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_BASE_TYPE           = 6,
        DISPLAYCONFIG_DEVICE_INFO_GET_SUPPORT_VIRTUAL_RESOLUTION = 7,
        DISPLAYCONFIG_DEVICE_INFO_SET_SUPPORT_VIRTUAL_RESOLUTION = 8,
        DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO        = 9,
        DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE       = 10,
        DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL            = 11,
        DISPLAYCONFIG_DEVICE_INFO_GET_MONITOR_SPECIALIZATION     = 12,
        DISPLAYCONFIG_DEVICE_INFO_SET_MONITOR_SPECIALIZATION     = 13,
        DISPLAYCONFIG_DEVICE_INFO_SET_RESERVED1                  = 14,
        DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO_2      = 15,
        DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE                  = 16,
        DISPLAYCONFIG_DEVICE_INFO_SET_WCG_STATE                  = 17,
        DISPLAYCONFIG_DEVICE_INFO_FORCE_UINT32                   = 0xFFFFFFFF,
    }

    public enum DISPLAYCONFIG_MODE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE        = 1,
        DISPLAYCONFIG_MODE_INFO_TYPE_TARGET        = 2,
        DISPLAYCONFIG_MODE_INFO_TYPE_DESKTOP_IMAGE = 3,
    }

    public enum DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY : uint { Other = 0xFFFFFFFF }
    public enum DISPLAYCONFIG_ROTATION : uint { Identity = 1 }
    public enum DISPLAYCONFIG_SCALING : uint { Identity = 1 }
    public enum DISPLAYCONFIG_SCANLINE_ORDERING : uint { Unspecified = 0 }
    public enum DISPLAYCONFIG_PIXELFORMAT : uint { _32bpp = 4 }

    public enum DISPLAYCONFIG_COLOR_ENCODING : uint
    {
        RGB           = 0,
        YCBCR444      = 1,
        YCBCR422      = 2,
        YCBCR420      = 3,
        INTENSITY     = 4,
        FORCE_UINT32  = 0xFFFFFFFF,
    }

    public enum DISPLAYCONFIG_ADVANCED_COLOR_MODE : uint
    {
        SDR = 0,
        WCG = 1,
        HDR = 2,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public DISPLAYCONFIG_DEVICE_INFO_TYPE type;
        public uint   size;
        public LUID   adapterId;
        public uint   id;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID   adapterId;
        public uint   id;
        public uint   modeInfoIdx;
        public uint   statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID                                  adapterId;
        public uint                                  id;
        public uint                                  modeInfoIdx;
        public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY outputTechnology;
        public DISPLAYCONFIG_ROTATION                rotation;
        public DISPLAYCONFIG_SCALING                 scaling;
        public DISPLAYCONFIG_RATIONAL                refreshRate;
        public DISPLAYCONFIG_SCANLINE_ORDERING       scanLineOrdering;
        public int                                   targetAvailable;   // BOOL
        public uint                                  statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint                           flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_RATIONAL { public uint Numerator; public uint Denominator; }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_2DREGION { public uint cx; public uint cy; }

    // We never read the inner mode-info union; defining the struct as a fixed
    // 64-byte blob avoids the FieldOffset gymnastics and matches the marshalled
    // size that QueryDisplayConfig expects.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct DISPLAYCONFIG_MODE_INFO { }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS
    {
        public uint value;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER       header;
        public DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS flags;
        public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY  outputTechnology;
        public ushort                                 edidManufactureId;
        public ushort                                 edidProductCodeId;
        public uint                                   connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string                                 monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string                                 monitorDevicePath;
    }

    // Legacy advanced-color GET/SET (Windows 10+, type 9 / 10).
    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        // bit0 = advancedColorSupported, bit1 = advancedColorEnabled,
        // bit2 = wideColorEnforced,      bit3 = advancedColorForceDisabled
        public uint                             value;
        public DISPLAYCONFIG_COLOR_ENCODING     colorEncoding;
        public uint                             bitsPerColorChannel;

        public bool AdvancedColorSupported     => (value & 0x1) != 0;
        public bool AdvancedColorEnabled       => (value & 0x2) != 0;
        public bool WideColorEnforced          => (value & 0x4) != 0;
        public bool AdvancedColorForceDisabled => (value & 0x8) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint                             value;   // bit0 = enableAdvancedColor

        public void SetEnableAdvancedColor(bool on)
            => value = (value & ~1u) | (on ? 1u : 0u);
    }

    // Modern HDR GET/SET (Win11 24H2, type 15 / 16).
    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        // bit0 advancedColorSupported, bit1 advancedColorActive,
        // bit3 advancedColorLimitedByPolicy,
        // bit4 highDynamicRangeSupported, bit5 highDynamicRangeUserEnabled,
        // bit6 wideColorSupported, bit7 wideColorUserEnabled.
        public uint                             value;
        public DISPLAYCONFIG_COLOR_ENCODING     colorEncoding;
        public uint                             bitsPerColorChannel;
        public DISPLAYCONFIG_ADVANCED_COLOR_MODE activeColorMode;

        public bool AdvancedColorSupported       => (value & (1u << 0)) != 0;
        public bool AdvancedColorActive          => (value & (1u << 1)) != 0;
        public bool AdvancedColorLimitedByPolicy => (value & (1u << 3)) != 0;
        public bool HighDynamicRangeSupported    => (value & (1u << 4)) != 0;
        public bool HighDynamicRangeUserEnabled  => (value & (1u << 5)) != 0;
        public bool WideColorSupported           => (value & (1u << 6)) != 0;
        public bool WideColorUserEnabled         => (value & (1u << 7)) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_SET_HDR_STATE
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint                             value;   // bit0 = enableHdr

        public void SetEnableHdr(bool on)
            => value = (value & ~1u) | (on ? 1u : 0u);
    }
}
