using PylonUpdater.Core.Monitoring;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class BatParserTests
{
    private const string Sample =
        "bat 1\r\r\n" +
        "Battery Volt   Curr   Tempr  Base.St  Volt.St  Curr.St  Temp.St\r\r\n" +
        "0       3315   -1440  19000  Dischg   Normal   Normal   Normal\r\r\n" +
        "1       3320   -1440  19000  Dischg   Normal   Normal   Normal\r\r\n" +
        "2       3310   -1440  19500  Dischg   Normal   Normal   Normal\r\r\n" +
        "Command completed successfully\r\n$$\r\n\rpylon>";

    [Fact]
    public void Parse_ExtractsCells()
    {
        Assert.True(BatParser.TryParse(Sample, 1, out var pack));
        Assert.Equal(3, pack.Cells.Count);
        Assert.Equal(3315, pack.Cells[0].Voltage);
        Assert.Equal(-1440, pack.Cells[0].Current);
        Assert.Equal(19000, pack.Cells[0].Temperature);
        Assert.Equal("Dischg", pack.Cells[0].BaseState);
        Assert.True(pack.Cells[0].IsNormal);
    }

    [Fact]
    public void Parse_ComputesBalanceStats()
    {
        Assert.True(BatParser.TryParse(Sample, 1, out var pack));
        Assert.Equal(3310, pack.MinVoltage);
        Assert.Equal(3320, pack.MaxVoltage);
        Assert.Equal(10, pack.VoltageDeltaMv);     // imbalance
        Assert.Equal(19500, pack.MaxTemperature);
    }

    [Fact]
    public void Parse_IgnoresHeaderAndNoise()
    {
        // The header row ("Battery Volt ...") must not be treated as a cell.
        Assert.True(BatParser.TryParse(Sample, 1, out var pack));
        Assert.DoesNotContain(pack.Cells, c => c.Voltage is < 1000 or > 5000);
    }

    [Fact]
    public void Parse_NoCells_ReturnsFalse()
    {
        Assert.False(BatParser.TryParse("nothing here\r\npylon>", 1, out _));
    }
}
