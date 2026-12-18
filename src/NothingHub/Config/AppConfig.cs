using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;

namespace NothingHub.Config;

public sealed class AppConfig
{
    public int SchemaVersion { get; set; } = 1;
    public AppInfo App { get; set; } = new();
    public LinksConfig Links { get; set; } = new();
    public UpdatesConfig Updates { get; set; } = new();
    public ThemeConfig Theme { get; set; } = new();
    public BehaviorConfig Behavior { get; set; } = new();
    public TextsConfig Texts { get; set; } = new();
    public List<AncModeConfig> AncModes { get; set; } = new();
    public SpatialConfig SpatialModes { get; set; } = new();
    public BassConfig BassLevels { get; set; } = new();
    public EqConfig Eq { get; set; } = new();
}

public sealed class AppInfo
{
    public string Name { get; set; } = "Nothing Hub";
    public string WindowTitle { get; set; } = "Nothing Hub — Windows";
    public string Version { get; set; } = "1.0.0";
}

public sealed class LinksConfig
{
    public string Repository { get; set; } = "";
    public string Releases { get; set; } = "";
    public string Issues { get; set; } = "";
    public string BluetoothSettings { get; set; } = "ms-settings:bluetooth";
}

public sealed class UpdatesConfig
{
    public bool Enabled { get; set; } = true;
    public bool CheckOnStartup { get; set; } = true;
    public int CheckDelaySeconds { get; set; } = 4;
    public string ApiUrl { get; set; } = "";
    public string ReleasesPage { get; set; } = "";
}

public sealed class ThemeConfig
{
    public string Background { get; set; } = "#070707";
    public string Sidebar { get; set; } = "#0B0B0B";
    public string Surface { get; set; } = "#111111";
    public string SurfaceRaised { get; set; } = "#191919";
    public string SurfaceHover { get; set; } = "#222222";
    public string Stroke { get; set; } = "#282828";
    public string StrokeStrong { get; set; } = "#3B3B3B";
    public string TextPrimary { get; set; } = "#F3F1EC";
    public string TextSecondary { get; set; } = "#A3A19B";
    public string TextTertiary { get; set; } = "#6D6C68";
    public string Accent { get; set; } = "#D71921";
    public string AccentText { get; set; } = "#FFFFFF";
    public string Success { get; set; } = "#9BDD8A";
    public string Danger { get; set; } = "#FF6B63";
    public string Warning { get; set; } = "#F2C86B";
}

public sealed class BehaviorConfig
{
    public double WindowWidth { get; set; } = 1200;
    public double WindowHeight { get; set; } = 840;
    public double MinWidth { get; set; } = 1000;
    public double MinHeight { get; set; } = 660;
    public int PollIntervalSeconds { get; set; } = 20;
    public int ReconnectDelaySeconds { get; set; } = 6;
    public int ConnectTimeoutSeconds { get; set; } = 8;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartMinimized { get; set; }
    public double[] CustomEqDefaults { get; set; } = { 0, 0, 0 };
}

public sealed class TextsConfig
{
    public string Tagline { get; set; } = "";
    public string DemoBadge { get; set; } = "DEMO";
    public NavTexts Nav { get; set; } = new();
    public PagesTexts Pages { get; set; } = new();
    public StatusTexts Status { get; set; } = new();
    public LabelTexts Labels { get; set; } = new();
    public ButtonTexts Buttons { get; set; } = new();
    public TrayTexts Tray { get; set; } = new();
    public UpdateTexts Update { get; set; } = new();
}

public sealed class NavTexts
{
    public string Overview { get; set; } = "Übersicht";
    public string Sound { get; set; } = "Klang & EQ";
    public string Device { get; set; } = "Gerät & Info";
}

public sealed class PagesTexts
{
    public PageText Overview { get; set; } = new();
    public PageText Sound { get; set; } = new();
    public PageText Device { get; set; } = new();
}

