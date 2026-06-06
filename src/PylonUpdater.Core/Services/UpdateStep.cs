namespace PylonUpdater.Core.Services;

/// <summary>Connection state machine (port of <c>ConnectState</c>).</summary>
public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    LastUpdateError
}

/// <summary>
/// Which protocol the single connection speaks. <see cref="Console"/> = text debug console
/// (firmware update + pwr/bat/soh); <see cref="Protocol"/> = the V2.8 binary RS485/RS232 protocol
/// (rich analogs, limits, alarms) with no console shift.
/// </summary>
public enum LinkMode
{
    Console,
    Protocol
}

/// <summary>High-level update milestones surfaced to the UI/log (subset of <c>UpdateInfo.UpdateStep</c>).</summary>
public enum UpdateStep
{
    BeforeStart,
    BinSelected,
    EnteringBootloader,
    Transferring,
    BinFinished,
    WaitingFinish,
    ConnectedAfterUpdate,
    EEpromCleared,
    EEpromClearFailed,
    BarcodeWritten,
    BarcodeWriteFailed,
    Reset,
    Complete,
    Failed
}

/// <summary>Per-packet transfer result (port of <c>UpdateInfo.PackageTransFlag</c>).</summary>
public enum PackageResult
{
    Ack,
    Nak,
    Cancel,
    UpdateAgain,
    BackToSystem,
    PortError,
    Unknown
}

/// <summary>Outcome of an update run.</summary>
public readonly record struct UpdateResult(bool Success, string Message)
{
    public static UpdateResult Ok(string message = "Update complete.") => new(true, message);
    public static UpdateResult Fail(string message) => new(false, message);
}
