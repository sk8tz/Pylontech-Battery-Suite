namespace PylonUpdater.Core.Protocol;

/// <summary>
/// Splits a firmware binary into XMODEM packets. Faithful port of the original
/// <c>XModemData.Fill</c> (128-byte / checksum) and <c>Fill_Xmodem1k</c> (1024-byte / CRC-16).
/// Unused tail bytes are padded with 0x1A (SUB), exactly as the original tool.
/// </summary>
public sealed class XmodemImage
{
    private const byte PadByte = 0x1A; // SUB

    public XmodemFrame[] Frames { get; private set; } = [];
    public int PacketCount => Frames.Length;

    /// <summary>Build 128-byte packets with an 8-bit additive checksum.</summary>
    public static XmodemImage From128(byte[] payload)
    {
        var image = new XmodemImage();
        int nPkts = payload.Length / 128 + 1;
        var frames = new XmodemFrame[nPkts];
        for (int i = 0; i < nPkts; i++)
        {
            byte pkt = (byte)((i + 1) % 256);
            var data = new byte[128];
            int checksum = 0;
            for (int j = 0; j < 128; j++)
            {
                data[j] = (128 * i + j < payload.Length) ? payload[128 * i + j] : PadByte;
                checksum += data[j];
            }
            frames[i] = new XmodemFrame(pkt, data, (byte)(checksum & 0xFF));
        }
        image.Frames = frames;
        return image;
    }

    /// <summary>Build 1024-byte packets with a CRC-16 trailer.</summary>
    public static XmodemImage From1K(byte[] payload)
    {
        var image = new XmodemImage();
        int nPkts = payload.Length / 1024 + 1;
        var frames = new XmodemFrame[nPkts];
        for (int i = 0; i < nPkts; i++)
        {
            byte pkt = (byte)((i + 1) % 256);
            var data = new byte[1024];
            for (int j = 0; j < 1024; j++)
            {
                data[j] = (1024 * i + j < payload.Length) ? payload[1024 * i + j] : PadByte;
            }
            frames[i] = new XmodemFrame(pkt, data, Crc16.Compute(data));
        }
        image.Frames = frames;
        return image;
    }

    public static XmodemImage From(byte[] payload, bool oneK) =>
        oneK ? From1K(payload) : From128(payload);
}
