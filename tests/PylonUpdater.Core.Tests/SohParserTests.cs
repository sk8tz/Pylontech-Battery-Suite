using PylonUpdater.Core.Monitoring;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class SohParserTests
{
    // Real UP5000-family capture: "Battery Voltage SOHCount SOHStatus".
    private const string Real =
        "soh\r\r\n" +
        "Battery Voltage SOHCount SOHStatus\r\r\n" +
        "0 3421 0 Normal\r\r\n" +
        "1 3452 0 Normal\r\r\n" +
        "Command completed successfully\r\n$$\r\n\rpylon>";

    [Fact]
    public void Parse_RealUp5000_StatusAndCounter()
    {
        Assert.True(SohParser.TryParse(Real, out var cells));
        Assert.Equal(2, cells.Count);
        Assert.Equal(3421, cells[0].Voltage);
        Assert.Equal(0, cells[0].SohCount);
        Assert.Equal("Normal", cells[0].SohStatus);
        Assert.True(cells[0].IsNormal);
        Assert.All(cells, c => Assert.True(c.IsNormal));
    }

    [Fact]
    public void Parse_DetectsAbnormalStatus()
    {
        Assert.True(SohParser.TryParse("0 3421 2 Abnormal\r\nCommand completed successfully\r\npylon>", out var cells));
        Assert.False(cells[0].IsNormal);
        Assert.Equal(2, cells[0].SohCount);
    }

    [Fact]
    public void Parse_PercentForm_StillWorks()
    {
        Assert.True(SohParser.TryParse("1 98%\r\nCommand completed successfully\r\npylon>", out var cells));
        Assert.Equal(98, cells[0].SohPercent);
    }

    [Fact]
    public void Parse_NoData_ReturnsFalse()
    {
        Assert.False(SohParser.TryParse("Battery Voltage SOHCount SOHStatus\r\npylon>", out _));
    }
}
