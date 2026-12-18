using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NothingHub.Config;
using NothingHub.Models;
using NothingHub.Services;

namespace NothingHub.ViewModels;

public sealed record AncOption(int Value, string Label);
public sealed record BassOption(int Value, string Label);
public sealed record SpatialOption(string Key, string Label, byte Mode, byte Head, int Bit);
public sealed record BatteryItemView(string Label, string ValueText, string DetailText);
public sealed record DualDeviceView(string Name, string StatusText, bool Connected, bool IsSelf);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IDeviceLink _link;
    private readonly AppConfig _config;
    private readonly Dispatcher _dispatcher;
    private readonly bool _isDemo;
    private readonly string _configWarning;
    private LinkSnapshot _snap = new();
    private LinkSnapshot _previousSnap = new();
    private bool _applying;
    private string _page = "overview";
    private string _optionSignature = "";
    private string _actionStatus = "";
    private double _bassGain;
    private double _midGain;
    private double _trebleGain;
    private string _lastAppliedCustomEq = "";
    private IReadOnlyList<SpatialOption> _spatialOptions = Array.Empty<SpatialOption>();
    private IReadOnlyList<EqPresetOption> _eqOptions = Array.Empty<EqPresetOption>();
    private IReadOnlyList<BassOption> _bassOptions = Array.Empty<BassOption>();
    private IReadOnlyList<BatteryItemView> _batteryItems = Array.Empty<BatteryItemView>();
    private IReadOnlyList<DualDeviceView> _dualDeviceItems = Array.Empty<DualDeviceView>();
    private string _pageEyebrow = "";
    private string _pageTitle = "";
    private string _pageSubtitle = "";

    public MainViewModel(IDeviceLink link, AppConfig config, bool isDemo, string configPath, string? configWarning)
    {
        _link = link;
        _config = config;
        InitializeUpdates(config);
        _isDemo = isDemo;
        _dispatcher = Application.Current.Dispatcher;
        ConfigPath = configPath;
        _configWarning = configWarning ?? "";
        AncOptions = config.AncModes.Select(m => new AncOption(m.Value, m.Label)).ToArray();
        SetGainSilently(config.Behavior.CustomEqDefaults, false);
        _link.Changed += HandleLinkChanged;
        _snap = link.Snapshot;
        _previousSnap = _snap;
        RebuildDerived(true);
        UpdatePageHeader();
    }

    public AppConfig Config => _config;
    public TextsConfig Texts => _config.Texts;
    public string WindowTitle => _config.App.WindowTitle;
    public string AppVersion => UpdateService.RuntimeVersionText;
    public string AppVersionText => $"v{UpdateService.RuntimeVersionText}";
    public string ConfigPath { get; }
    public bool HasConfigWarning => !string.IsNullOrWhiteSpace(_configWarning);
    public string ConfigWarning => _configWarning;
    public bool IsDemo => _isDemo;
    public string DemoBadge => _config.Texts.DemoBadge;
    public IReadOnlyList<AncOption> AncOptions { get; }
    public IReadOnlyList<SpatialOption> SpatialOptions => _spatialOptions;
    public IReadOnlyList<EqPresetOption> EqOptions => _eqOptions;
    public IReadOnlyList<BassOption> BassOptions => _bassOptions;
    public IReadOnlyList<BatteryItemView> BatteryItems => _batteryItems;
    public IReadOnlyList<DualDeviceView> DualDevicesView => _dualDeviceItems;

    public bool IsOverviewPage => _page == "overview";
    public bool IsSoundPage => _page == "sound";
    public bool IsDevicePage => _page == "device";
    public string PageEyebrow => _pageEyebrow;
    public string PageTitle => _pageTitle;
    public string PageSubtitle => _pageSubtitle;

    public bool IsConnected => _snap.Connected;
    public bool IsNotConnected => !_snap.Connected;
    public bool IsBusy => _snap.Busy;
    public bool CanConnect => !_snap.Busy;
    public bool RefreshEnabled => _snap.Connected && !_snap.Busy;
    public string DeviceName => _snap.Device?.Name ?? _config.Texts.Status.NotConnected;
    public string DeviceMeta
    {
        get
        {
            var profile = _snap.Device;
            if (profile is null) return "Nothing / CMF · Windows";
            return profile.IsKnown ? $"{profile.BaseCode} · Nothing Hub für Windows" : "Nothing / CMF · Windows";
        }
    }
    public string ConnectionLabel => _snap.Connected ? _config.Texts.Status.Connected : _config.Texts.Status.NotConnected;
    public string ConnectionDetail => string.IsNullOrWhiteSpace(_snap.Message) ? _config.Texts.Status.Idle : _snap.Message;
    public Brush ConnectionBrush => BrushFor(_snap.Connected ? "SuccessBrush" : _snap.Busy ? "WarningBrush" : "TextTertiaryBrush");
    public string ConnectButtonText => _snap.Device is not null ? _config.Texts.Buttons.Reconnect : _config.Texts.Buttons.Connect;
    public string BatteryMainNumber => _snap.Connected && _snap.Battery.Length > 0
        ? _snap.Battery[0].Percent.ToString(CultureInfo.InvariantCulture) : "--";
    public bool HasBattery => _snap.Connected && _snap.Battery.Length > 0;
    public string BluetoothStateText => _snap.Connected
        ? _config.Texts.Status.Connected
        : _snap.Busy ? _snap.Message : _config.Texts.Status.NotConnected;
    public string FirmwareText => _snap.Firmware ?? _config.Texts.Labels.NotAvailable;
    public string BaseCodeText => _snap.Device is { IsKnown: true } profile ? profile.BaseCode : _config.Texts.Labels.NotAvailable;
    public string ModelNameText => _snap.Device?.Name ?? _config.Texts.Labels.NotAvailable;
    public string ConnectionMessage => string.IsNullOrWhiteSpace(_snap.Message) ? _config.Texts.Status.Idle : _snap.Message;
    public string ActionStatus => _actionStatus;
    public string FooterText => ConnectionMessage;

    public bool CanControlAnc => _snap.Connected && _snap.SupportsAnc;
    public bool SpatialVisible => _snap.Device is not null && _snap.SupportsSpatial;
    public bool SpatialUnavailableVisible => !SpatialVisible;
    public bool CanControlSpatial => _snap.Connected && _snap.SupportsSpatial;
    public bool LowLatencyVisible => _snap.Device is null || _snap.SupportsLowLatency;
    public bool DualVisible => _snap.Device is null || _snap.SupportsDual;
    public bool ExtrasUnavailableVisible => _snap.Device is not null && !_snap.SupportsLowLatency && !_snap.SupportsDual;
    public bool CanControlLowLatency => _snap.Connected && _snap.SupportsLowLatency;
    public bool CanControlDual => _snap.Connected && _snap.SupportsDual;
    public bool CanControlBass => _snap.Connected && _snap.SupportsBass;
    public bool IsBassActive => _snap.Bass?.Enabled ?? false;
    public bool CanControlBassLevels => CanControlBass && IsBassActive;
    public string BassStateText => IsBassActive ? _config.Texts.Labels.BassOn : _config.Texts.Labels.BassOff;
    public bool CanControlEq => _snap.Connected && _snap.SupportsEq;
    public bool CanApplyCustomEq => _snap.Connected && _snap.SupportsEq;
    public bool HasDualDevices => _dualDeviceItems.Count > 0;
    public bool DualListEmptyVisible => _snap.Connected && !HasDualDevices;

    public int? SelectedAncValue
    {
        get => _snap.AncMode;
        set
        {
            if (_applying || value is not int mode || !CanControlAnc || mode == _snap.AncMode) return;
            _ = RunActionAsync(() => _link.SetAncAsync((byte)mode));
        }
    }

    public int? SelectedEqPreset
    {
        get => _snap.EqPreset;
        set
        {
            if (_applying || value is not int preset || !CanControlEq || preset == _snap.EqPreset) return;
            _ = RunActionAsync(() => _link.SetEqAsync(preset));
        }
    }

    public string? SelectedSpatialKey
    {
        get => _snap.Spatial is { } spatial ? SpatialCatalog.KeyFor(spatial.Mode, spatial.Head) : null;
        set
        {
            if (_applying || value is null || !CanControlSpatial || value == SelectedSpatialKey) return;
            var option = _spatialOptions.FirstOrDefault(o => o.Key == value);
            if (option is null) return;
            _ = RunActionAsync(() => _link.SetSpatialAsync(option.Mode, option.Head));
        }
    }

    public int? SelectedBassLevel
    {
        get => _snap.Bass?.Level;
        set
        {
            if (_applying || value is not int level || !CanControlBass || level == _snap.Bass?.Level) return;
            _ = RunActionAsync(() => _link.SetBassAsync(IsBassActive, level));
        }
    }

    public bool IsBassActiveBinding
    {
        get => IsBassActive;
        set
        {
            if (_applying || !CanControlBass || value == IsBassActive) return;
            _ = RunActionAsync(() => _link.SetBassAsync(value, _snap.Bass?.Level ?? 1));
        }
    }

    public bool IsLowLatencyOn
    {
        get => _snap.LowLatency ?? false;
        set
        {
            if (_applying || !CanControlLowLatency || value == IsLowLatencyOn) return;
            _ = RunActionAsync(() => _link.SetLowLatencyAsync(value));
        }
    }

    public bool IsDualOn
    {
        get => _snap.DualEnabled ?? false;
        set
        {
            if (_applying || !CanControlDual || value == IsDualOn) return;
            _ = RunActionAsync(async () =>
            {
                await _link.SetDualAsync(value);
                if (value)
                {
                    await Task.Delay(220);
                    await _link.RefreshDualAsync();
                }
            });
        }
    }

    public double BassGain
    {
        get => _bassGain;
        set => SetGain(ref _bassGain, value, nameof(BassGain), nameof(BassGainText));
    }
    public double MidGain
    {
        get => _midGain;
        set => SetGain(ref _midGain, value, nameof(MidGain), nameof(MidGainText));
    }
    public double TrebleGain
    {
        get => _trebleGain;
        set => SetGain(ref _trebleGain, value, nameof(TrebleGain), nameof(TrebleGainText));
    }
    public string BassGainText => FormatGain(_bassGain);
    public string MidGainText => FormatGain(_midGain);
    public string TrebleGainText => FormatGain(_trebleGain);
    public string BassBandLabel => BandLabel(0, "Bässe");
    public string MidBandLabel => BandLabel(1, "Mitten");
    public string TrebleBandLabel => BandLabel(2, "Höhen");

    public async Task StartAsync()
    {
        try { await _link.StartAsync(); }
        catch (Exception ex) { _actionStatus = FormatSafe(_config.Texts.Status.ActionFailed, ex.Message); OnPropertyChanged(nameof(ActionStatus)); }
        StartUpdateCheckIfEnabled();
    }

    public async Task StopAsync()
    {
        StopUpdates();
        _link.Changed -= HandleLinkChanged;
        try { await _link.StopAsync(); } catch { }
    }

    public Task ConnectAsync() => RunActionAsync(() => _link.ConnectNowAsync());
    public Task RefreshAsync() => RunActionAsync(() => _link.RefreshAsync());
    public Task RefreshDualAsync() => RunActionAsync(() => _link.RefreshDualAsync());

    public async Task ApplyCustomEqAsync()
    {
        if (!CanApplyCustomEq) return;
        await RunActionAsync(async () =>
        {
            var custom = _snap.Device?.EqPresets.FirstOrDefault(p => p.Name.Contains("Custom", StringComparison.OrdinalIgnoreCase));
            if (custom is not null) await _link.SetEqAsync(custom.Id);
            await Task.Delay(180);
            await _link.SetCustomEqAsync(new[] { _bassGain, _midGain, _trebleGain });
            _actionStatus = _config.Texts.Status.ActionSent;
            OnPropertyChanged(nameof(ActionStatus));
        });
    }

    public void ResetCustomEq()
    {
        SetGainSilently(_config.Behavior.CustomEqDefaults, true);
    }

    public void SelectPage(string page)
    {
        if (page != "overview" && page != "sound" && page != "device") return;
        if (_page == page) return;
        _page = page;
        UpdatePageHeader();
        OnPropertyChanged(string.Empty);
    }

    private async Task RunActionAsync(Func<Task> action, string? successMessage = null)
    {
        try
        {
            await action();
            if (successMessage is not null)
            {
                _actionStatus = successMessage;
                OnPropertyChanged(nameof(ActionStatus));
            }
        }
        catch (Exception ex)
        {
            _actionStatus = FormatSafe(_config.Texts.Status.ActionFailed, ex.Message);
            OnPropertyChanged(nameof(ActionStatus));
        }
    }

    private void HandleLinkChanged(LinkSnapshot snapshot)
    {
        if (_dispatcher.CheckAccess()) ApplySnapshot(snapshot);
        else _dispatcher.BeginInvoke(new Action(() => ApplySnapshot(snapshot)), DispatcherPriority.Background);
    }

    private void ApplySnapshot(LinkSnapshot snapshot)
    {
        _applying = true;
        try
        {
            _previousSnap = _snap;
            _snap = snapshot;
            var eqSignature = snapshot.CustomEq is null
                ? ""
                : string.Join(",", snapshot.CustomEq.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
            if (eqSignature.Length > 0 && eqSignature != _lastAppliedCustomEq)
            {
                _lastAppliedCustomEq = eqSignature;
                SetGainSilently(snapshot.CustomEq!, false);
            }
            RebuildDerived(false);
        }
        finally
        {
            _applying = false;
        }
        OnPropertyChanged(string.Empty);
    }

    private void RebuildDerived(bool force)
    {
        var profile = _snap.Device;
        var signature = $"{profile?.BaseCode}|{profile?.Name}|{profile?.SpatialMask}|{_snap.SupportsSpatial}|{_snap.Connected}";
        if (force || signature != _optionSignature)
        {
            _optionSignature = signature;
            var spatial = new List<SpatialOption>();
            foreach (var key in _config.SpatialModes.Order)
            {
                var definition = SpatialCatalog.All.FirstOrDefault(m => m.Key == key);
                if (definition is null || !SpatialCatalog.IsAvailable(profile, key)) continue;
                var label = _config.SpatialModes.Labels.TryGetValue(key, out var configured) ? configured : key;
                spatial.Add(new SpatialOption(key, label, definition.Mode, definition.Head, definition.Bit));
            }
            _spatialOptions = spatial;
            _eqOptions = profile?.EqPresets ?? Array.Empty<EqPresetOption>();
            var stages = profile?.BassStages ?? 5;
            var labels = stages == 3 ? _config.BassLevels.Stages3 : _config.BassLevels.Stages5;
            _bassOptions = Enumerable.Range(1, stages)
                .Select(i => new BassOption(i, i - 1 < labels.Count ? labels[i - 1] : $"Level {i}")).ToArray();
        }

        var battery = new List<BatteryItemView>();
        var headphones = profile?.BaseCode is "B186" or "B170" or "B175" or "B192";
        for (var i = 0; i < _snap.Battery.Length; i++)
        {
            var reading = _snap.Battery[i];
            string label;
            if (headphones)
                label = i == 0 ? _config.Texts.Labels.BatterySingle : $"{_config.Texts.Labels.BatterySingle} {i + 1}";
            else
                label = reading.Slot switch
                {
                    2 => _config.Texts.Labels.BatteryLeft,
                    3 => _config.Texts.Labels.BatteryRight,
                    4 => _config.Texts.Labels.BatteryCase,
                    _ => _config.Texts.Labels.BatterySingle
                };
            battery.Add(new BatteryItemView(label, $"{reading.Percent}%", reading.Charging ? _config.Texts.Labels.Charging : ""));
        }
        _batteryItems = battery;

        _dualDeviceItems = _snap.DualDevices.Select(d =>
        {
            var name = d.IsSelf ? $"{d.Name} · {_config.Texts.Labels.ThisDevice}" : d.Name;
            var status = d.Connected ? _config.Texts.Status.Connected : _config.Texts.Status.NotConnected;
            return new DualDeviceView(name, status, d.Connected, d.IsSelf);
        }).ToArray();
    }

    private void SetGain(ref double field, double value, string propertyName, string textPropertyName)
    {
        var next = Math.Clamp(Math.Round(value), -6, 6);
        if (Math.Abs(field - next) < 0.001) return;
        field = next;
        OnPropertyChanged(propertyName);
        OnPropertyChanged(textPropertyName);
    }

    private void SetGainSilently(double[] values, bool notify)
    {
        _bassGain = Math.Clamp(Math.Round(values[0]), -6, 6);
        _midGain = Math.Clamp(Math.Round(values[1]), -6, 6);
        _trebleGain = Math.Clamp(Math.Round(values[2]), -6, 6);
        if (notify)
        {
            OnPropertyChanged(nameof(BassGain));
            OnPropertyChanged(nameof(MidGain));
            OnPropertyChanged(nameof(TrebleGain));
            OnPropertyChanged(nameof(BassGainText));
            OnPropertyChanged(nameof(MidGainText));
            OnPropertyChanged(nameof(TrebleGainText));
        }
    }

    private void UpdatePageHeader()
    {
        var page = _page switch
        {
            "sound" => _config.Texts.Pages.Sound,
            "device" => _config.Texts.Pages.Device,
            _ => _config.Texts.Pages.Overview
        };
        _pageEyebrow = page.Eyebrow;
        _pageTitle = page.Title;
        _pageSubtitle = page.Subtitle;
    }

    private static string FormatGain(double value) =>
        (value > 0 ? "+" : "") + value.ToString("0", CultureInfo.InvariantCulture) + " dB";

    private string BandLabel(int index, string fallback) =>
        index < _config.Eq.BandLabels.Count ? _config.Eq.BandLabels[index] : fallback;

    private static string FormatSafe(string template, params object[] values)
    {
        try { return string.Format(template, values); }
        catch (FormatException) { return template; }
    }

    private static Brush BrushFor(string key) =>
        Application.Current.Resources[key] as Brush ?? Brushes.Gray;
}
