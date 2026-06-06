using System.Text;
using PylonUpdater.Core.Protocol.Rs485;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.Core.Emulation;

/// <summary>
/// In-memory <see cref="ISerialTransport"/> backed by an <see cref="EmulatedPylonBattery"/>. Lets the
/// whole app (console pages + RS485 BMS page + time-series) run against a simulated UP5000.
/// Detects console lines (ending in CR) and binary frames (starting with '~') and replies accordingly.
/// </summary>
public sealed class EmulatedSerialTransport : ISerialTransport
{
    private readonly EmulatedPylonBattery _battery;
    private readonly List<byte> _in = [];

    public EmulatedSerialTransport(BatteryProfile profile)
    {
        _battery = new EmulatedPylonBattery(profile);
        PortName = $"Demo: {profile.Name}";
    }

    public string PortName { get; }
    public bool IsOpen { get; private set; }
    public int BaudRate { get; set; } = 115200;

    public event EventHandler<byte[]>? DataReceived;

    public void Open() => IsOpen = true;
    public void Close() => IsOpen = false;
    public void DiscardBuffers() => _in.Clear();
    public void Dispose() => IsOpen = false;

    public void Write(byte[] data, int offset, int count)
    {
        for (int i = 0; i < count; i++) _in.Add(data[offset + i]);
        ProcessBuffer();
    }

    private void ProcessBuffer()
    {
        // Each request (console line or binary frame) terminates with CR (0x0D).
        int cr;
        while ((cr = _in.IndexOf(0x0D)) >= 0)
        {
            byte[] msg = _in.GetRange(0, cr + 1).ToArray();
            _in.RemoveRange(0, cr + 1);

            if (msg.Length > 0 && msg[0] == PylonFrame.Soi)
                RespondProtocol(msg);
            else
                RespondConsole(Encoding.ASCII.GetString(msg).Trim('\r', '\n', ' '));
        }
    }

    private void RespondConsole(string command)
    {
        if (command.Length == 0) return;
        string reply = _battery.HandleConsole(command);
        Emit(Encoding.ASCII.GetBytes(reply));
    }

    private void RespondProtocol(byte[] frame)
    {
        try
        {
            var f = PylonFrame.Decode(frame);
            byte[]? response = _battery.HandleProtocol(f.Cid2);
            if (response is not null) Emit(response);
        }
        catch { /* ignore malformed frames in the emulator */ }
    }

    private void Emit(byte[] bytes)
    {
        // Reply on a background thread with a tiny delay to mimic real serial latency.
        var handler = DataReceived;
        if (handler is null) return;
        Task.Run(async () =>
        {
            await Task.Delay(20).ConfigureAwait(false);
            handler(this, bytes);
        });
    }
}

/// <summary>Factory exposing each <see cref="BatteryProfile"/> as a selectable "Demo: NAME" port.</summary>
public static class Emulator
{
    public static IReadOnlyList<string> PortNames =>
        [.. BatteryProfile.All.Select(p => $"Demo: {p.Name}")];

    public static bool IsEmulatorPort(string name) => name.StartsWith("Demo:", StringComparison.Ordinal);

    public static ISerialTransport Create(string portName)
    {
        var profile = BatteryProfile.All.FirstOrDefault(p => $"Demo: {p.Name}" == portName)
                      ?? BatteryProfile.Up5000;
        return new EmulatedSerialTransport(profile);
    }
}