public sealed class PageText
{
    public string Eyebrow { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
}

public sealed class StatusTexts
{
    public string Idle { get; set; } = "Bereit.";
    public string Scanning { get; set; } = "Suche gekoppelte Nothing-Geräte …";
    public string Connecting { get; set; } = "Verbinde mit {0} …";
    public string Connected { get; set; } = "Verbunden";
    public string Waiting { get; set; } = "Kein erreichbares Nothing-Gerät gefunden.";
    public string NoPaired { get; set; } = "Kein gekoppeltes Nothing-/CMF-Gerät gefunden.";
    public string NotConnected { get; set; } = "Nicht verbunden";
    public string Stopped { get; set; } = "Getrennt.";
    public string Error { get; set; } = "Verbindung fehlgeschlagen: {0}";
    public string Demo { get; set; } = "Demo-Modus – simulierte Daten.";
    public string ActionFailed { get; set; } = "Aktion fehlgeschlagen: {0}";
    public string ReconnectHint { get; set; } = "";
    public string Unsupported { get; set; } = "Nicht unterstützt.";
    public string ActionSent { get; set; } = "Gesendet.";
}

public sealed class LabelTexts
{
    public string Battery { get; set; } = "AKKU";
    public string BatteryLive { get; set; } = "LIVE";
    public string BatteryLeft { get; set; } = "Links";
    public string BatteryRight { get; set; } = "Rechts";
    public string BatteryCase { get; set; } = "Case";
    public string BatterySingle { get; set; } = "Akku";
    public string Charging { get; set; } = "LÄDT";
    public string ThisDevice { get; set; } = "Dieses Gerät";
    public string Model { get; set; } = "Modell";
    public string Base { get; set; } = "Modellcode";
    public string Firmware { get; set; } = "Firmware";
    public string Bluetooth { get; set; } = "Bluetooth";
    public string Connection { get; set; } = "Verbindung";
    public string NotAvailable { get; set; } = "—";
    public string AncTitle { get; set; } = "";
    public string AncSubtitle { get; set; } = "";
    public string AncNote { get; set; } = "";
    public string SpatialTitle { get; set; } = "";
    public string SpatialSubtitle { get; set; } = "";
    public string SpatialUnavailable { get; set; } = "";
    public string QuickTitle { get; set; } = "";
    public string QuickSubtitle { get; set; } = "";
    public string LowLatency { get; set; } = "";
    public string LowLatencyHint { get; set; } = "";
    public string Dual { get; set; } = "";
    public string DualHint { get; set; } = "";
    public string BassTitle { get; set; } = "";
    public string BassSubtitle { get; set; } = "";
    public string BassOff { get; set; } = "Aus";
    public string BassOn { get; set; } = "Aktiv";
    public string EqTitle { get; set; } = "";
    public string EqSubtitle { get; set; } = "";
    public string CustomEqTitle { get; set; } = "";
    public string CustomEqSubtitle { get; set; } = "";
    public string DeviceTitle { get; set; } = "";
    public string DeviceSubtitle { get; set; } = "";
    public string DualListTitle { get; set; } = "";
    public string DualListEmpty { get; set; } = "";
    public string DualListRefresh { get; set; } = "";
    public string InfoTitle { get; set; } = "";
    public string InfoSubtitle { get; set; } = "";
    public string AboutTitle { get; set; } = "";
    public string ConfigPath { get; set; } = "";
    public string Disclaimer { get; set; } = "";
    public string NoExtras { get; set; } = "";
}

public sealed class ButtonTexts
{
    public string Connect { get; set; } = "Verbinden";
    public string Reconnect { get; set; } = "Neu verbinden";
    public string Refresh { get; set; } = "Aktualisieren";
    public string ApplyEq { get; set; } = "Anwenden";
    public string ResetEq { get; set; } = "Zurücksetzen";
    public string BluetoothSettings { get; set; } = "Bluetooth-Einstellungen öffnen";
    public string OpenConfig { get; set; } = "Konfigurationsordner öffnen";
    public string OpenRepo { get; set; } = "GitHub öffnen";
    public string Quit { get; set; } = "Beenden";
}

public sealed class TrayTexts
{
    public string Tooltip { get; set; } = "Nothing Hub";
    public string Open { get; set; } = "Öffnen";
    public string Exit { get; set; } = "Beenden";
    public string BalloonTitle { get; set; } = "Nothing Hub";
    public string BalloonText { get; set; } = "";
}

public sealed class UpdateTexts
{
    public string Title { get; set; } = "Updates";
    public string Subtitle { get; set; } = "";
    public string CurrentLabel { get; set; } = "Installiert";
    public string Check { get; set; } = "Nach Updates suchen";
    public string Download { get; set; } = "Update herunterladen";
    public string Install { get; set; } = "Installieren & neu starten";
    public string Working { get; set; } = "Wird geladen …";
    public string Installing { get; set; } = "Wird installiert …";
    public string InstallingStatus { get; set; } = "";
    public string Idle { get; set; } = "Automatische Update-Prüfung ist aktiv.";
    public string Disabled { get; set; } = "Update-Prüfung deaktiviert.";
    public string Checking { get; set; } = "Suche nach Updates …";
    public string UpToDate { get; set; } = "Nothing Hub v{0} ist aktuell.";
    public string Available { get; set; } = "Update v{0} verfügbar (installiert: v{1}).";
    public string AvailableBanner { get; set; } = "Update v{0} verfügbar";
    public string BannerHint { get; set; } = "Neue Version v{0}.";
    public string Downloading { get; set; } = "Update wird heruntergeladen … {0} %";
    public string DownloadingBanner { get; set; } = "Update wird heruntergeladen …";
    public string Verifying { get; set; } = "Download wird geprüft …";
    public string Ready { get; set; } = "Update v{0} ist bereit zur Installation.";
    public string ReadyBanner { get; set; } = "Update v{0} bereit";
    public string ReadyHint { get; set; } = "";
    public string Error { get; set; } = "Update-Prüfung nicht möglich: {0}";
    public string Failed { get; set; } = "Update fehlgeschlagen: {0}";
    public string Later { get; set; } = "Später";
    public string OpenRelease { get; set; } = "Release-Seite öffnen";
}

public sealed class AncModeConfig
{
    public int Value { get; set; }
    public string Label { get; set; } = "";
}

public sealed class SpatialConfig
{
    public Dictionary<string, string> Labels { get; set; } = new();
    public List<string> Order { get; set; } = new();
}

public sealed class BassConfig
{
    public List<string> Stages3 { get; set; } = new();
    public List<string> Stages5 { get; set; } = new();
}

public sealed class EqConfig
{
    public List<string> BandLabels { get; set; } = new();
}

public sealed class ConfigurationResult
{
    public required AppConfig Config { get; init; }
    public required string ConfigPath { get; init; }
    public string? Warning { get; init; }
}

public static class AppConfigLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static string ActiveConfigPath { get; private set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NothingHub", "config.json");

