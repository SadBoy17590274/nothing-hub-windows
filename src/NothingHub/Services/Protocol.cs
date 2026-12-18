using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using NothingHub.Models;

namespace NothingHub.Services;

public readonly record struct Frame(ushort Command, byte OpId, byte[] Payload);

/// <summary>
/// Framing and payload codecs for the community-documented Nothing/CMF NTAPP protocol.
/// Wire reference: arslanovngc/nada VERIFIED.md and radiance-project/ear-web.
/// </summary>
public static class NothingProtocol
{
    public const ushort GetBattery = 0xC007;
    public const ushort GetAnc = 0xC01E;
    public const ushort SetAnc = 0xF00F;
    public const ushort GetEq = 0xC01F;
    public const ushort SetEq = 0xF010;
    public const ushort GetEqListening = 0xC050;
    public const ushort SetEqListening = 0xF01D;
    public const ushort GetCustomEq = 0xC044;
    public const ushort SetCustomEq = 0xF041;
    public const ushort GetBass = 0xC04E;
    public const ushort SetBass = 0xF051;
    public const ushort GetSpatial = 0xC04F;
    public const ushort SetSpatial = 0xF052;
    public const ushort GetLowLatency = 0xC041;
    public const ushort SetLowLatency = 0xF040;
    public const ushort GetDual = 0xC027;
    public const ushort SetDual = 0xF01A;
    public const ushort GetDualList = 0xC028;
    public const ushort GetFirmware = 0xC042;
    public const ushort NotifyBattery = 0xE001;
    public const ushort NotifyAnc = 0xE003;

