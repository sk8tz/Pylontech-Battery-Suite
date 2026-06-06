namespace PylonUpdater.Core.Transport;

/// <summary>
/// Factory used on platforms where raw serial flashing is unavailable (Android/iOS).
/// Reports no ports and refuses to create a transport, so the UI runs in monitor mode.
/// </summary>
public sealed class MonitorOnlyTransportFactory : ISerialTransportFactory
{
    public bool IsFlashingSupported => false;

    public IReadOnlyList<string> GetPortNames() => [];

    public ISerialTransport Create(string portName) =>
        throw new PlatformNotSupportedException("Firmware flashing is not supported on this platform.");
}
