using System.IO.Ports;
using PylonUpdater.Core.Emulation;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.Serial;

/// <summary>
/// Desktop serial transport over <see cref="SerialPort"/> (Windows / Linux / macOS).
/// Mirrors the original <c>PylonSerialPort.Create/ConfigBaudrate</c> setup:
/// 8-N-1, 4 MiB buffers, byte-threshold 1, read via DataReceived → ReadExisting.
/// </summary>
public sealed class SystemIoPortsTransport : ISerialTransport
{
    private readonly SerialPort _port;

    public SystemIoPortsTransport(string portName)
    {
        _port = new SerialPort(portName)
        {
            ReadBufferSize = 4 * 1024 * 1024,
            WriteBufferSize = 4 * 1024 * 1024,
            ReceivedBytesThreshold = 1,
            StopBits = StopBits.One,
            DataBits = 8,
            Parity = Parity.None,
            Handshake = Handshake.None
        };
        _port.DataReceived += OnDataReceived;
    }

    public string PortName => _port.PortName;
    public bool IsOpen => _port.IsOpen;

    public int BaudRate
    {
        get => _port.BaudRate;
        set
        {
            // The original closed/reopened the port to apply a new baud rate.
            bool wasOpen = _port.IsOpen;
            if (wasOpen) _port.Close();
            _port.BaudRate = value;
            if (wasOpen) _port.Open();
        }
    }

    public event EventHandler<byte[]>? DataReceived;

    public void Open()
    {
        if (!_port.IsOpen) _port.Open();
    }

    public void Close()
    {
        if (_port.IsOpen) _port.Close();
    }

    public void Write(byte[] data, int offset, int count) => _port.Write(data, offset, count);

    public void DiscardBuffers()
    {
        if (!_port.IsOpen) return;
        _port.DiscardInBuffer();
        _port.DiscardOutBuffer();
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            int n = _port.BytesToRead;
            if (n <= 0) return;
            var buffer = new byte[n];
            int read = _port.Read(buffer, 0, n);
            if (read < n) Array.Resize(ref buffer, read);
            DataReceived?.Invoke(this, buffer);
        }
        catch (Exception) { /* port closed mid-read */ }
    }

    public void Dispose()
    {
        _port.DataReceived -= OnDataReceived;
        if (_port.IsOpen) _port.Close();
        _port.Dispose();
    }
}

/// <summary>Desktop transport factory — enumerates real COM ports and flags flashing as supported.</summary>
public sealed class SystemIoPortsTransportFactory : ISerialTransportFactory
{
    public bool IsFlashingSupported => true;

    public IReadOnlyList<string> GetPortNames()
    {
        var names = SerialPort.GetPortNames();
        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
        // Offer the built-in emulators first so the app is testable without hardware.
        return [.. Emulator.PortNames, .. names];
    }

    public ISerialTransport Create(string portName) =>
        Emulator.IsEmulatorPort(portName) ? Emulator.Create(portName) : new SystemIoPortsTransport(portName);
}