    public static ushort Crc16(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1);
        }
        return crc;
    }

    public static byte[] CreatePacket(ushort command, ReadOnlySpan<byte> payload, byte opId)
    {
        var packet = new byte[10 + payload.Length];
        packet[0] = 0x55;
        packet[1] = 0x60;
        packet[2] = 0x01;
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(3, 2), command);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(5, 2), (ushort)payload.Length);
        packet[7] = opId;
        payload.CopyTo(packet.AsSpan(8));
        var crc = Crc16(packet.AsSpan(0, 8 + payload.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(8 + payload.Length, 2), crc);
        return packet;
    }

    public static bool IsKnownAncMode(byte value) => value is 1 or 2 or 3 or 4 or 5 or 7;

    public static bool TryDecodeBattery(byte[] payload, out BatteryReading[] readings)
    {
        readings = Array.Empty<BatteryReading>();
        if (payload.Length < 1) return false;
        var count = Math.Min((int)payload[0], (payload.Length - 1) / 2);
        if (count <= 0) return false;
        var list = new List<BatteryReading>(count);
        for (var i = 0; i < count; i++)
        {
            var slot = payload[1 + i * 2];
            var level = payload[2 + i * 2];
            list.Add(new BatteryReading(slot, level & 0x7F, (level & 0x80) != 0));
        }
        readings = list.ToArray();
        return true;
    }

    public static bool TryDecodeAnc(byte[] payload, out byte mode)
    {
        mode = 0;
        for (var i = payload.Length - 2; i >= 0; i--)
        {
            if (payload[i] == 0x01 && IsKnownAncMode(payload[i + 1]))
            {
                mode = payload[i + 1];
                return true;
            }
        }
        if (payload.Length >= 2 && IsKnownAncMode(payload[1]))
        {
            mode = payload[1];
            return true;
        }
        return false;
    }

    public static bool TryDecodeEq(byte[] payload, out int preset)
    {
        preset = payload.Length > 0 ? payload[0] : 0;
        return payload.Length > 0;
    }

    public static bool TryDecodeBass(byte[] payload, int[] wireLevels, out BassValue value)
    {
        value = new BassValue(false, 1, 0);
        if (payload.Length < 2 || wireLevels.Length == 0) return false;
        var wire = payload[1];
        var nearest = 0;
        for (var i = 1; i < wireLevels.Length; i++)
            if (Math.Abs(wireLevels[i] - wire) < Math.Abs(wireLevels[nearest] - wire))
                nearest = i;
        value = new BassValue(payload[0] != 0, nearest + 1, wire);
        return true;
    }

    public static byte[]? EncodeCustomEq(double[] gains)
    {
        if (gains.Length != 3) return null;
        var clamped = gains.Select(g => (float)Math.Clamp(g, -6.0, 6.0)).ToArray();
        var boost = Math.Max(0f, Math.Max(clamped[0], Math.Max(clamped[1], clamped[2])));
        var payload = new byte[53];
        payload[0] = 3;
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(1, 4), -boost);
        // Verified official-app order and filter shapes: mid, treble, bass.
        WriteBand(payload, 5, 1, clamped[1], 980f, 0.7f);
        WriteBand(payload, 18, 2, clamped[2], 3500f, 1.0f);
        WriteBand(payload, 31, 0, clamped[0], 140f, 0.8f);
        return payload;
    }

    private static void WriteBand(byte[] payload, int offset, byte index, float gain, float frequency, float q)
    {
        payload[offset] = index;
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(offset + 1, 4), gain);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(offset + 5, 4), frequency);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(offset + 9, 4), q);
    }

    public static bool TryDecodeCustomEq(byte[] payload, out double[] gains)
    {
        gains = new double[3];
        if (payload.Length < 5) return false;
        var count = payload[0];
        if (count == 0 || count > 16 || payload.Length < 5 + count * 13) return false;
        var found = false;
        for (var i = 0; i < count; i++)
        {
            var offset = 5 + i * 13;
            var index = payload[offset];
            if (index > 2) continue;
            var gain = BinaryPrimitives.ReadSingleLittleEndian(payload.AsSpan(offset + 1, 4));
            if (float.IsNaN(gain) || float.IsInfinity(gain)) continue;
            gains[index] = Math.Clamp(gain, -6f, 6f);
            found = true;
        }
        return found;
    }

    public static bool TryDecodeSpatial(byte[] payload, out SpatialValue value)
    {
        value = default;
        if (payload.Length == 0) return false;
        value = new SpatialValue(payload[0], payload.Length > 1 ? payload[1] : (byte)0);
        return true;
    }

    public static bool TryDecodeLowLatency(byte[] payload, out bool enabled)
    {
        enabled = payload.Length > 0 && payload[0] == 1;
        return payload.Length > 0;
    }

    public static bool TryDecodeDualEnabled(byte[] payload, out bool enabled)
    {
        enabled = payload.Length > 0 && payload[0] != 0;
        return payload.Length > 0;
    }

    public static bool TryDecodeDualList(byte[] payload, out DualDevice[] devices)
    {
        devices = Array.Empty<DualDevice>();
        if (payload.Length < 3) return false;
        var count = payload[2];
        if (count == 0) return true;
        if (count > 32) return false;
        var list = new List<DualDevice>(count);
        var offset = 3;
        for (var i = 0; i < count; i++)
        {
            if (offset + 8 > payload.Length) break;
            var flags = payload[offset];
            var nameLength = payload[offset + 7] & 0x7F;
            if (offset + 8 + nameLength > payload.Length) break;
            var name = Encoding.UTF8.GetString(payload, offset + 8, nameLength).Trim('\0');
            if (string.IsNullOrWhiteSpace(name)) name = "Unbekanntes Gerät";
            // Verified in nada/VERIFIED.md: bit 0x10 means connected, 0x01 means paired.
            list.Add(new DualDevice(name, (flags & 0x10) != 0, false));
            offset += 8 + nameLength;
        }
        devices = list.ToArray();
        return true;
    }

    public static bool TryDecodeFirmware(byte[] payload, out string firmware)
    {
        firmware = "";
        if (payload.Length == 0) return false;
        var text = Encoding.UTF8.GetString(payload).Trim('\0', ' ', '\r', '\n');
        if (text.Length == 0) return false;
        var clean = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length == 0) return false;
        firmware = clean;
        return true;
    }

    public static string SlotKey(int slot) => slot switch { 2 => "L", 3 => "R", 4 => "Case", _ => "?" };

    public static string Hex(byte[] bytes) => string.Join(" ", bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
}

/// <summary>Incremental, resynchronising parser for the 0x55 0x60 0x01 frame family.</summary>
public sealed class PacketReader
{
    private const int MaxPayload = 2048;
    private readonly List<byte> _buffer = new();

    public List<Frame> Append(ReadOnlySpan<byte> data)
    {
        for (var i = 0; i < data.Length; i++) _buffer.Add(data[i]);
        var frames = new List<Frame>();
        while (_buffer.Count > 0)
        {
            var start = _buffer.IndexOf(0x55);
            if (start < 0)
            {
                _buffer.Clear();
                break;
            }
            if (start > 0) _buffer.RemoveRange(0, start);
            if (_buffer.Count < 8) break;
            if (_buffer[1] != 0x60 || _buffer[2] != 0x01)
            {
                _buffer.RemoveAt(0);
                continue;
            }
            var length = _buffer[5] | (_buffer[6] << 8);
            if (length > MaxPayload)
            {
                _buffer.RemoveAt(0);
                continue;
            }
            var total = 10 + length;
            if (_buffer.Count < total) break;
            var command = (ushort)(_buffer[3] | (_buffer[4] << 8));
            var opId = _buffer[7];
            var payload = new byte[length];
            _buffer.CopyTo(8, payload, 0, length);
            frames.Add(new Frame(command, opId, payload));
            _buffer.RemoveRange(0, total);
        }
        return frames;
    }

    public int BufferedBytes => _buffer.Count;
}
