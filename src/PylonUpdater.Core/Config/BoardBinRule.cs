namespace PylonUpdater.Core.Config;

public enum VersionCheckType
{
    None,
    Less,
    LessEqual,
    Equal,
    Greater,
    GreaterEqual
}

/// <summary>
/// One device/board → firmware rule. Port of <c>UpdateInfo.DevBoardBinInfo</c>:
/// a candidate .bin is accepted only when the connected device name and board match,
/// the bin's embedded board-info string matches, and the version satisfies the check.
/// </summary>
public sealed class BoardBinRule
{
    public string DeviceName { get; set; } = "";

    /// <summary>Acceptable board strings (the original split on '|'). Empty = any board.</summary>
    public List<string> Boards { get; set; } = [];

    public VersionCheckType VersionCheck { get; set; } = VersionCheckType.None;

    /// <summary>Configured comparison version (packed minor|major&lt;&lt;8). -1 when unset.</summary>
    public int Version { get; set; } = -1;

    /// <summary>Board-info string that must be present in the .bin at the configured offset.</summary>
    public string BinBoardInfo { get; set; } = "";

    public bool CheckVersion(int version) => VersionCheck switch
    {
        VersionCheckType.Equal => version == Version,
        VersionCheckType.Less => version < Version,
        VersionCheckType.LessEqual => version <= Version,
        VersionCheckType.Greater => version > Version,
        VersionCheckType.GreaterEqual => version >= Version,
        VersionCheckType.None => true,
        _ => false
    };

    public bool Matches(string deviceName, string board, int binVersion, string binBoardInfo) =>
        DeviceName == deviceName
        && (Boards.Count == 0 || Boards.Contains(board))
        && CheckVersion(binVersion)
        && BinBoardInfo == binBoardInfo;
}
