using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using NothingHub.Config;
using NothingHub.Models;
using NothingHub.Services;

namespace NothingHub.ViewModels;

public sealed partial class MainViewModel
{
    private static readonly string[] UpdatePropertyNames =
    {
        nameof(UpdateBannerVisible), nameof(UpdateBannerDismissVisible), nameof(UpdateBannerTitle),
        nameof(UpdateBannerSubtitle), nameof(UpdatePrimaryButtonText), nameof(CanRunUpdatePrimary),
        nameof(UpdateActionVisible), nameof(UpdateProgressVisible), nameof(UpdateProgressPercent),
        nameof(UpdateProgressText), nameof(UpdateStatusText), nameof(UpdateStatusBrush),
        nameof(CanCheckForUpdates), nameof(UpdateReleaseLinkVisible), nameof(UpdateReleaseUrl)
    };

    private UpdateService _updates = null!;
    private CancellationTokenSource _updateLifetime = null!;
    private UpdateRelease? _availableRelease;
    private PreparedUpdate? _preparedUpdate;
    private string _updateState = "idle";
    private string _updateError = "";
    private double _updateProgressPercent;
    private bool _updateBannerDismissed;
    private bool _isInstallingUpdate;

    private UpdateTexts UpdateTexts => _config.Texts.Update;

    private void InitializeUpdates(AppConfig config)
    {
        _updates = new UpdateService(config);
        _updateLifetime = new CancellationTokenSource();
        _updateState = config.Updates.Enabled ? "idle" : "disabled";
    }

    public bool UpdateBannerVisible => !_updateBannerDismissed && _availableRelease is not null &&
                                       _updateState is "available" or "downloading" or "ready";
    public bool UpdateBannerDismissVisible => UpdateBannerVisible;
    public bool UpdateActionVisible => _availableRelease is not null &&
                                       _updateState is "available" or "downloading" or "ready";
    public bool UpdateProgressVisible => _updateState is "downloading" or "ready" or "installing";
    public bool CanCheckForUpdates => _config.Updates.Enabled &&
                                      _updateState is not ("checking" or "downloading" or "installing");
    public bool CanRunUpdatePrimary => _availableRelease is not null &&
                                       _updateState is "available" or "ready";
    public bool UpdateReleaseLinkVisible => _availableRelease is not null &&
                                            _updateState is "available" or "downloading" or "ready";
    public double UpdateProgressPercent => Math.Clamp(_updateProgressPercent, 0, 100);
    public string UpdateProgressText =>
        Math.Clamp(_updateProgressPercent, 0, 100).ToString("0", CultureInfo.InvariantCulture) + " %";
    public string UpdateReleaseUrl => _availableRelease?.ReleasePage.AbsoluteUri ?? _config.Updates.ReleasesPage;

    public string UpdateStatusText
    {
        get
        {
            var t = UpdateTexts;
            var version = _availableRelease?.DisplayVersion ?? "";
            return _updateState switch
            {
                "disabled" => t.Disabled,
                "checking" => t.Checking,
                "uptodate" => FormatSafe(t.UpToDate, _updates.CurrentVersionText),
                "available" => string.IsNullOrEmpty(_updateError)
                    ? FormatSafe(t.Available, version, _updates.CurrentVersionText)
                    : FormatSafe(t.Failed, _updateError),
                "downloading" => FormatSafe(t.Downloading, (int)Math.Round(_updateProgressPercent)),
                "verifying" => t.Verifying,
                "ready" => string.IsNullOrEmpty(_updateError)
                    ? FormatSafe(t.Ready, version)
                    : FormatSafe(t.Failed, _updateError),
                "installing" => t.InstallingStatus,
                "error" or "autoerror" => FormatSafe(t.Error, _updateError),
                _ => t.Idle
            };
        }
    }

    public Brush UpdateStatusBrush
    {
        get
        {
            if (_updateState is "error" or "autoerror" || !string.IsNullOrEmpty(_updateError))
                return BrushFor("WarningBrush");
            if (_updateState == "uptodate") return BrushFor("SuccessBrush");
            return BrushFor("TextSecondaryBrush");
        }
    }

