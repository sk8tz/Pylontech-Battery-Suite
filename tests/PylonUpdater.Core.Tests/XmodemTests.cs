using PylonUpdater.Core.Protocol;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class XmodemTests
{
    [Fact]
    public void From1K_SingleShortPayload_HasOnePacket_PaddedWithSub_AndCrcTrailer()
    {
        byte[] payload = [0xAA, 0xBB, 0xCC];
        var image = XmodemImage.From1K(payload);

        Assert.Equal(1, image.PacketCount);
        var frame = image.Frames[0];

        Assert.Equal(1024, frame.Data.Length);
        Assert.Equal(0xAA, frame.Data[0]);
        Assert.Equal(0x1A, frame.Data[3]);   // SUB padding past the payload
        Assert.Equal(0x1A, frame.Data[1023]);

        byte[] bytes = frame.ToBytes();
        Assert.Equal(0x01, bytes[0]);          // SOH (original always emitted 0x01)
        Assert.Equal(1, bytes[1]);             // packet number
        Assert.Equal(254, bytes[2]);           // ~packet number
        Assert.Equal(3 + 1024 + 2, bytes.Length);

        byte[] expectedCrc = Crc16.Compute(frame.Data);
        Assert.Equal(expectedCrc[0], bytes[^2]);
        Assert.Equal(expectedCrc[1], bytes[^1]);
    }

    [Fact]
    public void From128_UsesAdditiveChecksum_AndOneByteTrailer()
    {
        byte[] payload = [1, 2, 3, 4];
        var image = XmodemImage.From128(payload);

        Assert.Equal(1, image.PacketCount);
        var frame = image.Frames[0];
        Assert.Equal(128, frame.Data.Length);

        int sum = 0;
        foreach (byte b in frame.Data) sum += b;
        Assert.Equal((byte)(sum & 0xFF), frame.Checksum);

        byte[] bytes = frame.ToBytes();
        Assert.Equal(3 + 128 + 1, bytes.Length);
        Assert.Equal(frame.Checksum, bytes[^1]);
    }

    [Fact]
    public void From1K_PacketCount_MatchesOriginalFormula()
    {
        // Original: nPkts = len/1024 + 1 (always a trailing padded packet).
        byte[] payload = new byte[1024];
        var image = XmodemImage.From1K(payload);
        Assert.Equal(1024 / 1024 + 1, image.PacketCount);
    }

    [Fact]
    public void PacketNumbers_WrapAt256()
    {
        byte[] payload = new byte[1024 * 300];   // 300+ packets
        var image = XmodemImage.From1K(payload);

        Assert.Equal((byte)1, image.Frames[0].PacketNumber);     // (0+1)%256
        Assert.Equal((byte)0, image.Frames[255].PacketNumber);   // (255+1)%256
        Assert.Equal((byte)1, image.Frames[256].PacketNumber);   // wrap
        Assert.Equal((byte)254, image.Frames[0].PacketNumberComplement);
    }
}
