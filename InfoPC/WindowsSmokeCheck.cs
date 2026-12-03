using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace InfoPC;

internal static class WindowsSmokeCheck
{
    internal static int Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"infopc-check-{Guid.NewGuid():N}");
        try
        {
            Require(Temperatures.ForCpu([("Core (Tctl/Tdie)", 0)]) is null);
            Require(Temperatures.ForCpu([("Core (Tctl/Tdie)", 0), ("Core #1", 53), ("Core #2 Distance to TjMax", 72)]) == 53);
            Require(Temperatures.ForCpu([("Core (Tdie)", 55), ("Core (Tctl)", 74)]) == 55);
            Require(Temperatures.ForGpu([("GPU Core", 0), ("GPU Hot Spot", 65), ("GPU Memory", 79)]) == 65);
            Require(Temperatures.ForGpu([("GPU Core", float.NaN), ("GPU Memory", 79)]) is null);
            Require(WindowsGpuTemperature.Decode(638) == 63.8);
            Require(WindowsGpuTemperature.Decode(0) is null && WindowsGpuTemperature.Decode(uint.MaxValue) is null);
            double? windowsGpu = WindowsGpuTemperature.Read();
            Require(windowsGpu is null || Temperatures.IsUsable(windowsGpu));

            string settings = Path.Combine(directory, "settings.json");
            var preferences = Preferences.Load(settings);
            var dashboard = new DashboardWindow(preferences, () => { });
            var overlay = new OverlayWindow();
            var rows = (ItemsControl)overlay.FindName("Rows");
            dashboard.Show();

            Reading[] readings = [new(Metric.Cpu, 99.9), new(Metric.Gpu, 100), new(Metric.Ram, 100), new(Metric.CpuTemperature, 105)];
            overlay.Render(preferences.ActiveAlerts(readings));
            Require(overlay.IsVisible && overlay.Topmost && !overlay.ShowActivated && !overlay.ShowInTaskbar);
            Require(rows.Items.Cast<Reading>().Select(r => r.Metric).SequenceEqual([Metric.Gpu, Metric.Ram]));

            var fullscreen = new Window
            {
                Topmost = true,
                WindowStyle = WindowStyle.None,
                WindowState = WindowState.Maximized
            };
            fullscreen.Show();
            IntPtr foreground = GetForegroundWindow();
            overlay.Render(preferences.ActiveAlerts(readings));
            Require(IsAbove(overlay, fullscreen));
            Require(GetForegroundWindow() == foreground);
            fullscreen.Close();

            preferences.Set(Metric.Gpu, false, 100);
            preferences = Preferences.Load(settings);
            overlay.Render(preferences.ActiveAlerts(readings));
            Require(rows.Items.Cast<Reading>().Single().Metric == Metric.Ram);

            overlay.Render(preferences.ActiveAlerts([new(Metric.Cpu, null), new(Metric.Ram, 99)]));
            Require(!overlay.IsVisible);

            preferences.Set(Metric.CpuTemperature, true, 95);
            overlay.Render(preferences.ActiveAlerts([new(Metric.CpuTemperature, 95)]));
            Require(overlay.IsVisible && rows.Items.Cast<Reading>().Single().Metric == Metric.CpuTemperature);
            overlay.Close();
            dashboard.Close();

            using var monitor = new HardwareMonitor();
            monitor.Read();
            Thread.Sleep(350);
            var actual = monitor.Read();
            Require(actual[(int)Metric.Cpu].Value is >= 0 and <= 100);
            Require(actual[(int)Metric.Ram].Value is >= 0 and <= 100 && actual[(int)Metric.Ram].Detail is not null);
            return 0;
        }
        catch (Exception exception)
        {
            if (Environment.GetEnvironmentVariable("INFOPC_VERIFY_LOG") is string log)
                File.WriteAllText(log, exception.ToString());
            return 1;
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static void Require(bool expected, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(expected))] string? check = null)
    {
        if (!expected)
            throw new InvalidOperationException(check);
    }

    private static bool IsAbove(Window upper, Window lower)
    {
        const uint nextWindowBelow = 2;
        var target = new WindowInteropHelper(lower).Handle;
        var handle = new WindowInteropHelper(upper).Handle;
        while ((handle = GetWindow(handle, nextWindowBelow)) != IntPtr.Zero)
        {
            if (handle == target)
                return true;
        }

        return false;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr handle, uint command);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