    public string UpdateBannerTitle => _updateState switch
    {
        "available" => FormatSafe(UpdateTexts.AvailableBanner, _availableRelease?.DisplayVersion ?? ""),
        "downloading" => UpdateTexts.DownloadingBanner,
        "ready" => FormatSafe(UpdateTexts.ReadyBanner, _availableRelease?.DisplayVersion ?? ""),
        _ => ""
    };

    public string UpdateBannerSubtitle => _updateState switch
    {
        "available" => FormatSafe(UpdateTexts.BannerHint, _availableRelease?.DisplayVersion ?? ""),
        "downloading" => FormatSafe(UpdateTexts.Downloading, (int)Math.Round(_updateProgressPercent)),
        "ready" => UpdateTexts.ReadyHint,
        _ => ""
    };

    public string UpdatePrimaryButtonText => _updateState switch
    {
        "downloading" => UpdateTexts.Working,
        "ready" => UpdateTexts.Install,
        "installing" => UpdateTexts.Installing,
        _ => UpdateTexts.Download
    };

    private void StartUpdateCheckIfEnabled()
    {
        if (!_config.Updates.Enabled || !_config.Updates.CheckOnStartup) return;
        _ = AutoCheckForUpdatesAsync();
    }

    private async Task AutoCheckForUpdatesAsync()
    {
        try
        {
            if (_config.Updates.CheckDelaySeconds > 0)
                await Task.Delay(TimeSpan.FromSeconds(_config.Updates.CheckDelaySeconds), _updateLifetime.Token);
            await CheckForUpdatesCoreAsync(manual: false);
        }
        catch (OperationCanceledException) { }
    }

    private void StopUpdates()
    {
        try { _updateLifetime.Cancel(); } catch { }
        _updates.Dispose();
    }

    public Task CheckForUpdatesAsync() => CheckForUpdatesCoreAsync(manual: true);

