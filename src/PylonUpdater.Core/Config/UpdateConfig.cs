namespace PylonUpdater.Core.Config;

/// <summary>
/// Firmware-update parameters. Clean JSON port of the original <c>UpdateConfig.xml</c>
/// (parsed by <c>UpdateInfo.InitializeUpdateFlags</c>).
/// </summary>
public sealed class UpdateConfig
{
    // --- protocol control characters (fixed) ---
    public const byte Ack = 0x06;
    public const byte Nak = 0x15;
    public const byte Can = 0x18;
    public const byte Eot = 0x04;

    public static string AckStr => ((char)Ack).ToString();
    public static string NakStr => ((char)Nak).ToString();
    public static string CanStr => ((char)Can).ToString();

    // --- transfer parameters ---
    public string Command { get; set; } = "updata";
    public int BaudRate { get; set; } = 115200;
    public bool UseXmodem1K { get; set; } = true;
    public int ResendCount { get; set; } = 20;
    public int ConnectCount { get; set; } = 3;
    public int WaitStartUpdateTimeoutSeconds { get; set; } = 5;
    public int WaitFinishUpdateTimeoutSeconds { get; set; } = 5;
    public int WaitPacketTimeoutSeconds { get; set; } = 2;
    public int PacketIntervalMs { get; set; } = 10;

    /// <summary>String that signals the bootloader is ready for the first packet ("C" + NAK*3).</summary>
    public string UpdateStartFlag { get; set; } = "C" + "";

    /// <summary>Regex matched against the residue to detect a successful finish (e.g. "Updata OK").</summary>
    public string FinishFlagRegex { get; set; } = "Updata OK";

    /// <summary>Regexes meaning "the previous update failed / please update again".</summary>
    public List<string> LastErrorRegexes { get; set; } =
        ["{3,}", "updata again", "Update Error", "Updata error last time", "Please updata again"];

    /// <summary>Regexes meaning the device returned to the BMS system.</summary>
    public List<string> BackToSystemRegexes { get; set; } = ["Return BMS System", "back to"];

    // --- post-update actions ---
    public bool WriteBarcode { get; set; } = true;
    public string WriteBarcodeCommand { get; set; } = "tbar";
    public string WriteBarcodeFlag { get; set; } = "Test result:pass";

    public bool ClearEEprom { get; set; }
    public string ClearEEpromCommand { get; set; } = "eepe 0";
    public string ClearEEpromFlag { get; set; } = "Command completed successfully";

    public string ResetCommand { get; set; } = "trst";

    // --- bin layout (offsets into the .bin) ---
    public int BinBoardInfoOffset { get; set; } = 0x418;
    public int BinBoardInfoLength { get; set; } = 0x0B;
    public int BinVersionOffset { get; set; } = 0x400;
    public int BinVersionLength { get; set; } = 4;

    // --- device/board → firmware rules ---
    public List<BoardBinRule> Rules { get; set; } = [];
}
