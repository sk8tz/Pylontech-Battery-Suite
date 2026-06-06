namespace PylonUpdater.Core.Transport;

/// <summary>
/// Platform-neutral serial link. Desktop implements this with System.IO.Ports;
/// mobile builds supply a no-op implementation (flashing is desktop-only).
/// </summary>
public interface ISerialTransport : IDisposable
{
    string PortName { get; }
    bool IsOpen { get; }
    int BaudRate { get; set; }

    /// <summary>Raised on the read thread with whatever bytes just arrived.</summary>
    event EventHandler<byte[]>? DataReceived;

    void Open();
    void Close();
    void Write(byte[] data, int offset, int count);
    void DiscardBuffers();
}

/// <summary>Creates a transport for a given port name and enumerates available ports.</summary>
public interface ISerialTransportFactory
{
    /// <summary>True when the running platform can flash (desktop). False on mobile.</summary>
    bool IsFlashingSupported { get; }

    IReadOnlyList<string> GetPortNames();
    ISerialTransport Create(string portName);
}
