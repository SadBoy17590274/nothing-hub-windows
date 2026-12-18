using System;
using System.Threading.Tasks;
using NothingHub.Config;
using NothingHub.Models;

namespace NothingHub.Services;

/// <summary>Disconnected backend used only by the offline preview renderer.</summary>
public sealed class OfflinePreviewLink : IDeviceLink
{
    private readonly LinkSnapshot _snapshot;

    public OfflinePreviewLink(AppConfig config)
    {
        _snapshot = new LinkSnapshot
        {
            Stage = "waiting", Connected = false, Busy = false,
            Device = DeviceCatalog.Instance.Resolve("NT LINK"),
            Message = config.Texts.Status.Waiting
        };
    }

    public LinkSnapshot Snapshot => _snapshot;
    public event Action<LinkSnapshot>? Changed;
    public Task StartAsync() { Changed?.Invoke(_snapshot); return Task.CompletedTask; }
    public Task StopAsync() => Task.CompletedTask;
    public Task ConnectNowAsync() { Changed?.Invoke(_snapshot); return Task.CompletedTask; }
    public Task RefreshAsync() => Task.CompletedTask;
    public Task SetAncAsync(byte mode) => Task.CompletedTask;
    public Task SetEqAsync(int presetId) => Task.CompletedTask;
    public Task SetBassAsync(bool enabled, int level) => Task.CompletedTask;
    public Task SetSpatialAsync(byte mode, byte head) => Task.CompletedTask;
    public Task SetLowLatencyAsync(bool enabled) => Task.CompletedTask;
    public Task SetDualAsync(bool enabled) => Task.CompletedTask;
    public Task SetCustomEqAsync(double[] gains) => Task.CompletedTask;
    public Task RefreshDualAsync() => Task.CompletedTask;
}
