namespace PylonUpdater.Core.Config;

/// <summary>A single console handshake command and the pattern that ends its response.</summary>
public sealed class ConnectCommand
{
    public string Command { get; set; } = "";
    public string EndFlag { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 5;
}

/// <summary>One field scraped from the device "info" response via a regex.</summary>
public sealed class DeviceInfoField
{
    public string Key { get; set; } = "";
    public string Regex { get; set; } = "";
    public string Type { get; set; } = "string";
    public bool Show { get; set; } = true;
    public string? Label { get; set; }
}

/// <summary>
/// Connection / console-shift parameters. Clean JSON port of <c>ConnConfig.xml</c>
/// (parsed by <c>MsgBackgroundWorker.PreInitilize_LoadConnConfigXml</c>).
/// </summary>
public sealed class ConnectionConfig
{
    public int ShiftBaud { get; set; } = 9600;

    /// <summary>Hex byte sequence used to shift into console mode (space-separated, e.g. "7E 32 ...").</summary>
    public string ShiftSequenceHex { get; set; } = "";

    public int TryTimes { get; set; } = 2;
    public bool NeedShift { get; set; }
    public bool NeedCmdQuit { get; set; }
    public string QuitCommand { get; set; } = "cmdquit";

    public List<ConnectCommand> ConnectCommands { get; set; } =
    [
        new() { Command = "logout", EndFlag = "pylon", TimeoutSeconds = 5 },
        new() { Command = "login debug", EndFlag = "pylon_debug>", TimeoutSeconds = 15 }
    ];

    public string SerialCommEventFlag { get; set; } = "pylon_debug>";

    public string NameKey { get; set; } = "Device name";
    public string InfoCommand { get; set; } = "info";

    public List<DeviceInfoField> DeviceInfoFields { get; set; } = [];

    /// <summary>Decodes <see cref="ShiftSequenceHex"/> into raw bytes.</summary>
    public byte[] ShiftSequenceBytes()
    {
        if (string.IsNullOrWhiteSpace(ShiftSequenceHex))
            return [];
        return [.. ShiftSequenceHex
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(h => Convert.ToByte(h, 16))];
    }
}
