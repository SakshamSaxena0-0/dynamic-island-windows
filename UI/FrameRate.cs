using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;

namespace DynamicIsland.UI;

/// <summary>
/// WPF runs every Timeline animation at 60 fps unless told otherwise, which judders on
/// high-refresh displays next to the per-frame spring morph. Raise the default to the
/// primary display's refresh rate so fades, scales and colour shifts keep the same pace.
/// </summary>
internal static class FrameRate
{
    private const int EnumCurrentSettings = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DevMode devMode);

    public static int DisplayHz()
    {
        try
        {
            var mode = new DevMode { dmSize = (short)Marshal.SizeOf<DevMode>() };
            if (EnumDisplaySettings(null, EnumCurrentSettings, ref mode) && mode.dmDisplayFrequency > 1)
                return mode.dmDisplayFrequency;
        }
        catch (Exception ex)
        {
            Log.Error("framerate", ex);
        }
        return 60;
    }

    /// <summary>Call once at startup, before any animation is created.</summary>
    public static void MatchDisplay()
    {
        int hz = Math.Clamp(DisplayHz(), 60, 240);
        if (hz <= 60) return;
        try
        {
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata { DefaultValue = hz });
        }
        catch (Exception ex)
        {
            Log.Error("framerate", ex);
        }
    }
}
