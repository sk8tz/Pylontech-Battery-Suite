namespace PylonUpdater.Core.Protocol;

/// <summary>
/// A single XMODEM packet. 128-byte packets use a 1-byte additive checksum;
/// 1K packets use a 2-byte CRC-16. Mirrors the original <c>XmodemFrame</c> struct.
/// </summary>
public readonly struct XmodemFrame
{
    private const byte Soh = 0x01; // 128-byte packet start
    private const byte Stx = 0x02; // 1K packet start

    public byte PacketNumber { get; }
    public byte PacketNumberComplement { get; }
    public byte[] Data { get; }
    public byte Checksum { get; }
    public byte[]? Crc16 { get; }

    public XmodemFrame(byte packetNumber, byte[] data, byte checksum)
    {
        PacketNumber = packetNumber;
        PacketNumberComplement = (byte)(255 - packetNumber);
        Data = data;
        Checksum = checksum;
        Crc16 = null;
    }

    public XmodemFrame(byte packetNumber, byte[] data, byte[] crc16)
    {
        PacketNumber = packetNumber;
        PacketNumberComplement = (byte)(255 - packetNumber);
        Data = data;
        Crc16 = crc16;
        Checksum = 0;
    }

    /// <summary>
    /// The on-the-wire frame: [SOH|STX][pkt][~pkt][data...][checksum | crc-hi crc-lo].
    /// The original always emitted SOH (0x01) as the lead byte regardless of size,
    /// so we preserve that behaviour for protocol compatibility.
    /// </summary>
    public byte[] ToBytes()
    {
        byte trailerLen = Crc16 is null ? (byte)1 : (byte)2;
        var frame = new byte[3 + Data.Length + trailerLen];
        frame[0] = Soh; // faithful to original (lead byte was always 0x01)
        frame[1] = PacketNumber;
        frame[2] = PacketNumberComplement;
        Buffer.BlockCopy(Data, 0, frame, 3, Data.Length);
        if (Crc16 is null)
        {
            frame[^1] = Checksum;
        }
        else
        {
            frame[^2] = Crc16[0];
            frame[^1] = Crc16[1];
        }
        return frame;
    }
}