    private async Task CheckForUpdatesCoreAsync(bool manual)
    {
        if (!_config.Updates.Enabled)
        {
            _updateState = "disabled";
            RaiseUpdateState();
            return;
        }
        if (_updateState is "checking" or "downloading" or "installing") return;

        _updateState = "checking";
        _updateError = "";
        if (manual) _updateBannerDismissed = false;
        RaiseUpdateState();
        try
        {
            var result = await _updates.CheckForUpdatesAsync(_updateLifetime.Token);
            switch (result.Kind)
            {
                case UpdateCheckResultKind.UpdateAvailable when result.Release is not null:
                    _availableRelease = result.Release;
                    _preparedUpdate = null;
                    _updateProgressPercent = 0;
                    _updateState = "available";
                    _updateBannerDismissed = false;
                    break;
                case UpdateCheckResultKind.UpToDate:
                    _availableRelease = null;
                    _preparedUpdate = null;
                    _updateState = "uptodate";
                    break;
                case UpdateCheckResultKind.Disabled:
                    _updateState = "disabled";
                    break;
                default:
                    _updateState = manual ? "error" : "autoerror";
                    _updateError = result.Error ?? "Unbekannter Fehler.";
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            if (_updateLifetime.IsCancellationRequested) return;
            _updateState = manual ? "error" : "autoerror";
            _updateError = "Zeitüberschreitung.";
        }
        catch (Exception ex)
        {
            _updateState = manual ? "error" : "autoerror";
            _updateError = ex.Message;
        }
        finally
        {
            RaiseUpdateState();
        }
    }

    public void DismissUpdateBanner()
    {
        _updateBannerDismissed = true;
        RaiseUpdateState();
    }

    public async Task RunPrimaryUpdateActionAsync()
    {
        if (_availableRelease is null) return;
        if (_updateState == "available")
            await DownloadUpdateCoreAsync();
        else if (_updateState == "ready" && _preparedUpdate is not null)
            await InstallPreparedUpdateAsync();
    }

    private async Task DownloadUpdateCoreAsync()
    {
        if (_availableRelease is null) return;
        _updateState = "downloading";
        _updateError = "";
        _preparedUpdate = null;
        _updateProgressPercent = 0;
        RaiseUpdateState();

        var progress = new Progress<UpdateDownloadProgress>(p =>
        {
            if (_updateState != "downloading") return;
            if (p.TotalBytes is > 0)
                _updateProgressPercent = Math.Clamp(p.BytesReceived * 100.0 / p.TotalBytes.Value, 0, 100);
            OnPropertyChanged(nameof(UpdateProgressPercent));
            OnPropertyChanged(nameof(UpdateProgressText));
            OnPropertyChanged(nameof(UpdateStatusText));
            OnPropertyChanged(nameof(UpdateBannerSubtitle));
        });

        try
        {
            var prepared = await _updates.DownloadUpdateAsync(_availableRelease, progress, _updateLifetime.Token);
            _preparedUpdate = prepared;
            _updateProgressPercent = 100;
            _updateState = "ready";
            _updateError = "";
        }
        catch (OperationCanceledException)
        {
            if (_updateLifetime.IsCancellationRequested) return;
            _updateState = "available";
            _updateError = "Download abgebrochen.";
            _updateProgressPercent = 0;
        }
        catch (Exception ex)
        {
            _updateState = "available";
            _updateError = ex.Message;
            _updateProgressPercent = 0;
        }
        RaiseUpdateState();
    }

    private async Task InstallPreparedUpdateAsync()
    {
        if (_preparedUpdate is null || _isInstallingUpdate) return;
        _isInstallingUpdate = true;
        _updateState = "installing";
        _updateError = "";
        RaiseUpdateState();
        try
        {
            var processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath) ||
                !Path.GetFileName(processPath).Equals("NothingHub.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Die Update-Installation ist nur aus der veröffentlichten NothingHub.exe möglich.");

            var installDirectory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var installerDirectory = Path.GetDirectoryName(_preparedUpdate.InstallerPath)!;
            var helperPath = Path.Combine(installerDirectory,
                $"NothingHubUpdater-{Environment.ProcessId}-{DateTime.UtcNow.Ticks}.exe");
            // A running EXE locks its own file. The helper therefore runs from a copy in the update
            // directory so Inno Setup is allowed to replace NothingHub.exe in the install directory.
            await Task.Run(() => File.Copy(processPath, helperPath, true));
            var payload = new UpdateApplyPayload
            {
                InstallerPath = _preparedUpdate.InstallerPath,
                InstallDirectory = installDirectory,
                LogPath = Path.Combine(installerDirectory, "install.log"),
                Version = _preparedUpdate.DisplayVersion,
                WaitForProcessId = Environment.ProcessId
            };
            var startInfo = new ProcessStartInfo
            {
                FileName = helperPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = installerDirectory
            };
            startInfo.ArgumentList.Add("--apply-update");
            startInfo.ArgumentList.Add(UpdateApplier.EncodePayload(payload));
            using var helper = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Der Update-Helfer konnte nicht gestartet werden.");
            if (helper.WaitForExit(250))
                throw new InvalidOperationException($"Der Update-Helfer wurde unerwartet beendet (Code {helper.ExitCode}).");
            if (Application.Current is App app) app.ExitApplication();
            else throw new InvalidOperationException("Die Anwendung kann für das Update nicht beendet werden.");
        }
        catch (Exception ex)
        {
            _isInstallingUpdate = false;
            _updateState = "ready";
            _updateError = ex.Message;
            RaiseUpdateState();
        }
    }

    /// <summary>Used by the offline screenshot renderer to preview the update banner without network access.</summary>
    public void PreviewUpdateAvailable(string tag)
    {
        if (!UpdateService.TryParseVersion(tag, out var version)) return;
        var display = UpdateService.FormatVersion(version);
        _availableRelease = new UpdateRelease(
            version, "v" + display, "Nothing Hub v" + display,
            $"NothingHub-Setup-{display}-win-x64.exe",
            new Uri("https://example.invalid/update.exe"), 0, null,
            new Uri(_config.Updates.ReleasesPage));
        _updateState = "available";
        _updateError = "";
        _updateBannerDismissed = false;
        RaiseUpdateState();
    }

    private void RaiseUpdateState()
    {
        foreach (var propertyName in UpdatePropertyNames)
            OnPropertyChanged(propertyName);
    }
}
