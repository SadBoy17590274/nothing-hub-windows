using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NothingHub.Services;

public sealed class UpdateApplyPayload
{
    public string InstallerPath { get; set; } = "";
    public string InstallDirectory { get; set; } = "";
    public string LogPath { get; set; } = "";
    public string Version { get; set; } = "";
    public int WaitForProcessId { get; set; }
}

/// <summary>
/// Runs as a second, windowless instance of NothingHub.exe while the primary window closes.
/// It starts the silent Inno Setup update, preserves a portable install-directory config and relaunches the app.
/// </summary>
public static class UpdateApplier
{
    public static bool IsHelperArgument(string[] args) =>
        args.Any(a => a.Equals("--apply-update", StringComparison.OrdinalIgnoreCase));

    public static string EncodePayload(UpdateApplyPayload payload) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload)));

    public static bool TryDecodePayload(string[] args, out UpdateApplyPayload? payload)
    {
        payload = null;
        var index = Array.FindIndex(args, a => a.Equals("--apply-update", StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index + 1 >= args.Length) return false;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(args[index + 1]));
            payload = JsonSerializer.Deserialize<UpdateApplyPayload>(json);
            return payload is not null && !string.IsNullOrWhiteSpace(payload.InstallerPath) &&
                   !string.IsNullOrWhiteSpace(payload.InstallDirectory) && !string.IsNullOrWhiteSpace(payload.LogPath);
        }
        catch
        {
            payload = null;
            return false;
        }
    }

    public static async Task<bool> ApplyAsync(UpdateApplyPayload payload)
    {
        void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(payload.LogPath)!);
                File.AppendAllText(payload.LogPath, $"{DateTime.Now:O} {message}{Environment.NewLine}");
            }
            catch { }
        }

        string? backupPath = null;
        var configPath = Path.Combine(payload.InstallDirectory, "config", "app-config.json");
        try
        {
            Log($"Updater helper started for v{payload.Version}.");
            if (payload.WaitForProcessId > 0)
            {
                try
                {
                    using var parent = Process.GetProcessById(payload.WaitForProcessId);
                    using var waitLimit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    await parent.WaitForExitAsync(waitLimit.Token).ConfigureAwait(false);
                    Log("Previous Nothing Hub process exited.");
                }
                catch (ArgumentException) { }
                catch (OperationCanceledException) { Log("Waiting for the previous process timed out; continuing."); }
            }

            if (!File.Exists(payload.InstallerPath))
                throw new FileNotFoundException("Installer nicht gefunden.", payload.InstallerPath);
            if (File.Exists(configPath))
            {
                backupPath = payload.InstallerPath + ".config.bak";
                File.Copy(configPath, backupPath, true);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = payload.InstallerPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(payload.InstallerPath)!
            };
            foreach (var argument in new[]
                     {
                         "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-",
                         "/DIR=" + payload.InstallDirectory, "/LOG=" + payload.LogPath
                     })
                startInfo.ArgumentList.Add(argument);

            Log("Starting installer.");
            using var installer = Process.Start(startInfo) ?? throw new InvalidOperationException("Installer konnte nicht gestartet werden.");
            using var installLimit = new CancellationTokenSource(TimeSpan.FromMinutes(8));
            await installer.WaitForExitAsync(installLimit.Token).ConfigureAwait(false);
            Log($"Installer exited with code {installer.ExitCode}.");
            if (installer.ExitCode != 0)
            {
                RelaunchApplication(payload, Log);
                return false;
            }

            if (backupPath is not null && File.Exists(backupPath) && File.Exists(configPath))
            {
                File.Copy(backupPath, configPath, true);
                try { File.Delete(backupPath); } catch { }
                Log("Portable configuration restored.");
            }
            Log("Update installed successfully.");
            RelaunchApplication(payload, Log);
            return true;
        }
        catch (Exception ex)
        {
            Log("Update failed: " + ex);
            RelaunchApplication(payload, Log);
            return false;
        }
    }

    private static void RelaunchApplication(UpdateApplyPayload payload, Action<string> log)
    {
        try
        {
            var executable = Path.Combine(payload.InstallDirectory, "NothingHub.exe");
            if (!File.Exists(executable))
            {
                log("Relaunch skipped: NothingHub.exe not found.");
                return;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = payload.InstallDirectory,
                UseShellExecute = false
            });
            log("Nothing Hub relaunched.");
        }
        catch (Exception ex)
        {
            log("Relaunch failed: " + ex.Message);
        }
    }
}
