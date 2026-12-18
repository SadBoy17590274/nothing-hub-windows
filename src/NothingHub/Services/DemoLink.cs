using System;
using System.Linq;
using System.Threading.Tasks;
using NothingHub.Config;
using NothingHub.Models;

namespace NothingHub.Services;

/// <summary>In-memory backend for previews, UI tests and trying the app without headphones.</summary>
public sealed class DemoLink : IDeviceLink
{
    private readonly AppConfig _config;
    private readonly DeviceProfile _profile = DeviceCatalog.Instance.ForBase("B186", "Nothing Headphone (a) · Demo");
    private readonly object _gate = new();
    private LinkSnapshot _snapshot;

    public DemoLink(AppConfig config)
    {
        _config = config;
        _snapshot = Build(config, _profile);
    }

    public LinkSnapshot Snapshot { get { lock (_gate) return _snapshot; } }
    public event Action<LinkSnapshot>? Changed;

    private LinkSnapshot Build(AppConfig config, DeviceProfile profile) => new()
    {
        Stage = "connected", Connected = true, Busy = false, Device = profile,
        Battery = new[] { new BatteryReading(2, 87, false) },
        AncMode = 4, EqPreset = 0, CustomEq = config.Behavior.CustomEqDefaults.ToArray(),
        Bass = new BassValue(true, 2, 5), Spatial = new SpatialValue(0, 0),
        LowLatency = false, DualEnabled = true,
        DualDevices = new[]
        {
            new DualDevice("DESKTOP-HUB", true, true),
            new DualDevice("Pixel 9", false, false)
        },
        Firmware = "1.0.0-demo",
        Message = config.Texts.Status.Demo,
        SupportsAnc = true, SupportsEq = true, SupportsBass = true,
        SupportsSpatial = profile.SupportsSpatial, SupportsLowLatency = true, SupportsDual = true
    };

    public Task StartAsync() { Raise(Current()); return Task.CompletedTask; }
    public Task StopAsync() { return Task.CompletedTask; }
    public Task ConnectNowAsync()
    {
        Mutate(s => s with
        {
            Stage = "connected", Connected = true, Busy = false, Device = _profile,
            Message = _config.Texts.Status.Demo
        });
        return Task.CompletedTask;
    }

    public Task RefreshAsync()
    {
        Raise(Current());
        return Task.CompletedTask;
    }

    public async Task SetAncAsync(byte mode)
    {
        await Task.Delay(45);
        Mutate(s => s with { AncMode = mode });
    }

    public async Task SetEqAsync(int presetId)
    {
        await Task.Delay(45);
        Mutate(s => s with { EqPreset = presetId });
    }

    public async Task SetBassAsync(bool enabled, int level)
    {
        await Task.Delay(45);
        var wire = _profile.BassWireLevels;
        var clamped = Math.Clamp(level, 1, wire.Length);
        Mutate(s => s with { Bass = new BassValue(enabled, clamped, wire[clamped - 1]) });
    }

    public async Task SetSpatialAsync(byte mode, byte head)
    {
        await Task.Delay(45);
        Mutate(s => s with { Spatial = new SpatialValue(mode, head) });
    }

    public async Task SetLowLatencyAsync(bool enabled)
    {
        await Task.Delay(45);
        Mutate(s => s with { LowLatency = enabled });
    }

    public async Task SetDualAsync(bool enabled)
    {
        await Task.Delay(45);
        Mutate(s => s with { DualEnabled = enabled });
    }

    public async Task SetCustomEqAsync(double[] gains)
    {
        await Task.Delay(45);
        Mutate(s => s with { CustomEq = gains.Select(g => Math.Clamp(g, -6, 6)).ToArray() });
    }

    public Task RefreshDualAsync()
    {
        Raise(Current());
        return Task.CompletedTask;
    }

    private LinkSnapshot Current() { lock (_gate) return _snapshot; }
    private void Mutate(Func<LinkSnapshot, LinkSnapshot> change)
    {
        LinkSnapshot next;
        lock (_gate)
        {
            _snapshot = change(_snapshot);
            next = _snapshot;
        }
        Changed?.Invoke(next);
    }
    private void Raise(LinkSnapshot snapshot) => Changed?.Invoke(snapshot);
}
