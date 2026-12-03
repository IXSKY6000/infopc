using System;
using System.Collections.Generic;
using System.Linq;

namespace InfoPC;

internal static class Temperatures
{
    internal static double? ForCpu(IEnumerable<(string Name, float? Value)> sensors)
    {
        var usable = sensors.Where(sensor => IsUsable(sensor.Value)).ToArray();
        return Highest(usable, name => name is "CPU Package" or "Core (Tctl/Tdie)" or "Core (Tdie)")
            ?? Highest(usable, name => name == "Core (Tctl)")
            ?? Highest(usable, name =>
                (name.Contains("Core", StringComparison.OrdinalIgnoreCase) || name.StartsWith("CCD", StringComparison.Ordinal)) &&
                !name.Contains("Distance to TjMax", StringComparison.OrdinalIgnoreCase));
    }

    internal static double? ForGpu(IEnumerable<(string Name, float? Value)> sensors)
    {
        var usable = sensors.Where(sensor => IsUsable(sensor.Value)).ToArray();
        return Highest(usable, name => name == "GPU Core")
            ?? Highest(usable, name => name == "GPU Hot Spot");
    }

    internal static bool IsUsable(double? value) => value is >= 1 and <= 150;

    private static double? Highest(IEnumerable<(string Name, float? Value)> sensors, Func<string, bool> matches) =>
        sensors.Where(sensor => matches(sensor.Name)).Select(sensor => (double?)sensor.Value).Max();
}