    public static string ConfigDirectory => Path.GetDirectoryName(ActiveConfigPath) ?? AppContext.BaseDirectory;

    public static IEnumerable<string> CandidatePaths()
    {
        var overrideDir = Environment.GetEnvironmentVariable("NOTHINGHUB_CONFIG_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir))
            yield return Path.Combine(overrideDir, "config.json");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NothingHub", "config.json");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NothingHub", "config.json");
        yield return Path.Combine(AppContext.BaseDirectory, "config", "app-config.json");
    }

    public static string DefaultConfigJson()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("NothingHub.app-config.json")
            ?? throw new InvalidOperationException("Eingebettete Standardkonfiguration fehlt.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static ConfigurationResult Load()
    {
        var defaultJson = DefaultConfigJson();
        var effective = defaultJson;
        string? warning = null;
        string? path = null;
        Exception? lastError = null;
        foreach (var candidate in CandidatePaths())
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(candidate)!);
                if (!File.Exists(candidate))
                    File.WriteAllText(candidate, defaultJson, new UTF8Encoding(false));
                var userText = File.ReadAllText(candidate, Encoding.UTF8);
                effective = userText;
                path = candidate;
                break;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }
        if (path is null)
        {
            path = CandidatePaths().First();
            warning = $"Kein beschreibbarer Konfigurationsordner gefunden – Standardwerte sind aktiv ({lastError?.Message}).";
        }
        else
        {
            ActiveConfigPath = path;
            try
            {
                var defaults = JsonNode.Parse(defaultJson)?.AsObject()
                    ?? throw new InvalidDataException("Standardkonfiguration ist ungültig.");
                var user = JsonNode.Parse(effective)?.AsObject()
                    ?? throw new InvalidDataException("Die Konfiguration muss ein JSON-Objekt sein.");
                Merge(defaults, user);
                effective = defaults.ToJsonString();
            }
            catch (Exception ex)
            {
                effective = defaultJson;
                warning = $"config.json konnte nicht gelesen werden – Standardwerte sind aktiv ({ex.Message}).";
            }
        }

