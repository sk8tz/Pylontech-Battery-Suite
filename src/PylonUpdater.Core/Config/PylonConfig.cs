using System.Text.Json;
using System.Text.Json.Serialization;

namespace PylonUpdater.Core.Config;

/// <summary>Root configuration document (serialized to <c>pylon-config.json</c>).</summary>
public sealed class PylonConfig
{
    /// <summary>The model this configuration is primarily tuned for (default protocol).</summary>
    public string DefaultModel { get; set; } = "UP5000";

    public ConnectionConfig Connection { get; set; } = new();
    public UpdateConfig Update { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static PylonConfig Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<PylonConfig>(stream, Options)
               ?? throw new InvalidDataException($"Config '{path}' deserialized to null.");
    }

    public static PylonConfig Parse(string json) =>
        JsonSerializer.Deserialize<PylonConfig>(json, Options)
        ?? throw new InvalidDataException("Config JSON deserialized to null.");

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public void Save(string path) => File.WriteAllText(path, ToJson());

    /// <summary>
    /// Built-in defaults mirroring the shipped US2000C / US3000C configuration so the
    /// app drives real hardware out of the box even with no config file present.
    /// </summary>
    public static PylonConfig Default() => new()
    {
        DefaultModel = "UP5000",
        Connection = new ConnectionConfig
        {
            ShiftBaud = 9600,
            ShiftSequenceHex = "7E 32 30 30 31 34 36 38 32 43 30 30 34 38 35 32 30 46 43 43 33 0D",
            TryTimes = 2,
            NeedShift = false,
            NeedCmdQuit = false,
            QuitCommand = "cmdquit",
            SerialCommEventFlag = "pylon_debug>",
            NameKey = "Device name",
            InfoCommand = "info",
            ConnectCommands =
            [
                new() { Command = "logout", EndFlag = "pylon", TimeoutSeconds = 5 },
                new() { Command = "login debug", EndFlag = "pylon_debug>", TimeoutSeconds = 15 }
            ],
            DeviceInfoFields =
            [
                new() { Key = "Device address", Regex = @"(?<=(Device address(\s+)?:(\s+)?))[\w./+-]+", Type = "int", Label = "Address" },
                new() { Key = "Device name", Regex = @"(?<=(Device name(\s+)?:(\s+)?))[\w./+-]+", Type = "string", Label = "Device name" },
                new() { Key = "Board", Regex = @"(?<=(Board(\s+)?:(\s+)?))[0-9a-zA-Z-_\.]+", Type = "string", Show = false, Label = "Board" },
                new() { Key = "Barcode", Regex = @"(?<=(Barcode(\s+)?:(\s+)?))([a-zA-Z0-9-_]+)(?=[\s]+)", Type = "string", Label = "Barcode" },
                new() { Key = "soft_version", Regex = @"(?<=(Soft  version(\s+)?:(\s+)?))[a-zA-Z0-9./]+", Type = "string", Label = "Soft version" },
                new() { Key = "Build Time", Regex = @"(?<=(Release Date(\s+)?:(\s+)?))(\d+-\d+-\d+)", Type = "string", Label = "Release date" },
                new() { Key = "Specification", Regex = @"(?<=(Specification(\s+)?:(\s+)?))[\w/+-]+", Type = "string", Label = "Specification" },
                new() { Key = "Cell Number", Regex = @"(?<=(Cell Number(\s+)?:(\s+)?))[\w./+-]+", Type = "string", Label = "Cell number" }
            ]
        },
        Update = new UpdateConfig
        {
            Command = "updata",
            BaudRate = 115200,
            UseXmodem1K = true,
            ResendCount = 20,
            ConnectCount = 3,
            WaitStartUpdateTimeoutSeconds = 5,
            WaitPacketTimeoutSeconds = 2,
            WaitFinishUpdateTimeoutSeconds = 5,
            PacketIntervalMs = 10,
            UpdateStartFlag = "C" + UpdateConfig.NakStr + UpdateConfig.NakStr + UpdateConfig.NakStr,
            FinishFlagRegex = "Updata OK",
            LastErrorRegexes = [UpdateConfig.NakStr + "{3,}", "Updata error last time", "Please updata again", "Update Error"],
            BackToSystemRegexes = ["Return BMS System"],
            WriteBarcode = true,
            WriteBarcodeCommand = "tbar",
            WriteBarcodeFlag = "Test result:pass",
            ClearEEprom = false,
            ClearEEpromCommand = "eepe 0",
            ClearEEpromFlag = "Command completed successfully",
            ResetCommand = "trst",
            BinBoardInfoOffset = 0x418,
            BinBoardInfoLength = 0x0B,
            BinVersionOffset = 0x400,
            BinVersionLength = 4,
            Rules =
            [
                // UP5000 is the primary/default model — listed first so it matches first.
                new() { DeviceName = "UP5000", Boards = ["NF4.E2"], BinBoardInfo = "US2000C_NF4" },
                new() { DeviceName = "UP5000", Boards = [], BinBoardInfo = "US2000C" },
                new() { DeviceName = "US5000", Boards = [], BinBoardInfo = "US5000" },
                new() { DeviceName = "US5000", Boards = ["NF4.E3"], VersionCheck = VersionCheckType.Less, Version = PackVersion(2, 0), BinBoardInfo = "E32000C_NF4" },
                new() { DeviceName = "US5000", Boards = ["NF4.E3"], VersionCheck = VersionCheckType.GreaterEqual, Version = PackVersion(2, 0), BinBoardInfo = "US2000C_NF4" },
                new() { DeviceName = "US3000C", Boards = ["NF4.E2"], BinBoardInfo = "US2000C_NF4" },
                new() { DeviceName = "US3000C", Boards = [], BinBoardInfo = "US2000C" },
                new() { DeviceName = "US2000C", Boards = ["NF4.E2"], BinBoardInfo = "US2000C_NF4" },
                new() { DeviceName = "US2000C", Boards = ["ST1"], BinBoardInfo = "US2000C" }
            ]
        }
    };

    /// <summary>Packs major.minor the way the original did: minor in byte0, major in byte1.</summary>
    public static int PackVersion(byte major, byte minor) => minor | (major << 8);
}
