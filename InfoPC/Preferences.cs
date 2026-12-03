using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;

namespace InfoPC;

internal sealed record AlertPreference(bool Enabled, int Threshold);

internal sealed class Preferences
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static readonly string DefaultSettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InfoPC", "settings.json");
    private readonly string _settingsPath;

    private readonly Dictionary<Metric, AlertPreference> _alerts = Enum.GetValues<Metric>().ToDictionary(
        metric => metric,
        metric => metric switch
        {
            Metric.CpuTemperature => new AlertPreference(false, 95),
            Metric.GpuTemperature => new AlertPreference(false, 90),
            _ => new AlertPreference(true, 100)
        });

    public AlertPreference this[Metric metric] => _alerts[metric];

    internal Preferences(string? settingsPath = null) => _settingsPath = settingsPath ?? DefaultSettingsPath;

    public IEnumerable<Reading> ActiveAlerts(IEnumerable<Reading> readings) => readings.Where(reading =>
        this[reading.Metric].Enabled && reading.Value >= this[reading.Metric].Threshold);

    public static Preferences Load(string? settingsPath = null)
    {
        var preferences = new Preferences(settingsPath);
        try
        {
            if (!File.Exists(preferences._settingsPath))
                return preferences;

            var saved = JsonSerializer.Deserialize<Dictionary<Metric, AlertPreference>>(File.ReadAllText(preferences._settingsPath));
            if (saved is not null)
            {
                foreach (Metric metric in Enum.GetValues<Metric>())
                    if (saved.TryGetValue(metric, out AlertPreference? alert) && alert is not null &&
                        alert.Threshold >= 1 && alert.Threshold <= MaximumThreshold(metric))
                        preferences._alerts[metric] = alert;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Trace.WriteLine(exception);
        }

        return preferences;
    }

    public void Set(Metric metric, bool enabled, int threshold)
    {
        var updated = new Dictionary<Metric, AlertPreference>(_alerts)
        {
            [metric] = new AlertPreference(enabled, threshold)
        };
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        string temporaryPath = _settingsPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(updated, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, _settingsPath, overwrite: true);
        _alerts[metric] = updated[metric];
    }

    public static int MaximumThreshold(Metric metric) =>
        metric is Metric.CpuTemperature or Metric.GpuTemperature ? 120 : 100;

    public static bool StartsWithWindows()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("InfoPC") is string command && command == StartupCommand;
    }

    public static void SetStartsWithWindows(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue("InfoPC", StartupCommand);
        else
            key.DeleteValue("InfoPC", throwOnMissingValue: false);
    }

    private static string StartupCommand => $"\"{Environment.ProcessPath}\"";
}
