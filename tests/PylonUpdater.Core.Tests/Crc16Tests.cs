using PylonUpdater.Core.Protocol;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class Crc16Tests
{
    /// <summary>Independent bitwise CRC-16/MODBUS reference (poly 0xA001, init 0xFFFF).</summary>
    private static ushort ReferenceModbus(byte[] data)
    {
        ushort crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1);
        }
        return crc;
    }

    [Theory]
    [InlineData("123456789")]
    [InlineData("")]
    [InlineData("Pylontech US2000C")]
    public void TableCrc_MatchesBitwiseReference(string text)
    {
        byte[] data = System.Text.Encoding.ASCII.GetBytes(text);
        ushort reference = ReferenceModbus(data);

        byte[] result = Crc16.Compute(data);
        // The port returns [hi, lo]; Modbus value is (lo << 8 | hi) in this table layout.
        ushort combined = (ushort)((result[1] << 8) | result[0]);

        Assert.Equal(reference, combined);
    }

    [Fact]
    public void Crc_OfKnownVector_Is0x4B37()
    {
        byte[] data = System.Text.Encoding.ASCII.GetBytes("123456789");
        Assert.Equal((ushort)0x4B37, ReferenceModbus(data));
    }

    [Fact]
    public void Crc_IsDeterministic()
    {
        byte[] data = [1, 2, 3, 4, 5, 6, 7, 8];
        Assert.Equal(Crc16.Compute(data), Crc16.Compute(data));
    }
}
