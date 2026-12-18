using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NothingHub.Config;
using NothingHub.Models;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Devices.Enumeration;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;

namespace NothingHub.Services;

/// <summary>
/// One persistent RFCOMM link to the NTAPP control service of paired Nothing/CMF audio devices.
/// The app never pairs devices and never talks to the internet.
/// </summary>
public sealed class NothingLink : IDeviceLink
{
    private static readonly Guid NtappUuid = new("aeac4a03-dff5-498f-843a-34487cf133eb");
    private readonly AppConfig _config;
    private readonly object _stateGate = new();
    private readonly object _connectionGate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly SemaphoreSlim _wake = new(0, 1);
    private LinkSnapshot _snapshot = new();
    private CancellationTokenSource? _runCts;
    private Task? _runTask;
    private int _opId;
    private DataReader? _reader;
    private DataWriter? _writer;
    private StreamSocket? _socket;
    private RfcommDeviceService? _service;
    private CancellationTokenSource? _connectionCts;
    private DeviceProfile? _profile;

    public NothingLink(AppConfig config) => _config = config;

    public LinkSnapshot Snapshot { get { lock (_stateGate) return _snapshot; } }
    public event Action<LinkSnapshot>? Changed;

    public Task StartAsync()
    {
        if (_runTask is not null) return Task.CompletedTask;
        _runCts = new CancellationTokenSource();
        _runTask = Task.Run(() => RunAsync(_runCts.Token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        var cts = _runCts;
        var task = _runTask;
        if (cts is null) return;
        cts.Cancel();
        CancelConnection();
        try { _wake.Release(); } catch (SemaphoreFullException) { }
        if (task is not null)
        {
            try { await task.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        _runCts = null;
        _runTask = null;
        Update(s => s with
        {
            Stage = "stopped", Connected = false, Busy = false, Message = _config.Texts.Status.Stopped
        });
    }

    public async Task ConnectNowAsync()
    {
        await StartAsync().ConfigureAwait(false);
        try { _wake.Release(); } catch (SemaphoreFullException) { }
    }

    public async Task RefreshAsync()
    {
        if (!Snapshot.Connected) return;
        await RequestAllGetsAsync(Snapshot).ConfigureAwait(false);
    }

    public Task SetAncAsync(byte mode) => SetAndRefreshAsync(
        NothingProtocol.SetAnc, new[] { (byte)0x01, mode, (byte)0x00 },
        NothingProtocol.GetAnc, Array.Empty<byte>());

    public Task SetEqAsync(int presetId) => SetAndRefreshAsync(
        Snapshot.Device?.ListeningModeEq == true ? NothingProtocol.SetEqListening : NothingProtocol.SetEq,
        new[] { (byte)presetId, (byte)0x00 },
        Snapshot.Device?.ListeningModeEq == true ? NothingProtocol.GetEqListening : NothingProtocol.GetEq,
        Array.Empty<byte>());

    public Task SetBassAsync(bool enabled, int level)
    {
        var profile = Snapshot.Device;
        if (profile is null) return Task.CompletedTask;
        var wire = profile.BassWireLevels;
        var index = Math.Clamp(level, 1, wire.Length) - 1;
        return SetAndRefreshAsync(
            NothingProtocol.SetBass, new[] { enabled ? (byte)1 : (byte)0, (byte)wire[index] },
            NothingProtocol.GetBass, Array.Empty<byte>());
    }

    public Task SetSpatialAsync(byte mode, byte head) => SetAndRefreshAsync(
        NothingProtocol.SetSpatial, new[] { mode, head },
        NothingProtocol.GetSpatial, Array.Empty<byte>());

    public Task SetLowLatencyAsync(bool enabled) => SetAndRefreshAsync(
        NothingProtocol.SetLowLatency, new[] { enabled ? (byte)1 : (byte)2, (byte)0x00 },
        NothingProtocol.GetLowLatency, Array.Empty<byte>());

    public Task SetDualAsync(bool enabled) => SetAndRefreshAsync(
        NothingProtocol.SetDual, new[] { enabled ? (byte)1 : (byte)0 },
        NothingProtocol.GetDual, Array.Empty<byte>());

    public async Task SetCustomEqAsync(double[] gains)
    {
        var payload = NothingProtocol.EncodeCustomEq(gains);
        if (payload is null || !Snapshot.Connected) return;
        await SetAndRefreshAsync(NothingProtocol.SetCustomEq, payload, NothingProtocol.GetCustomEq, Array.Empty<byte>())
            .ConfigureAwait(false);
    }

    public async Task RefreshDualAsync()
    {
        if (!Snapshot.Connected) return;
        await SendAsync(NothingProtocol.GetDual, Array.Empty<byte>()).ConfigureAwait(false);
        await Task.Delay(100).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetDualList, new byte[] { 0x00 }).ConfigureAwait(false);
    }

    private async Task SetAndRefreshAsync(ushort setCommand, byte[] payload, ushort getCommand, byte[] getPayload)
    {
        if (!Snapshot.Connected) return;
        if (!await SendAsync(setCommand, payload).ConfigureAwait(false)) return;
        await Task.Delay(140).ConfigureAwait(false);
        await SendAsync(getCommand, getPayload).ConfigureAwait(false);
    }

    private async Task RequestAllGetsAsync(LinkSnapshot snapshot)
    {
        if (!snapshot.Connected) return;
        var profile = snapshot.Device;
        if (profile is null) return;
        await SendAsync(NothingProtocol.GetBattery, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetAnc, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(profile.ListeningModeEq ? NothingProtocol.GetEqListening : NothingProtocol.GetEq, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetCustomEq, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetBass, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetLowLatency, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetDual, Array.Empty<byte>()).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetDualList, new byte[] { 0x00 }).ConfigureAwait(false);
        await SendAsync(NothingProtocol.GetFirmware, Array.Empty<byte>()).ConfigureAwait(false);
        if (profile.SupportsSpatial)
            await SendAsync(NothingProtocol.GetSpatial, Array.Empty<byte>()).ConfigureAwait(false);
    }

    private async Task RunAsync(CancellationToken token)
    {
        var first = true;
        while (!token.IsCancellationRequested)
        {
            RfcommDeviceService? service = null;
            StreamSocket? socket = null;
            DataReader? reader = null;
            DataWriter? writer = null;
            CancellationTokenSource? connectionCts = null;
            string? errorMessage = null;
            try
            {
                Update(s => s with
                {
                    Stage = first ? "scanning" : "waiting", Busy = true,
                    Message = first ? _config.Texts.Status.Scanning : s.Message
                });
                first = false;
                var candidate = await PickServiceAsync().ConfigureAwait(false);
                if (candidate is null)
                {
                    Update(s => s with
                    {
                        Stage = "waiting", Busy = false, Connected = false,
                        Message = _config.Texts.Status.NoPaired
                    });
                    await DelayOrWakeAsync(_config.Behavior.ReconnectDelaySeconds, token).ConfigureAwait(false);
                    continue;
                }
                service = candidate.Service;
                var profile = DeviceCatalog.Instance.Resolve(candidate.Name);
                _profile = profile;
                Update(s => s with
                {
                    Stage = "connecting", Busy = true, Device = profile,
                    Message = FormatSafe(_config.Texts.Status.Connecting, profile.Name)
                });

                socket = new StreamSocket();
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(_config.Behavior.ConnectTimeoutSeconds));
                    await socket.ConnectAsync(service.ConnectionHostName, service.ConnectionServiceName)
                        .AsTask(timeout.Token).ConfigureAwait(false);
                }
                reader = new DataReader(socket.InputStream) { InputStreamOptions = InputStreamOptions.Partial };
                writer = new DataWriter(socket.OutputStream);
                connectionCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                lock (_connectionGate)
                {
                    _reader = reader;
                    _writer = writer;
                    _socket = socket;
                    _service = service;
                    _connectionCts = connectionCts;
                }
                var connectedProfile = profile;
                Update(s => s with
                {
                    Stage = "connected", Busy = false, Connected = true, Device = connectedProfile,
                    Battery = Array.Empty<BatteryReading>(), AncMode = null, EqPreset = null, CustomEq = null,
                    Bass = null, Spatial = null, LowLatency = null, DualEnabled = null, DualDevices = Array.Empty<DualDevice>(),
                    Firmware = null, SupportsAnc = true, SupportsEq = true, SupportsBass = true,
                    SupportsSpatial = connectedProfile.SupportsSpatial, SupportsLowLatency = true, SupportsDual = true,
                    Message = _config.Texts.Status.Connected
                });
                await RequestAllGetsAsync(Snapshot).ConfigureAwait(false);
                await ReadLoopAsync(reader, connectionCts.Token).ConfigureAwait(false);
                errorMessage = _config.Texts.Status.Waiting;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                errorMessage = _config.Texts.Status.Waiting;
            }
            catch (Exception ex)
            {
                errorMessage = FormatSafe(_config.Texts.Status.Error, FriendlyError(ex));
            }
            finally
            {
                lock (_connectionGate)
                {
                    if (ReferenceEquals(_reader, reader)) _reader = null;
                    if (ReferenceEquals(_writer, writer)) _writer = null;
                    if (ReferenceEquals(_socket, socket)) _socket = null;
                    if (ReferenceEquals(_service, service)) _service = null;
                    if (ReferenceEquals(_connectionCts, connectionCts)) _connectionCts = null;
                }
                try { connectionCts?.Cancel(); } catch { }
                try { reader?.Dispose(); } catch { }
                try { writer?.Dispose(); } catch { }
                try { socket?.Dispose(); } catch { }
                try { service?.Dispose(); } catch { }
                connectionCts?.Dispose();
            }

            if (!token.IsCancellationRequested)
            {
                var message = errorMessage ?? _config.Texts.Status.Waiting;
                Update(s => s with
                {
                    Stage = "waiting", Busy = false, Connected = false,
                    Battery = Array.Empty<BatteryReading>(), AncMode = null, EqPreset = null, CustomEq = null,
                    Bass = null, Spatial = null, LowLatency = null, DualEnabled = null, DualDevices = Array.Empty<DualDevice>(),
                    Firmware = null, Message = message, SupportsAnc = true, SupportsEq = true, SupportsBass = true,
                    SupportsLowLatency = true, SupportsDual = true,
                    SupportsSpatial = s.Device?.SupportsSpatial ?? false
                });
                await DelayOrWakeAsync(_config.Behavior.ReconnectDelaySeconds, token).ConfigureAwait(false);
            }
        }
    }

    private sealed record ServiceCandidate(RfcommDeviceService Service, string Name);

    private static async Task<ServiceCandidate?> PickServiceAsync()
    {
        var selector = RfcommDeviceService.GetDeviceSelector(RfcommServiceId.FromUuid(NtappUuid));
        var information = await DeviceInformation.FindAllAsync(selector);
        ServiceCandidate? connected = null;
        ServiceCandidate? fallback = null;
        foreach (var info in information.Take(12))
        {
            RfcommDeviceService? service = null;
            try
            {
                service = await RfcommDeviceService.FromIdAsync(info.Id);
                if (service is null) continue;
                var name = string.IsNullOrWhiteSpace(info.Name) ? SafeDeviceName(service) : info.Name;
                var candidate = new ServiceCandidate(service, name);
                var isConnected = false;
                try { isConnected = service.Device.ConnectionStatus == BluetoothConnectionStatus.Connected; }
                catch { /* Some drivers only expose the service. */ }
                if (isConnected)
                {
                    connected = candidate;
                    service = null;
                    break;
                }
                if (fallback is null)
                {
                    fallback = candidate;
                    service = null;
                }
            }
            catch
            {
                // An individual driver entry must not stop the scan.
            }
            finally
            {
                try { service?.Dispose(); } catch { }
            }
        }
        if (connected is not null)
        {
            try { fallback?.Service.Dispose(); } catch { }
            return connected;
        }
        return fallback;
    }

    private static string SafeDeviceName(RfcommDeviceService service)
    {
        try
        {
            var name = service.Device.Name;
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch { }
        return "Nothing-Gerät";
    }

    private async Task ReadLoopAsync(DataReader reader, CancellationToken token)
    {
        var parser = new PacketReader();
        var poll = TimeSpan.FromSeconds(_config.Behavior.PollIntervalSeconds);
        var nextPoll = DateTime.UtcNow + poll;
        var pending = reader.LoadAsync(4096).AsTask();
        try
        {
            while (!token.IsCancellationRequested)
            {
                var now = DateTime.UtcNow;
                if (now >= nextPoll)
                {
                    await SendAsync(NothingProtocol.GetBattery, Array.Empty<byte>()).ConfigureAwait(false);
                    nextPoll = DateTime.UtcNow + poll;
                }
                var wait = nextPoll - DateTime.UtcNow;
                if (wait < TimeSpan.FromMilliseconds(250)) wait = TimeSpan.FromMilliseconds(250);
                using var delayCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                var delay = Task.Delay(wait, delayCts.Token);
                var finished = await Task.WhenAny(pending, delay).ConfigureAwait(false);
                if (finished == pending)
                {
                    delayCts.Cancel();
                    uint loaded;
                    try { loaded = await pending.ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                    catch { break; }
                    if (loaded == 0) break;
                    var bytes = new byte[loaded];
                    reader.ReadBytes(bytes);
                    foreach (var frame in parser.Append(bytes)) HandleFrame(frame);
                    pending = reader.LoadAsync(4096).AsTask();
                }
                else if (token.IsCancellationRequested)
                {
                    break;
                }
            }
        }
        finally
        {
            if (!pending.IsCompleted)
                _ = pending.ContinueWith(t => _ = t.Exception,
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
        }
    }

    private void HandleFrame(Frame frame)
    {
        var payload = frame.Payload;
        var command = frame.Command;
        if (command == (NothingProtocol.GetBattery & 0x7FFF) || command == NothingProtocol.NotifyBattery)
        {
            if (NothingProtocol.TryDecodeBattery(payload, out var battery))
                Update(s => s with { Battery = battery });
            return;
        }
        if (command == (NothingProtocol.GetAnc & 0x7FFF) || command == NothingProtocol.NotifyAnc)
        {
            if (NothingProtocol.TryDecodeAnc(payload, out var anc))
                Update(s => s with { AncMode = anc, SupportsAnc = true });
            else if (payload.Length == 0)
                Update(s => s with { SupportsAnc = false });
            return;
        }
        if (command == (NothingProtocol.GetEq & 0x7FFF) || command == (NothingProtocol.GetEqListening & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeEq(payload, out var preset))
                Update(s => s with { EqPreset = preset, SupportsEq = true });
            else
                Update(s => s with { SupportsEq = false });
            return;
        }
        if (command == (NothingProtocol.GetBass & 0x7FFF))
        {
            var profile = Snapshot.Device;
            if (profile is not null && NothingProtocol.TryDecodeBass(payload, profile.BassWireLevels, out var bass))
                Update(s => s with { Bass = bass, SupportsBass = true });
            else if (payload.Length == 0)
                Update(s => s with { SupportsBass = false });
            return;
        }
        if (command == (NothingProtocol.GetSpatial & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeSpatial(payload, out var spatial))
                Update(s => s with { Spatial = spatial, SupportsSpatial = true });
            else
                Update(s => s with { SupportsSpatial = false });
            return;
        }
        if (command == (NothingProtocol.GetLowLatency & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeLowLatency(payload, out var enabled))
                Update(s => s with { LowLatency = enabled, SupportsLowLatency = true });
            else
                Update(s => s with { SupportsLowLatency = false });
            return;
        }
        if (command == (NothingProtocol.GetDual & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeDualEnabled(payload, out var enabled))
                Update(s => s with { DualEnabled = enabled, SupportsDual = true });
            else
                Update(s => s with { SupportsDual = false });
            return;
        }
        if (command == (NothingProtocol.GetDualList & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeDualList(payload, out var devices))
                Update(s => s with { DualDevices = devices });
            return;
        }
        if (command == (NothingProtocol.GetFirmware & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeFirmware(payload, out var firmware))
                Update(s => s with { Firmware = firmware });
            return;
        }
        if (command == (NothingProtocol.GetCustomEq & 0x7FFF))
        {
            if (NothingProtocol.TryDecodeCustomEq(payload, out var gains))
                Update(s => s with { CustomEq = gains });
        }
    }

    private async Task<bool> SendAsync(ushort command, byte[] payload)
    {
        DataWriter? writer;
        CancellationToken token;
        lock (_connectionGate)
        {
            writer = _writer;
            token = _connectionCts?.Token ?? CancellationToken.None;
        }
        if (writer is null || token.IsCancellationRequested) return false;
        var packet = NothingProtocol.CreatePacket(command, payload, unchecked((byte)Interlocked.Increment(ref _opId)));
        try
        {
            await _writeLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                writer.WriteBytes(packet);
                await writer.StoreAsync().AsTask(token).ConfigureAwait(false);
                return true;
            }
            finally
            {
                _writeLock.Release();
            }
        }
        catch
        {
            CancelConnection();
            return false;
        }
    }

    private void CancelConnection()
    {
        lock (_connectionGate)
        {
            try { _connectionCts?.Cancel(); } catch { }
        }
    }

    private async Task DelayOrWakeAsync(int seconds, CancellationToken token)
    {
        try { await _wake.WaitAsync(TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
    }

    private void Update(Func<LinkSnapshot, LinkSnapshot> change)
    {
        LinkSnapshot next;
        lock (_stateGate)
        {
            _snapshot = change(_snapshot);
            next = _snapshot;
        }
        Changed?.Invoke(next);
    }

    private static string FriendlyError(Exception ex)
    {
        var message = ex.Message;
        return string.IsNullOrWhiteSpace(message) ? ex.GetType().Name : message;
    }

    private static string FormatSafe(string template, params object[] values)
    {
        try { return string.Format(template, values); }
        catch (FormatException) { return template; }
    }
}
