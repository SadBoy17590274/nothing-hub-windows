using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NothingHub.Models;

namespace NothingHub.Services;

/// <summary>Hardware-independent regression checks, runnable with NothingHub.exe --self-test.</summary>
public static class ProtocolSelfTest
{
    private static int _passed;
    private static int _failed;

    public static bool Run()
    {
        _passed = 0;
        _failed = 0;
        try
        {
            TestFraming();
            TestBattery();
            TestAnc();
            TestCustomEq();
            TestSpatialAndCatalog();
            TestDualList();
            TestBassAndFirmware();
            TestUpdateHelpers();
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine("[FAIL] unerwartete Ausnahme: " + ex);
        }
        Console.WriteLine($"Nothing Hub self-test: {_passed} passed, {_failed} failed");
        return _failed == 0;
    }

    private static void TestFraming()
    {
        Check("CRC-16/MODBUS check value", NothingProtocol.Crc16(System.Text.Encoding.ASCII.GetBytes("123456789")) == 0x4B37);
        Check("Get battery matches captured bytes", Hex(NothingProtocol.CreatePacket(NothingProtocol.GetBattery, Array.Empty<byte>(), 0x0F)) == "55 60 01 07 C0 00 00 0F 2D 1B");
        Check("Set adaptive ANC matches captured bytes", Hex(NothingProtocol.CreatePacket(NothingProtocol.SetAnc, new byte[] { 0x01, 0x04, 0x00 }, 0x1C)) == "55 60 01 0F F0 03 00 1C 01 04 00 FC EB");
        Check("Set Pop EQ matches captured bytes", Hex(NothingProtocol.CreatePacket(NothingProtocol.SetEqListening, new byte[] { 0x03, 0x00 }, 0x0A)) == "55 60 01 1D F0 02 00 0A 03 00 8A 5B");

        var reader = new PacketReader();
        var frames = new List<Frame>();
        var stream = new byte[] { 0x00, 0x55, 0x99 }
            .Concat(NothingProtocol.CreatePacket(NothingProtocol.GetBattery, Array.Empty<byte>(), 0x0F))
            .Concat(NothingProtocol.CreatePacket(NothingProtocol.GetAnc, new byte[] { 0x01, 0x04, 0x00 }, 0x1C))
            .ToArray();
        foreach (var b in stream) frames.AddRange(reader.Append(new[] { b }));
        Check("Stream parser resynchronises and splits frames", frames.Count == 2 && frames[0].Command == NothingProtocol.GetBattery && frames[1].Command == NothingProtocol.GetAnc && reader.BufferedBytes == 0);
    }

    private static void TestBattery()
    {
        Check("Decode captured battery reply", NothingProtocol.TryDecodeBattery(HexBytes("02 02 64 03 5F"), out var b)
            && b.Length == 2 && b[0].Slot == 2 && b[0].Percent == 100 && !b[0].Charging
            && b[1].Slot == 3 && b[1].Percent == 95 && !b[1].Charging);
        Check("Decode charging bit", NothingProtocol.TryDecodeBattery(HexBytes("01 04 E4"), out var c)
            && c.Length == 1 && c[0].Slot == 4 && c[0].Percent == 100 && c[0].Charging);
    }

    private static void TestAnc()
    {
        Check("ANC query reply (off)", NothingProtocol.TryDecodeAnc(HexBytes("02 04 00 01 05 00"), out var a) && a == 5);
        Check("ANC notification (transparency)", NothingProtocol.TryDecodeAnc(HexBytes("01 07 00"), out var t) && t == 7);
        Check("ANC query reply (adaptive)", NothingProtocol.TryDecodeAnc(HexBytes("02 04 00 01 04 00"), out var d) && d == 4);
    }

    private static void TestCustomEq()
    {
        var encoded = NothingProtocol.EncodeCustomEq(new[] { 0.0, 0.0, 1.0 })!;
        Check("Custom EQ payload size and count", encoded.Length == 53 && encoded[0] == 3);
        Check("Custom EQ pregain is minus boost", BitConverter.ToSingle(encoded, 1) == -1.0f);
        Check("Custom EQ band order is mid, treble, bass", encoded[5] == 1 && encoded[18] == 2 && encoded[31] == 0);
        Check("Custom EQ decodes to gains", NothingProtocol.TryDecodeCustomEq(encoded, out var gains)
            && gains[0] == 0 && gains[1] == 0 && gains[2] == 1);

        // Captured official-app write from nada/VERIFIED.md (B172 firmware uses Q 0.66 for the mid band).
        var captured = HexBytes("03 00 00 80 BF 01 00 00 00 00 00 00 75 44 C3 F5 28 3F 02 00 00 80 3F 00 C0 5A 45 00 00 80 3F 00 00 00 00 00 00 00 0C 43 CD CC 4C 3F 00 00 00 00 00 00 00 00 00");
        Check("Decode captured custom EQ payload", NothingProtocol.TryDecodeCustomEq(captured, out var decoded)
            && decoded[0] == 0 && decoded[1] == 0 && decoded[2] == 1);
        Check("Invalid custom EQ rejected", !NothingProtocol.TryDecodeCustomEq(new byte[] { 3, 0, 0 }, out _));
    }

