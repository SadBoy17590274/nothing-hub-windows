using System;
using System.Threading.Tasks;

namespace NothingHub.Models;

public sealed record EqPresetOption(int Id, string Name);

public sealed class DeviceProfile
{
    public string Name { get; init; } = "Nothing-Gerät";
    public string BaseCode { get; init; } = "";
    public bool IsKnown => !string.IsNullOrEmpty(BaseCode);
    public EqPresetOption[] EqPresets { get; init; } = Array.Empty<EqPresetOption>();
    public bool ListeningModeEq { get; init; }
    public int BassStages { get; init; } = 5;
    public int SpatialMask { get; init; }
    public int[] BassWireLevels => BassStages == 3 ? new[] { 0, 5, 10 } : new[] { 2, 4, 6, 8, 10 };
    public bool SupportsSpatial => SpatialMask != 0;
}

public sealed record BatteryReading(int Slot, int Percent, bool Charging);

public readonly record struct SpatialValue(byte Mode, byte Head);

public sealed record BassValue(bool Enabled, int Level, int WireLevel);

public sealed record DualDevice(string Name, bool Connected, bool IsSelf);

public sealed record SpatialModeDef(string Key, byte Mode, byte Head, int Bit);

public static class SpatialCatalog
{
    public static readonly SpatialModeDef[] All =
    {
        new("off", 0, 0, 0),
        new("headTracked", 1, 1, 0x1),
        new("fixed", 1, 0, 0x2),
        new("concert", 2, 0, 0x8),
        new("theatre", 3, 0, 0x10),
        new("game", 4, 0, 0x20)
    };

    public static bool IsAvailable(DeviceProfile? profile, string key)
    {
        if (key == "off") return true;
        if (profile is null || !profile.SupportsSpatial) return false;
        foreach (var mode in All)
            if (mode.Key == key)
                return (profile.SpatialMask & mode.Bit) != 0;
        return false;
    }

    public static string KeyFor(byte mode, byte head)
    {
        foreach (var item in All)
            if (item.Mode == mode && item.Head == head)
                return item.Key;
        return "off";
    }
}

public sealed record LinkSnapshot
{
    public string Stage { get; init; } = "idle";
    public bool Connected { get; init; }
    public bool Busy { get; init; }
    public DeviceProfile? Device { get; init; }
    public BatteryReading[] Battery { get; init; } = Array.Empty<BatteryReading>();
    public byte? AncMode { get; init; }
    public int? EqPreset { get; init; }
    public double[]? CustomEq { get; init; }
    public BassValue? Bass { get; init; }
    public SpatialValue? Spatial { get; init; }
    public bool? LowLatency { get; init; }
    public bool? DualEnabled { get; init; }
    public DualDevice[] DualDevices { get; init; } = Array.Empty<DualDevice>();
    public string? Firmware { get; init; }
    public string Message { get; init; } = "";
    public bool SupportsAnc { get; init; } = true;
    public bool SupportsEq { get; init; } = true;
    public bool SupportsBass { get; init; } = true;
    public bool SupportsSpatial { get; init; }
    public bool SupportsLowLatency { get; init; } = true;
    public bool SupportsDual { get; init; } = true;
}

public interface IDeviceLink
{
    LinkSnapshot Snapshot { get; }
    event Action<LinkSnapshot>? Changed;
    Task StartAsync();
    Task StopAsync();
    Task ConnectNowAsync();
    Task RefreshAsync();
    Task SetAncAsync(byte mode);
    Task SetEqAsync(int presetId);
    Task SetBassAsync(bool enabled, int level);
    Task SetSpatialAsync(byte mode, byte head);
    Task SetLowLatencyAsync(bool enabled);
    Task SetDualAsync(bool enabled);
    Task SetCustomEqAsync(double[] gains);
    Task RefreshDualAsync();
}
