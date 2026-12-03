using System;
using System.Runtime.InteropServices;

namespace InfoPC;

internal static unsafe class WindowsGpuTemperature
{
    // WDDM's KMTQAITYPE_ADAPTERPERFDATA, whose temperature field is in tenths of a degree Celsius.
    private const uint AdapterPerformanceData = 62;

    internal static double? Read()
    {
        var request = new AdapterList();
        if (D3DKMTEnumAdapters2(ref request) != 0 || request.Count == 0)
            return null;

        var adapters = new AdapterInfo[request.Count];
        fixed (AdapterInfo* buffer = adapters)
        {
            request.Adapters = buffer;
            try
            {
                if (D3DKMTEnumAdapters2(ref request) != 0)
                    return null;

                double? highest = null;
                foreach (AdapterInfo adapter in adapters.AsSpan(0, Math.Min((int)request.Count, adapters.Length)))
                {
                    var data = new PerformanceData();
                    var query = new AdapterQuery
                    {
                        Handle = adapter.Handle,
                        Type = AdapterPerformanceData,
                        Data = &data,
                        Size = (uint)sizeof(PerformanceData)
                    };

                    if (D3DKMTQueryAdapterInfo(ref query) == 0 &&
                        Decode(data.Temperature) is double value && (highest is null || value > highest))
                        highest = value;
                }

                return highest;
            }
            finally
            {
                foreach (AdapterInfo adapter in adapters)
                {
                    if (adapter.Handle != 0)
                    {
                        uint handle = adapter.Handle;
                        D3DKMTCloseAdapter(ref handle);
                    }
                }
            }
        }
    }

    internal static double? Decode(uint tenthsOfDegree)
    {
        double value = tenthsOfDegree / 10d;
        return Temperatures.IsUsable(value) ? value : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterInfo
    {
        public uint Handle;
        public uint LuidLow;
        public int LuidHigh;
        public uint NumberOfSources;
        public int PrefersPrecisePresentRegions;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterList
    {
        public uint Count;
        public AdapterInfo* Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterQuery
    {
        public uint Handle;
        public uint Type;
        public void* Data;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceData
    {
        public uint PhysicalAdapterIndex;
        public ulong MemoryFrequency;
        public ulong MaxMemoryFrequency;
        public ulong MaxMemoryFrequencyOverclocked;
        public ulong MemoryBandwidth;
        public ulong PcieBandwidth;
        public uint FanRpm;
        public uint Power;
        public uint Temperature;
        public byte PowerStateOverride;
    }

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int D3DKMTEnumAdapters2(ref AdapterList adapters);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int D3DKMTQueryAdapterInfo(ref AdapterQuery query);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int D3DKMTCloseAdapter(ref uint handle);
}
