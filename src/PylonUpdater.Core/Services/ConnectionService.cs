using PylonUpdater.Core.Config;
using PylonUpdater.Core.Devices;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.Core.Services;

/// <summary>
/// The single place the whole app talks to the battery. Owns one
/// <see cref="ISerialTransport"/> + <see cref="PylonConsole"/>, handles the console shift
/// handshake and device-info read, and is shared by both the firmware updater and the
/// battery monitor so there is never more than one open connection.
/// </summary>
public sealed class ConnectionService(PylonConfig config)
{
    private ISerialTransport? _transport;
    private PylonConsole? _console;
    private PylonProtocolClient? _protocol;

    public PylonConfig Config => config;
    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public LinkMode Mode { get; private set; } = LinkMode.Console;
    public DeviceInfo? Device { get; private set; }
    public int BaudRate { get; private set; } = 115200;

    public bool IsConnected => State is ConnectionState.Connected or ConnectionState.LastUpdateError;
    public PylonConsole? Console => _console;
    public PylonProtocolClient? Protocol => _protocol;
    public ISerialTransport? Transport => _transport;

    public event Action<ConnectionState>? StateChanged;
    public event Action<string>? Log;
    public event Action<string>? Terminal;
    public event Action<DeviceInfo>? DeviceUpdated;

    private void SetState(ConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }

    public async Task<bool> ConnectAsync(ISerialTransport transport, int baud, bool immediate, bool resumeLast,
        LinkMode mode = LinkMode.Console, CancellationToken ct = default)
    {
        _transport = transport;
        BaudRate = baud;
        Mode = mode;
        SetState(ConnectionState.Connecting);
        transport.BaudRate = baud;
        transport.Open();

        if (mode == LinkMode.Protocol)
        {
            _protocol = new PylonProtocolClient(transport);
            _protocol.Attach();
            try
            {
                var (dev, _, _) = await _protocol.GetManufacturerAsync(ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(dev)) Log?.Invoke($"BMS: {dev}");
            }
            catch (Exception ex) { Log?.Invoke($"BMS handshake: {ex.Message}"); }
            SetState(ConnectionState.Connected);
            Log?.Invoke("Connected (RS485 protocol).");
            return true;
        }

        _console = new PylonConsole(transport);
        _console.Output += (_, text) => Terminal?.Invoke(text);
        _console.Attach();

        if (resumeLast)
            _console.WriteBytes([0x03]); // abort any pending bootloader session

        if (immediate)
        {
            SetState(ConnectionState.Connected);
            Log?.Invoke("Immediate-update mode: console shift skipped.");
            return true;
        }

        for (int attempt = 0; attempt < Math.Max(1, config.Connection.TryTimes); attempt++)
        {
            if (await ShiftToConsoleAsync(ct).ConfigureAwait(false))
            {
                await ReadDeviceInfoAsync(ct).ConfigureAwait(false);
                SetState(ConnectionState.Connected);
                Log?.Invoke("Connected.");
                return true;
            }
            await Task.Delay(300, ct).ConfigureAwait(false);
        }

        SetState(ConnectionState.Disconnected);
        Log?.Invoke("Connection timed out.");
        return false;
    }

    public void SetBaudRate(int baud)
    {
        BaudRate = baud;
        if (_transport is { IsOpen: true })
            _transport.BaudRate = baud;
    }

    public async Task<bool> ShiftToConsoleAsync(CancellationToken ct = default)
    {
        if (_console is null || _transport is null) return false;
        try
        {
            if (config.Connection.NeedShift)
            {
                _transport.BaudRate = config.Connection.ShiftBaud;
                await Task.Delay(500, ct).ConfigureAwait(false);
                _console.WriteBytes(config.Connection.ShiftSequenceBytes());
            }
            await Task.Delay(500, ct).ConfigureAwait(false);
            _transport.BaudRate = BaudRate;
            await Task.Delay(500, ct).ConfigureAwait(false);

            foreach (var cmd in config.Connection.ConnectCommands)
            {
                string flag = cmd.EndFlag;
                string r = await _console.SendAsync(cmd.Command, b => b.Contains(flag), cmd.TimeoutSeconds * 1000, ct)
                    .ConfigureAwait(false);
                if (!r.Contains(flag)) return false;
            }
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Log?.Invoke($"Console shift failed: {ex.Message}");
            return false;
        }
    }

    public async Task ReadDeviceInfoAsync(CancellationToken ct = default)
    {
        if (_console is null) return;
        string response = await _console.SendAsync(config.Connection.InfoCommand, RegularDone, 5000, ct).ConfigureAwait(false);
        Device = DeviceInfo.Parse(response, config.Connection.DeviceInfoFields);
        DeviceUpdated?.Invoke(Device);
    }

    /// <summary>Sends an arbitrary console command and returns the response (the terminal passthrough).</summary>
    public async Task<string> SendCommandAsync(string command, CancellationToken ct = default)
    {
        if (_console is null) return "";
        return await _console.SendAsync(
            command,
            b => b.Contains("pylon>") || b.Contains("Command completed successfully"),
            5000, ct).ConfigureAwait(false);
    }

    public void MarkLastUpdateError() => SetState(ConnectionState.LastUpdateError);
    public void MarkDisconnectedState() => SetState(ConnectionState.Disconnected);
    public void MarkConnectedState() => SetState(ConnectionState.Connected);

    public async Task DisconnectAsync()
    {
        try
        {
            if (_console is not null && config.Connection.NeedCmdQuit)
                _console.WriteLine(config.Connection.QuitCommand);
            await Task.Delay(100).ConfigureAwait(false);
        }
        catch { /* ignore */ }
        finally
        {
            _transport?.Close();
            _transport?.Dispose();
            _console?.Dispose();
            _protocol?.Dispose();
            _console = null;
            _protocol = null;
            _transport = null;
            SetState(ConnectionState.Disconnected);
            Log?.Invoke("Disconnected.");
        }
    }

    internal static bool RegularDone(string b) => b.Contains("pylon>") || b.Contains("pylon_debug>");
}
