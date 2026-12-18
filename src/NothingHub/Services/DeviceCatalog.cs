using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NothingHub.Models;

namespace NothingHub.Services;

/// <summary>Model names, base codes and EQ preset labels from the ear-web model table.</summary>
public sealed class DeviceCatalog
{
    private static readonly Lazy<DeviceCatalog> LazyInstance = new(() => new DeviceCatalog());
    public static DeviceCatalog Instance => LazyInstance.Value;

    private readonly Dictionary<string, string> _baseBySku = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _baseByName;
    private readonly List<KeyValuePair<string, string>> _namesByLength;
    private readonly Dictionary<string, EqPresetOption[]> _eqByBase = new();

    private static readonly Dictionary<string, int> SpatialMasks = new()
    {
        ["B170"] = 0x1 | 0x2,   // Head Tracking, Fixed
        ["B175"] = 0x8 | 0x10,  // Concert, Theatre
        ["B186"] = 0x8 | 0x10   // Concert, Theatre
    };

    private static readonly HashSet<string> ListeningModeEq = new()
    {
        "B172", "B195", "B168", "B179", "B197", "B184", "B185", "B175", "B189"
    };

    private static readonly HashSet<string> ThreeStageBass = new() { "B189", "B186", "B195", "B197" };

    private static readonly EqPresetOption[] FallbackEq =
    {
        new(0, "Balanced"), new(3, "More Bass"), new(2, "More Treble"), new(1, "Voice"), new(5, "Custom")
    };

    private DeviceCatalog()
    {
        _baseByName = new Dictionary<string, string>(StringComparer.Ordinal);
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NothingHub.models.json")
            ?? throw new InvalidOperationException("Eingebettete Modelltabelle fehlt.");
        using var doc = JsonDocument.Parse(stream);
        foreach (var model in doc.RootElement.GetProperty("models").EnumerateObject())
        {
            var values = model.Value.EnumerateArray().ToArray();
            if (values.Length < 2) continue;
            var name = values[0].GetString() ?? "";
            var basis = values[1].GetString() ?? "";
            _baseBySku[model.Name] = basis;
            var normalised = Normalise(name);
            if (normalised.Length > 0 && !_baseByName.ContainsKey(normalised))
                _baseByName[normalised] = basis;
        }
        _namesByLength = _baseByName.Keys
            .OrderByDescending(k => k.Length)
            .Select(k => new KeyValuePair<string, string>(k, _baseByName[k]))
            .ToList();

        foreach (var eq in doc.RootElement.GetProperty("eq").EnumerateObject())
        {
            var options = new List<EqPresetOption>();
            foreach (var entry in eq.Value.EnumerateArray())
            {
                if (entry.GetArrayLength() < 2) continue;
                options.Add(new EqPresetOption(entry[0].GetInt32(), entry[1].GetString() ?? $"Preset {entry[0]}"));
            }
            if (options.Count > 0) _eqByBase[eq.Name] = options.ToArray();
        }
    }

    public DeviceProfile Resolve(string? bluetoothName)
    {
        var name = string.IsNullOrWhiteSpace(bluetoothName) ? "Nothing-Gerät" : bluetoothName!.Trim();
        var normalised = Normalise(name);
        string? basis = null;
        if (_baseByName.TryGetValue(normalised, out var exact))
            basis = exact;
        else
        {
            foreach (var pair in _namesByLength)
            {
                if (pair.Key.Length >= 7 && (normalised.Contains(pair.Key) || pair.Key.Contains(normalised)))
                {
                    basis = pair.Value;
                    break;
                }
            }
        }
        return Build(name, basis);
    }

    public DeviceProfile ForBase(string baseCode, string? displayName = null)
    {
        var name = displayName;
        if (string.IsNullOrWhiteSpace(name))
        {
            var found = _baseByName.FirstOrDefault(p => p.Value == baseCode).Key;
            name = found.Length > 0 ? _baseByName[found] : baseCode;
        }
        return Build(name!, baseCode);
    }

    private DeviceProfile Build(string name, string? basis)
    {
        if (string.IsNullOrEmpty(basis)) basis = null;
        var known = basis is not null && _baseByName.ContainsValue(basis);
        var eq = basis is not null && _eqByBase.TryGetValue(basis, out var found) ? found : FallbackEq;
        return new DeviceProfile
        {
            Name = name,
            BaseCode = basis ?? "",
            EqPresets = eq,
            ListeningModeEq = basis is not null && ListeningModeEq.Contains(basis),
            BassStages = basis is not null && ThreeStageBass.Contains(basis) ? 3 : 5,
            SpatialMask = basis is not null && SpatialMasks.TryGetValue(basis, out var mask) ? mask : 0
        };
    }

    private static string Normalise(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var c in value.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) builder.Append(c);
        return builder.ToString();
    }
}