        var config = JsonSerializer.Deserialize<AppConfig>(effective, JsonOptions)
            ?? throw new InvalidOperationException("Konfiguration konnte nicht geladen werden.");
        Sanitize(config);
        return new ConfigurationResult { Config = config, ConfigPath = path, Warning = warning };
    }

    private static void Merge(JsonObject defaults, JsonObject user)
    {
        foreach (var pair in user.ToList())
        {
            if (pair.Value is JsonObject userObject && defaults[pair.Key] is JsonObject defaultObject)
                Merge(defaultObject, userObject);
            else
                defaults[pair.Key] = pair.Value?.DeepClone();
        }
    }

    private static void Sanitize(AppConfig config)
    {
        var b = config.Behavior;
        b.WindowWidth = Math.Clamp(b.WindowWidth, 800, 3000);
        b.WindowHeight = Math.Clamp(b.WindowHeight, 600, 2000);
        b.PollIntervalSeconds = Math.Clamp(b.PollIntervalSeconds, 5, 120);
        b.ReconnectDelaySeconds = Math.Clamp(b.ReconnectDelaySeconds, 1, 60);
        b.ConnectTimeoutSeconds = Math.Clamp(b.ConnectTimeoutSeconds, 2, 30);
        config.Updates.CheckDelaySeconds = Math.Clamp(config.Updates.CheckDelaySeconds, 0, 60);
        if (b.CustomEqDefaults.Length != 3)
            b.CustomEqDefaults = new[] { 0.0, 0.0, 0.0 };
        b.CustomEqDefaults = Array.ConvertAll(b.CustomEqDefaults, v => Math.Clamp(v, -6, 6));
        if (config.AncModes.Count == 0)
            config.AncModes.AddRange(new[]
            {
                new AncModeConfig { Value = 5, Label = "Aus" },
                new AncModeConfig { Value = 7, Label = "Transparenz" },
                new AncModeConfig { Value = 4, Label = "Adaptiv" },
                new AncModeConfig { Value = 3, Label = "Niedrig" },
                new AncModeConfig { Value = 2, Label = "Mittel" },
                new AncModeConfig { Value = 1, Label = "Hoch" }
            });
        if (config.Eq.BandLabels.Count != 3)
            config.Eq.BandLabels = new List<string> { "Bässe", "Mitten", "Höhen" };
        if (config.BassLevels.Stages3.Count == 0)
            config.BassLevels.Stages3 = new List<string> { "Sanft", "Ausgewogen", "Maximal" };
        if (config.BassLevels.Stages5.Count == 0)
            config.BassLevels.Stages5 = new List<string> { "Sanft", "Warm", "Ausgewogen", "Kräftig", "Maximal" };
    }

    public static void ApplyResources(AppConfig config, ResourceDictionary resources)
    {
        var t = config.Theme;
        var map = new Dictionary<string, string>
        {
            ["BgBrush"] = t.Background,
            ["SidebarBrush"] = t.Sidebar,
            ["SurfaceBrush"] = t.Surface,
            ["SurfaceRaisedBrush"] = t.SurfaceRaised,
            ["SurfaceHoverBrush"] = t.SurfaceHover,
            ["StrokeBrush"] = t.Stroke,
            ["StrokeStrongBrush"] = t.StrokeStrong,
            ["TextPrimaryBrush"] = t.TextPrimary,
            ["TextSecondaryBrush"] = t.TextSecondary,
            ["TextTertiaryBrush"] = t.TextTertiary,
            ["AccentBrush"] = t.Accent,
            ["AccentTextBrush"] = t.AccentText,
            ["SuccessBrush"] = t.Success,
            ["DangerBrush"] = t.Danger,
            ["WarningBrush"] = t.Warning
        };
        foreach (var pair in map)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(pair.Value);
                if (resources[pair.Key] is SolidColorBrush old)
                    old.Color = color;
                resources[pair.Key] = new SolidColorBrush(color);
            }
            catch
            {
                // Invalid user colours keep the embedded defaults from App.xaml.
            }
        }
    }
}
