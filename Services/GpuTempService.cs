using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace DynamicIsland.Services;

/// <summary>
/// NVIDIA GPU core temperature through NVML (nvml.dll, installed with the driver).
/// Not available without an NVIDIA GPU.
/// </summary>
public sealed class GpuTempService
{
    private const int NvmlSuccess = 0;
    private const int NvmlTemperatureGpu = 0;

    [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")]
    private static extern int NvmlInit();

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
    private static extern int NvmlDeviceGetHandleByIndex(uint index, out IntPtr device);

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")]
    private static extern int NvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);

    private IntPtr _device;
    private bool _initialized;
    private bool _busy;

    public bool Available { get; private set; } = true;

    public bool Busy => _busy;

    public async Task<double?> SampleAsync()
    {
        if (_busy || !Available) return null;
        _busy = true;
        try
        {
            return await Task.Run(Read);
        }
        catch (Exception ex)
        {
            // nvml.dll missing (no NVIDIA driver) or the call failed: stop trying.
            Available = false;
            Log.Error("gpu.temp", ex);
            return null;
        }
        finally
        {
            _busy = false;
        }
    }

    private double? Read()
    {
        if (!_initialized)
        {
            if (NvmlInit() != NvmlSuccess || NvmlDeviceGetHandleByIndex(0, out _device) != NvmlSuccess)
            {
                Available = false;
                return null;
            }
            _initialized = true;
        }
        return NvmlDeviceGetTemperature(_device, NvmlTemperatureGpu, out uint temp) == NvmlSuccess ? temp : null;
    }
}
