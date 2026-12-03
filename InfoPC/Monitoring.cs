using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;

namespace InfoPC;

internal enum Metric { Cpu, Gpu, Ram, CpuTemperature, GpuTemperature }

internal sealed record Reading(Metric Metric, double? Value, string? Detail = null)
{
    public string Name => Metric switch
    {
        Metric.Cpu => "CPU",
        Metric.Gpu => "GPU",
        Metric.Ram => "RAM",
        Metric.CpuTemperature => "Température CPU",
        Metric.GpuTemperature => "Température GPU",
        _ => throw new ArgumentOutOfRangeException()
    };

    public bool IsTemperature => Metric is Metric.CpuTemperature or Metric.GpuTemperature;
    public string Unit => IsTemperature ? "°C" : "%";
    public string Display => Value is double value ? $"{Math.Floor(value):0} {Unit}" : "—";

    public static Reading[] Empty => Enum.GetValues<Metric>().Select(metric => new Reading(metric, null)).ToArray();
}

internal sealed class HardwareMonitor : IDisposable
{
    private readonly Computer _computer = new() { IsCpuEnabled = true, IsGpuEnabled = true };
    private readonly string _missingCpuTemperature = DescribeMissingCpuTemperature();
    private SystemTimes? _previousCpu;

    public HardwareMonitor()
    {
        try
        {
            _computer.Open();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.WriteLine(exception);
        }
    }

    public Reading[] Read()
    {
        var readings = Reading.Empty;
        readings[(int)Metric.Cpu] = new(Metric.Cpu, ReadCpu());
        readings[(int)Metric.Ram] = ReadRam();

        foreach (IHardware hardware in _computer.Hardware)
        {
            try
            {
                hardware.Update();
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    KeepHighest(readings, Metric.CpuTemperature, Temperatures.ForCpu(ThermalSensors(hardware)), hardware.Name);
                }
                else if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                {
                    var load = Maximum(hardware.Sensors, s => s.SensorType == SensorType.Load &&
                        !s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) &&
                        !s.Name.Contains("Bus Interface", StringComparison.OrdinalIgnoreCase));
                    if (load is double percent)
                        KeepHighest(readings, Metric.Gpu, Math.Clamp(percent, 0, 100), hardware.Name);

                    KeepHighest(readings, Metric.GpuTemperature, Temperatures.ForGpu(ThermalSensors(hardware)), hardware.Name);
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.WriteLine(exception);
            }
        }

        if (readings[(int)Metric.CpuTemperature].Value is null)
            readings[(int)Metric.CpuTemperature] = new(Metric.CpuTemperature, null, _missingCpuTemperature);

        if (readings[(int)Metric.GpuTemperature].Value is null)
        {
            double? temperature = WindowsGpuTemperature.Read();
            readings[(int)Metric.GpuTemperature] = new(Metric.GpuTemperature, temperature,
                temperature.HasValue ? "Capteur fourni par le pilote Windows" : "Aucune température fournie par le pilote graphique");
        }

        return readings;
    }

    public void Dispose() => _computer.Close();

    private static double? Maximum(IEnumerable<ISensor> sensors, Func<ISensor, bool> matches) =>
        sensors.Where(s => matches(s) && s.Value is float value && float.IsFinite(value))
            .Select(s => (double?)s.Value).Max();

    private static IEnumerable<(string Name, float? Value)> ThermalSensors(IHardware hardware) =>
        hardware.Sensors.Where(sensor => sensor.SensorType == SensorType.Temperature)
            .Select(sensor => (sensor.Name, sensor.Value));

    private static string DescribeMissingCpuTemperature()
    {
        if (!PawnIo.IsInstalled)
            return "PawnIO absent. Installez-le puis relancez InfoPC en administrateur.";

        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)
            ? "Aucune température CPU valide reçue via PawnIO"
            : "PawnIO détecté. Relancez InfoPC en administrateur.";
    }

    private static void KeepHighest(Reading[] readings, Metric metric, double? value, string device)
    {
        if (value is double number && (readings[(int)metric].Value is not double previous || number > previous))
            readings[(int)metric] = new Reading(metric, number, device);
    }

    private double? ReadCpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user))
            return null;

        var current = new SystemTimes(idle, kernel, user);
        var previous = _previousCpu;
        _previousCpu = current;

        if (previous is null)
            return null;

        long total = current.Kernel - previous.Value.Kernel + current.User - previous.Value.User;
        return total > 0 ? Math.Clamp(100d * (total - (current.Idle - previous.Value.Idle)) / total, 0, 100) : null;
    }

    private static Reading ReadRam()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
            return new Reading(Metric.Ram, null);

        const double bytesPerGib = 1024d * 1024 * 1024;
        double used = (status.TotalPhysical - status.AvailablePhysical) / bytesPerGib;
        return new Reading(Metric.Ram, status.Load, $"{used:0.0} / {status.TotalPhysical / bytesPerGib:0.0} Gio utilisés");
    }

    private readonly record struct SystemTimes(long Idle, long Kernel, long User);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
