using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Controls;

namespace InfoPC;

internal static class WindowsSmokeCheck
{
    internal static int Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"infopc-check-{Guid.NewGuid():N}");
        try
        {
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
}
