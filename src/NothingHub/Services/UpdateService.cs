using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NothingHub.Config;
using NothingHub.Models;

namespace NothingHub.Services;

/// <summary>Checks the public GitHub release feed, downloads the signed-by-checksum Inno installer and verifies it.</summary>
public sealed class UpdateService : IDisposable
{
    private static readonly Regex ChecksumLine = new(@"^([0-9a-fA-F]{64})\s+\*?(.+?)\s*$", RegexOptions.Compiled);
    private static readonly Lazy<string> WorkDirectory = new(FindWritableWorkDirectory);
    private readonly AppConfig _config;
    private readonly HttpClient _http;

    public UpdateService(AppConfig config, Version? currentVersionOverride = null)
    {
        _config = config;
        CurrentVersion = currentVersionOverride ?? RuntimeVersion;
        _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("NothingHub-Windows-Updater/" + CurrentVersionText);
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public Version CurrentVersion { get; }
    public string CurrentVersionText => FormatVersion(CurrentVersion);
    public static Version RuntimeVersion { get; } = ReadRuntimeVersion();
    public static string RuntimeVersionText => FormatVersion(RuntimeVersion);
    public static string GetWorkDirectory() => WorkDirectory.Value;

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken)
    {
        if (!_config.Updates.Enabled)
            return new UpdateCheckResult(UpdateCheckResultKind.Disabled, null, null);
        if (!Uri.TryCreate(_config.Updates.ApiUrl, UriKind.Absolute, out var apiUri) ||
            (apiUri.Scheme != Uri.UriSchemeHttps && apiUri.Scheme != Uri.UriSchemeHttp))
            return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, "Ungültige Update-API-URL in der Konfiguration.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var response = await _http.GetAsync(apiUri, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(UpdateCheckResultKind.Failed, null,
                    $"GitHub antwortet mit HTTP {(int)response.StatusCode}.");
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            var root = document.RootElement;
            var tag = GetString(root, "tag_name");
            if (!TryParseVersion(tag, out var latest))
                return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, "Der Release-Tag ist keine gültige Version.");
            if (latest <= CurrentVersion)
                return new UpdateCheckResult(UpdateCheckResultKind.UpToDate, null, null, latest);

            var assets = new List<UpdateAsset>();
            if (root.TryGetProperty("assets", out var assetsElement) && assetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsElement.EnumerateArray())
                {
                    var name = GetString(asset, "name");
                    var url = GetString(asset, "browser_download_url");
                    if (string.IsNullOrWhiteSpace(name) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
                    long size = 0;
                    if (asset.TryGetProperty("size", out var sizeElement)) sizeElement.TryGetInt64(out size);
                    assets.Add(new UpdateAsset(name, uri, size));
                }
            }

            var installer = SelectInstallerAsset(assets);
            if (installer is null)
                return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, "Der Release enthält keinen Windows-Installer.");
            var checksumAsset = assets.FirstOrDefault(a => a.Name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
            var releasePageText = GetString(root, "html_url");
            if (!Uri.TryCreate(releasePageText, UriKind.Absolute, out var releasePage))
                Uri.TryCreate(_config.Updates.ReleasesPage, UriKind.Absolute, out releasePage);
            var title = GetString(root, "name");
            if (string.IsNullOrWhiteSpace(title)) title = "Nothing Hub v" + FormatVersion(latest);
            var release = new UpdateRelease(latest, tag!, title, installer.Name, installer.DownloadUri,
                installer.Size, checksumAsset?.DownloadUri, releasePage ?? apiUri);
            return new UpdateCheckResult(UpdateCheckResultKind.UpdateAvailable, release, null, latest);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, "Zeitüberschreitung bei der Verbindung zu GitHub.");
        }
        catch (HttpRequestException ex)
        {
            return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException)
        {
            return new UpdateCheckResult(UpdateCheckResultKind.Failed, null, ex.Message);
        }
    }

    public async Task<PreparedUpdate> DownloadUpdateAsync(UpdateRelease release, IProgress<UpdateDownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var installerName = release.InstallerName;
        if (string.IsNullOrWhiteSpace(installerName) || Path.GetFileName(installerName) != installerName ||
            installerName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidDataException("Ungültiger Installer-Dateiname im Release.");

        var tag = new string(release.TagName.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_').ToArray());
        if (tag.Length == 0 || tag.All(c => c == '.')) tag = "update";
        var directory = Path.Combine(GetWorkDirectory(), tag);
        Directory.CreateDirectory(directory);
        var targetPath = Path.Combine(directory, installerName);
        var temporaryPath = targetPath + ".part";

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        var token = timeout.Token;
        var moved = false;
        try
        {
            using (var response = await _http.GetAsync(release.InstallerUri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength ?? (release.InstallerSize > 0 ? release.InstallerSize : (long?)null);
                await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                await using var output = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                var buffer = new byte[81920];
                long received = 0;
                long lastReport = 0;
                var lastPercent = -1;
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                    received += read;
                    if (total is > 0)
                    {
                        var percent = (int)Math.Clamp(received * 100 / total.Value, 0, 100);
                        if (percent != lastPercent)
                        {
                            lastPercent = percent;
                            progress?.Report(new UpdateDownloadProgress(received, total));
                        }
                    }
                    else if (received - lastReport >= 512 * 1024)
                    {
                        lastReport = received;
                        progress?.Report(new UpdateDownloadProgress(received, null));
                    }
                }
                progress?.Report(new UpdateDownloadProgress(received, total ?? received));
                if (total is > 0 && received != total.Value)
                    throw new IOException("Der Download wurde unvollständig übertragen.");
                await output.FlushAsync(token).ConfigureAwait(false);
            }
            File.Move(temporaryPath, targetPath, true);
            moved = true;

            if (release.ChecksumsUri is null)
                throw new InvalidDataException("Im Release fehlt die Prüfsummendatei SHA256SUMS.txt.");
            using var checksumTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            checksumTimeout.CancelAfter(TimeSpan.FromSeconds(20));
            var checksumText = await _http.GetStringAsync(release.ChecksumsUri, checksumTimeout.Token).ConfigureAwait(false);
            var checksums = ParseChecksums(checksumText);
            if (!checksums.TryGetValue(installerName, out var expected))
                throw new InvalidDataException("Für den Installer fehlt eine SHA-256-Prüfsumme.");

            string actual;
            await using (var verifyStream = new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            {
                var hash = await SHA256.HashDataAsync(verifyStream, token).ConfigureAwait(false);
                actual = Convert.ToHexString(hash).ToLowerInvariant();
            }
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(actual)))
                throw new InvalidDataException("Die SHA-256-Prüfsumme des Updates stimmt nicht überein.");
            return new PreparedUpdate(release.DisplayVersion, targetPath, actual);
        }
        catch
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
            if (moved)
            {
                try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }
            }
            throw;
        }
    }

    public static UpdateAsset? SelectInstallerAsset(IEnumerable<UpdateAsset> assets) =>
        assets.Where(a => a.Name.StartsWith("NothingHub-Setup-", StringComparison.OrdinalIgnoreCase) &&
                          a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                          Path.GetFileName(a.Name) == a.Name)
            .OrderByDescending(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

    public static Dictionary<string, string> ParseChecksums(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var match = ChecksumLine.Match(line);
            if (!match.Success) continue;
            var name = match.Groups[2].Value.Trim();
            if (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
            if (Path.GetFileName(name) != name) continue;
            result[name] = match.Groups[1].Value.ToLowerInvariant();
        }
        return result;
    }

    public static bool IsNewerVersion(string? tag, Version current) =>
        TryParseVersion(tag, out var parsed) && parsed > current;

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase)) value = value.Substring(1);
        var suffixIndex = value.IndexOfAny(new[] { '+', '-' });
        if (suffixIndex >= 0) value = value.Substring(0, suffixIndex);
        if (!Version.TryParse(value, out var parsed)) return false;
        version = new Version(Math.Max(0, parsed.Major), Math.Max(0, parsed.Minor), Math.Max(0, parsed.Build));
        return true;
    }

    public static string FormatVersion(Version version) =>
        $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";

    private static Version ReadRuntimeVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(UpdateService).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (TryParseVersion(informational, out var parsed)) return parsed;
        var version = assembly.GetName().Version ?? new Version(1, 0, 0);
        return new Version(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string FindWritableWorkDirectory()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NothingHub", "updates"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NothingHub", "updates"),
            Path.Combine(AppConfigLoader.ConfigDirectory, "updates"),
            Path.Combine(Path.GetTempPath(), "NothingHub", "updates")
        };
        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                Directory.CreateDirectory(candidate);
                var probe = Path.Combine(candidate, ".write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return candidate;
            }
            catch
            {
                // Try the next writable location (important for portable/read-only installs).
            }
        }
        throw new IOException("Kein beschreibbarer Update-Ordner gefunden.");
    }

    public void Dispose() => _http.Dispose();
}
