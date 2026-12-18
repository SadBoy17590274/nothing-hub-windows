using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NothingHub.Config;
using NothingHub.Models;
using NothingHub.Services;
using NothingHub.ViewModels;

namespace NothingHub;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private TrayService? _tray;
    private Icon? _trayIcon;
    private AppConfig? _config;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (UpdateApplier.IsHelperArgument(e.Args))
        {
            if (!UpdateApplier.TryDecodePayload(e.Args, out var payload) || payload is null)
            {
                Shutdown(2);
                return;
            }
            _ = RunUpdateHelperAsync(payload);
            return;
        }
        if (e.Args.Any(a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            var ok = ProtocolSelfTest.Run();
            Shutdown(ok ? 0 : 1);
            return;
        }

        var result = AppConfigLoader.Load();
        _config = result.Config;
        AppConfigLoader.ApplyResources(_config, Resources);

        var updateSelfTestIndex = Array.FindIndex(e.Args, a => a.Equals("--update-selftest", StringComparison.OrdinalIgnoreCase));
        if (updateSelfTestIndex >= 0)
        {
            var outputDirectory = updateSelfTestIndex + 1 < e.Args.Length
                ? e.Args[updateSelfTestIndex + 1]
                : Path.Combine(Environment.CurrentDirectory, "update-selftest");
            _ = RunUpdateSelfTestAsync(outputDirectory, _config);
            return;
        }

        var previewIndex = Array.FindIndex(e.Args, a => a.Equals("--render-preview", StringComparison.OrdinalIgnoreCase));
        if (previewIndex >= 0)
        {
            try { RenderPreviews(e.Args, _config, previewIndex); Shutdown(0); }
            catch (Exception ex) { Console.Error.WriteLine(ex); Shutdown(1); }
            return;
        }

        var createdNew = false;
        _instanceMutex = new Mutex(true, "NothingHub.Windows.SingleInstance", out createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Nothing Hub läuft bereits. Das Fenster lässt sich über das Symbol im Infobereich öffnen.",
                _config.App.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        var demo = e.Args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
        IDeviceLink link = demo ? new DemoLink(_config) : new NothingLink(_config);
        _viewModel = new MainViewModel(link, _config, demo, result.ConfigPath, result.Warning);
        _window = new MainWindow(_viewModel, _config);
        MainWindow = _window;

        try
        {
            var stream = GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!.Stream;
            _trayIcon = new Icon(stream);
            stream.Dispose();
            _tray = new TrayService();
            _tray.Install(_config, _trayIcon, ShowMainWindow, ExitApplication);
        }
        catch
        {
            // The window remains usable even if the notification-area icon cannot be created.
        }

        var width = Math.Min(_config.Behavior.WindowWidth, SystemParameters.WorkArea.Width - 24);
        var height = Math.Min(_config.Behavior.WindowHeight, SystemParameters.WorkArea.Height - 24);
        _window.Width = width;
        _window.Height = height;
        _window.Show();
        var startMinimized = _config.Behavior.StartMinimized ||
                             e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (startMinimized) HideMainWindowToTray();
        _ = _viewModel.StartAsync();
    }

    private async Task RunUpdateHelperAsync(UpdateApplyPayload payload)
    {
        var ok = await UpdateApplier.ApplyAsync(payload);
        Shutdown(ok ? 0 : 1);
    }

    private async Task RunUpdateSelfTestAsync(string outputDirectory, AppConfig config)
    {
        var exitCode = 1;
        try
        {
            Directory.CreateDirectory(outputDirectory);
            using var service = new UpdateService(config, new Version(1, 0, 0));
            var check = await service.CheckForUpdatesAsync(CancellationToken.None);
            Console.WriteLine($"Update self-test: {check.Kind} {(check.Release is null ? check.Error : "v" + check.Release.DisplayVersion)}");
            if (check.Kind != UpdateCheckResultKind.UpdateAvailable || check.Release is null)
            {
                File.WriteAllText(Path.Combine(outputDirectory, "update-selftest.txt"),
                    $"check={check.Kind}; error={check.Error}");
                exitCode = check.Kind == UpdateCheckResultKind.UpToDate ? 2 : 1;
            }
            else
            {
                var prepared = await service.DownloadUpdateAsync(check.Release, null, CancellationToken.None);
                var summary = new
                {
                    result = "ok",
                    version = check.Release.DisplayVersion,
                    installer = prepared.InstallerPath,
                    sha256 = prepared.Sha256,
                    size = new FileInfo(prepared.InstallerPath).Length
                };
                var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(Path.Combine(outputDirectory, "update-selftest.json"), json);
                Console.WriteLine(json);
                exitCode = 0;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            try
            {
                Directory.CreateDirectory(outputDirectory);
                File.WriteAllText(Path.Combine(outputDirectory, "update-selftest-error.txt"), ex.ToString());
            }
            catch { }
        }
        Shutdown(exitCode);
    }

    private static void RenderPreviews(string[] args, AppConfig config, int previewIndex)
    {
        var outputDirectory = previewIndex + 1 < args.Length ? args[previewIndex + 1] : Path.Combine(Environment.CurrentDirectory, "preview");
        Directory.CreateDirectory(outputDirectory);
        var offline = args.Any(a => a.Equals("--offline", StringComparison.OrdinalIgnoreCase));
        var showUpdate = args.Any(a => a.Equals("--with-update", StringComparison.OrdinalIgnoreCase));
        IDeviceLink link = offline ? new OfflinePreviewLink(config) : new DemoLink(config);
        var viewModel = new MainViewModel(link, config, !offline, Path.Combine(outputDirectory, "config.json"), null);
        if (showUpdate) viewModel.PreviewUpdateAvailable("1.2.0");
        var window = new MainWindow(viewModel, config);
        if (window.Content is not FrameworkElement root) throw new InvalidOperationException("Das Fenster besitzt kein Wurzelelement.");
        var width = config.Behavior.WindowWidth;
        var height = config.Behavior.WindowHeight;
        const double scale = 1.25;
        foreach (var (page, name) in new[] { ("overview", "overview"), ("sound", "sound"), ("device", "device") })
        {
            viewModel.SelectPage(page);
            root.Measure(new System.Windows.Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Round(width * scale), (int)Math.Round(height * scale),
                96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var suffix = (offline ? "-offline" : "") + (showUpdate ? "-update" : "");
            var file = Path.Combine(outputDirectory, name + suffix + ".png");
            using var stream = File.Create(file);
            encoder.Save(stream);
            Console.WriteLine("Preview: " + file);
        }
    }

    public void ShowMainWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    public void HideMainWindowToTray()
    {
        _window?.Hide();
        _tray?.ShowBalloon();
    }

    public async void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        _tray?.Dispose();
        _tray = null;
        if (_window is not null)
        {
            _window.AllowClose();
            _window.Close();
        }
        if (_viewModel is not null)
        {
            var stop = _viewModel.StopAsync();
            await Task.WhenAny(stop, Task.Delay(1500));
        }
        _trayIcon?.Dispose();
        _trayIcon = null;
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        if (_instanceMutex is not null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch { }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
        base.OnExit(e);
    }
}