    private static void TestSpatialAndCatalog()
    {
        var catalog = DeviceCatalog.Instance;
        var headphoneA = catalog.Resolve("Nothing Headphone (a)");
        Check("Headphone (a) maps to B186", headphoneA.BaseCode == "B186");
        Check("Headphone (a) has three bass stages", headphoneA.BassStages == 3);
        Check("Headphone (a) spatial mask enables concert and theatre", headphoneA.SpatialMask == (0x8 | 0x10));
        Check("Headphone (a) exposes concert and theatre", SpatialCatalog.IsAvailable(headphoneA, "concert")
            && SpatialCatalog.IsAvailable(headphoneA, "theatre") && SpatialCatalog.IsAvailable(headphoneA, "off")
            && !SpatialCatalog.IsAvailable(headphoneA, "fixed"));
        Check("Headphone (a) EQ catalog is not empty", headphoneA.EqPresets.Length >= 5 && headphoneA.EqPresets.Any(p => p.Name == "Custom"));
        var earA = catalog.Resolve("Nothing Ear (a)");
        Check("Nothing Ear (a) maps to B162", earA.BaseCode == "B162" && earA.BassStages == 5);
        var ear = catalog.Resolve("Nothing Ear");
        Check("Nothing Ear maps to B171", ear.BaseCode == "B171");
        Check("Spatial wire mapping", SpatialCatalog.KeyFor(2, 0) == "concert" && SpatialCatalog.KeyFor(3, 0) == "theatre" && SpatialCatalog.KeyFor(1, 1) == "headTracked" && SpatialCatalog.KeyFor(0, 0) == "off");
    }

    private static void TestDualList()
    {
        var payload = HexBytes("01 00 02 11 02 00 00 8B 68 8C 09 4D 79 20 6C 61 70 74 6F 70 01 03 00 00 44 E0 30 05 50 68 6F 6E 65");
        Check("Decode dual connection list", NothingProtocol.TryDecodeDualList(payload, out var devices)
            && devices.Length == 2 && devices[0].Name == "My laptop" && devices[0].Connected
            && devices[1].Name == "Phone" && !devices[1].Connected);
        Check("Empty dual connection list is valid", NothingProtocol.TryDecodeDualList(new byte[] { 0x01, 0x00, 0x00 }, out var empty) && empty.Length == 0);
    }

    private static void TestBassAndFirmware()
    {
        Check("Bass decoding for Headphone (a)", NothingProtocol.TryDecodeBass(new byte[] { 1, 10 }, new[] { 0, 5, 10 }, out var bass)
            && bass.Enabled && bass.Level == 3 && bass.WireLevel == 10);
        Check("Bass decoding for five-stage model", NothingProtocol.TryDecodeBass(new byte[] { 0, 4 }, new[] { 2, 4, 6, 8, 10 }, out var off)
            && !off.Enabled && off.Level == 2);
        Check("Firmware ASCII decoding", NothingProtocol.TryDecodeFirmware(System.Text.Encoding.UTF8.GetBytes("1.0.1.74\0"), out var fw) && fw == "1.0.1.74");
    }

    private static void TestUpdateHelpers()
    {
        Check("Update version parser accepts v-prefixed semantic tags",
            UpdateService.TryParseVersion("v1.2.3", out var parsed) && parsed == new Version(1, 2, 3));
        Check("Update version parser ignores pre-release/build suffix",
            UpdateService.TryParseVersion("1.2.3-beta.1+build", out var suffixed) && suffixed == new Version(1, 2, 3));
        Check("Updater version comparison",
            UpdateService.IsNewerVersion("v1.2.0", new Version(1, 1, 0)) &&
            !UpdateService.IsNewerVersion("v1.1.0", new Version(1, 1, 0)));

        var assets = new List<UpdateAsset>
        {
            new("SHA256SUMS.txt", new Uri("https://example.invalid/SHA256SUMS.txt"), 100),
            new("NothingHub-Setup-1.2.0-win-x64.exe", new Uri("https://example.invalid/NothingHub-Setup-1.2.0-win-x64.exe"), 1000),
            new("other.exe", new Uri("https://example.invalid/other.exe"), 1000)
        };
        Check("Updater selects the Windows setup asset",
            UpdateService.SelectInstallerAsset(assets)?.Name == "NothingHub-Setup-1.2.0-win-x64.exe");

        var hash = new string('a', 64);
        var checksums = UpdateService.ParseChecksums(
            hash + "  NothingHub-Setup-1.2.0-win-x64.exe\r\n" +
            hash.ToUpperInvariant() + "  SHA256SUMS.txt\nnot-a-valid-line\n");
        Check("Updater parses SHA-256 checksum manifest",
            checksums.Count == 2 && checksums["NothingHub-Setup-1.2.0-win-x64.exe"] == hash &&
            checksums["SHA256SUMS.txt"] == hash);

        var payload = new UpdateApplyPayload
        {
            InstallerPath = @"C:\Temp\NothingHub-Setup.exe",
            InstallDirectory = @"C:\Program Files\NothingHub",
            LogPath = @"C:\Temp\install.log",
            Version = "1.2.0",
            WaitForProcessId = 4242
        };
        var encoded = UpdateApplier.EncodePayload(payload);
        Check("Updater helper payload round-trips",
            UpdateApplier.TryDecodePayload(new[] { "NothingHub.exe", "--apply-update", encoded }, out var decoded) &&
            decoded is not null && decoded.InstallerPath == payload.InstallerPath &&
            decoded.InstallDirectory == payload.InstallDirectory && decoded.WaitForProcessId == 4242);
        Check("Updater helper rejects invalid payload",
            !UpdateApplier.TryDecodePayload(new[] { "NothingHub.exe", "--apply-update", "not-base64" }, out _));
    }

    private static void Check(string name, bool condition)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine("[PASS] " + name);
        }
        else
        {
            _failed++;
            Console.Error.WriteLine("[FAIL] " + name);
        }
    }

    private static byte[] HexBytes(string hex)
    {
        var clean = hex.Replace(" ", "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
        return Enumerable.Range(0, clean.Length / 2)
            .Select(i => byte.Parse(clean.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToArray();
    }

    private static string Hex(byte[] bytes) => NothingProtocol.Hex(bytes);
}
