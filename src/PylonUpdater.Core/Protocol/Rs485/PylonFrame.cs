using System.Globalization;
using System.Text;

namespace PylonUpdater.Core.Protocol.Rs485;

/// <summary>
/// PYLON LFP RS232/RS485 protocol V2.8 frame codec (ASCII-hex):
/// <c>SOI('~') VER ADR CID1 CID2 LENGTH INFO CHKSUM EOI('\r')</c>, where VER/ADR/CID1/CID2 are one
/// byte each (2 hex chars), LENGTH is 2 bytes (LENID + LCHKSUM, 4 hex chars), INFO is the hex
/// payload, and CHKSUM is the 16-bit frame checksum (4 hex chars). Faithful port of
/// python-pylontech's encode/decode + checksum helpers.
/// </summary>
public static class PylonFrame
{
    public const byte Soi = 0x7E; // '~'
    public const byte Eoi = 0x0D; // '\r'
    public const byte Cid1Lfp = 0x46;

    /// <summary>16-bit frame checksum: sum of ASCII bytes, bitwise NOT, mod 0x10000, +1.</summary>
    public static int Checksum(ReadOnlySpan<byte> asciiFrame)
    {
        int sum = 0;
        foreach (byte b in asciiFrame) sum += b;
        sum = ~sum;
        sum %= 0x10000;
        if (sum < 0) sum += 0x10000;
        sum += 1;
        return sum & 0xFFFF;
    }

    /// <summary>LENGTH field = LCHKSUM (high nibble) + LENID (12-bit info hex-char count).</summary>
    public static int InfoLength(int lenid)
    {
        if (lenid == 0) return 0;
        int lenidSum = (lenid & 0xF) + ((lenid >> 4) & 0xF) + ((lenid >> 8) & 0xF);
        int modulo = lenidSum % 16;
        int invertPlusOne = 0b1111 - modulo + 1;
        return (invertPlusOne << 12) + lenid;
    }

    /// <summary>Builds a full request frame for the given address/command/info (info is ASCII-hex chars).</summary>
    public static byte[] Encode(int address, int cid2, string info = "")
    {
        int infoLen = InfoLength(info.Length);
        string head = string.Create(CultureInfo.InvariantCulture,
            $"{0x20:X2}{address:X2}{Cid1Lfp:X2}{cid2:X2}{infoLen:X4}");
        byte[] body = Encoding.ASCII.GetBytes(head + info);

        int chk = Checksum(body);
        var sb = new StringBuilder();
        sb.Append('~').Append(head).Append(info).Append(chk.ToString("X4", CultureInfo.InvariantCulture)).Append('\r');
        return Encoding.ASCII.GetBytes(sb.ToString());
    }

    /// <summary>Parsed response header + raw INFO bytes (decoded from hex).</summary>
    public readonly record struct Frame(int Ver, int Adr, int Cid1, int Cid2, byte[] Info);

    /// <summary>Validates the checksum and decodes a raw <c>~…\r</c> response into header + info bytes.</summary>
    public static Frame Decode(ReadOnlySpan<byte> rawFrame)
    {
        // strip SOI and trailing EOI
        int start = rawFrame.Length > 0 && rawFrame[0] == Soi ? 1 : 0;
        int end = rawFrame.Length > 0 && rawFrame[^1] == Eoi ? rawFrame.Length - 1 : rawFrame.Length;
        var inner = rawFrame[start..end];                 // VER..CHKSUM (ASCII hex)
        if (inner.Length < 12 + 4) throw new FormatException("Frame too short.");

        var data = inner[..^4];                            // VER..INFO (checksummed region)
        var chkText = Encoding.ASCII.GetString(inner[^4..]);
        int expected = Checksum(data);
        int actual = int.Parse(chkText, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (expected != actual)
            throw new FormatException($"Frame checksum mismatch (got {actual:X4}, expected {expected:X4}).");

        string s = Encoding.ASCII.GetString(data);
        int ver = HexByte(s, 0);
        int adr = HexByte(s, 2);
        int cid1 = HexByte(s, 4);
        int cid2 = HexByte(s, 6);
        // s[8..12] = LENGTH; info starts at 12
        string infoHex = s[12..];
        byte[] info = FromHex(infoHex);
        return new Frame(ver, adr, cid1, cid2, info);
    }

    private static int HexByte(string s, int pos) =>
        int.Parse(s.AsSpan(pos, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    public static byte[] FromHex(string hex)
    {
        if (hex.Length % 2 != 0) hex = hex[..^(hex.Length % 2)];
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return bytes;
    }
}
