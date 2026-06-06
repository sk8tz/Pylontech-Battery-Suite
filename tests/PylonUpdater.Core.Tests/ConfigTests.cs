using System.IO.Compression;
using System.Text;
using PylonUpdater.Core.Config;
using PylonUpdater.Core.Devices;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class ConfigTests
{
    [Theory]
    [InlineData(VersionCheckType.None, 5, 10, true)]
    [InlineData(VersionCheckType.Equal, 10, 10, true)]
    [InlineData(VersionCheckType.Equal, 9, 10, false)]
    [InlineData(VersionCheckType.Less, 9, 10, true)]
    [InlineData(VersionCheckType.LessEqual, 10, 10, true)]
    [InlineData(VersionCheckType.Greater, 11, 10, true)]
    [InlineData(VersionCheckType.GreaterEqual, 10, 10, true)]
    public void BoardBinRule_CheckVersion(VersionCheckType type, int version, int configured, bool expected)
    {
        var rule = new BoardBinRule { VersionCheck = type, Version = configured };
        Assert.Equal(expected, rule.CheckVersion(version));
    }

    [Fact]
    public void BoardBinRule_Matches_RequiresDeviceBoardBinInfo()
    {
        var rule = new BoardBinRule { DeviceName = "US2000C", Boards = ["NF4.E2"], BinBoardInfo = "US2000C_NF4" };
        Assert.True(rule.Matches("US2000C", "NF4.E2", -1, "US2000C_NF4"));
        Assert.False(rule.Matches("US3000C", "NF4.E2", -1, "US2000C_NF4")); // wrong device
        Assert.False(rule.Matches("US2000C", "ST1", -1, "US2000C_NF4"));    // wrong board
        Assert.False(rule.Matches("US2000C", "NF4.E2", -1, "US2000C"));     // wrong bin info
    }

    [Fact]
    public void BoardBinRule_EmptyBoards_MatchesAnyBoard()
    {
        var rule = new BoardBinRule { DeviceName = "US2000C", Boards = [], BinBoardInfo = "US2000C" };
        Assert.True(rule.Matches("US2000C", "whatever", -1, "US2000C"));
    }

    [Fact]
    public void PylonConfig_JsonRoundTrip_PreservesValues()
    {
        var original = PylonConfig.Default();
        string json = original.ToJson();
        var loaded = PylonConfig.Parse(json);

        Assert.Equal(original.Update.BaudRate, loaded.Update.BaudRate);
        Assert.Equal(original.Update.Rules.Count, loaded.Update.Rules.Count);
        Assert.Equal(original.Connection.DeviceInfoFields.Count, loaded.Connection.DeviceInfoFields.Count);
        Assert.True(loaded.Update.UseXmodem1K);
    }

    [Fact]
    public void ShiftSequenceBytes_ParsesHex()
    {
        var conn = new ConnectionConfig { ShiftSequenceHex = "7E 32 0D" };
        Assert.Equal(new byte[] { 0x7E, 0x32, 0x0D }, conn.ShiftSequenceBytes());
    }

    [Fact]
    public void DeviceInfo_Parse_ExtractsFieldsViaRegex()
    {
        string response = "Device name      : US2000C\r\nBoard            : NF4.E2\r\nBarcode          : ABC123XYZ \r\npylon_debug>";
        var info = DeviceInfo.Parse(response, PylonConfig.Default().Connection.DeviceInfoFields);

        Assert.Equal("US2000C", info.DeviceName);
        Assert.Equal("NF4.E2", info.Board);
        Assert.Equal("ABC123XYZ", info.Barcode);
    }

    [Fact]
    public void FirmwareImageSelector_PlainBin_LoadsAllBytes()
    {
        string path = Path.GetTempFileName();
        byte[] data = [1, 2, 3, 4, 5];
        File.WriteAllBytes(path, data);
        try
        {
            var selection = new FirmwareImageSelector(new UpdateConfig()).Select(path, "US2000C", "");
            Assert.True(selection.Success);
            Assert.Equal(data, selection.Payload);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void FirmwareImageSelector_Zip_PicksMatchingBin()
    {
        var config = new UpdateConfig
        {
            BinBoardInfoOffset = 0x418,
            BinBoardInfoLength = 0x0B,
            BinVersionOffset = 0x400,
            BinVersionLength = 4,
            Rules = [new BoardBinRule { DeviceName = "US2000C", Boards = [], BinBoardInfo = "US2000C" }]
        };

        // Build a bin with "US2000C" at the board-info offset.
        byte[] bin = new byte[0x500];
        Encoding.ASCII.GetBytes("US2000C").CopyTo(bin, 0x418);

        string zipPath = Path.Combine(Path.GetTempPath(), $"fw_{Guid.NewGuid():N}.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("US2000C_v2.bin");
            using var s = entry.Open();
            s.Write(bin);
        }

        try
        {
            var selection = new FirmwareImageSelector(config).Select(zipPath, "US2000C", "");
            Assert.True(selection.Success);
            Assert.Equal(bin.Length, selection.Payload.Length);
            Assert.Contains("US2000C_v2.bin", selection.Info);
        }
        finally { File.Delete(zipPath); }
    }
}
