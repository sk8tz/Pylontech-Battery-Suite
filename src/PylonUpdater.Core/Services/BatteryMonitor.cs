using PylonUpdater.Core.Monitoring;

namespace PylonUpdater.Core.Services;

/// <summary>
/// Polls the battery console on an interval over the shared <see cref="ConnectionService"/>
/// and exposes the parsed <see cref="BatteryStack"/> and per-cell data. GUI counterpart of the
/// ESP8266 monitor's poll loop — it never opens its own port.
/// </summary>
public sealed class BatteryMonitor(ConnectionService connection)
{
    private CancellationTokenSource? _poll;

    public BatteryStack? Latest { get; private set; }

    public event Action<BatteryStack>? StackUpdated;
    public event Action<string>? Error;

    private PylonConsole Console => connection.Console
        ?? throw new InvalidOperationException("Not connected.");

    public async Task<BatteryStack?> PollOnceAsync(CancellationToken ct = default)
    {
        if (connection.Console is null) return null;
        string response = await Console.SendAsync(
            "pwr",
            b => b.Contains("Command completed successfully") || b.Contains("pylon>"),
            5000, ct).ConfigureAwait(false);

        if (PwrParser.TryParse(response, out var stack))
        {
            Latest = stack;
            StackUpdated?.Invoke(stack);
            return stack;
        }
        Error?.Invoke("Failed to parse 'pwr' response.");
        return null;
    }

    /// <summary>Fetches per-cell voltages/temperatures for a pack via the <c>bat N</c> command.</summary>
    public async Task<PackCells?> FetchCellsAsync(int packIndex, CancellationToken ct = default)
    {
        if (connection.Console is null) return null;
        string response = await Console.SendAsync(
            $"bat {packIndex}",
            b => b.Contains("Command completed successfully") || b.Contains("pylon>"),
            5000, ct).ConfigureAwait(false);

        return BatParser.TryParse(response, packIndex, out var cells) ? cells : null;
    }

    /// <summary>Fetches per-cell State-of-Health (status + counter) via the <c>soh</c> command.</summary>
    public async Task<List<CellHealth>> FetchHealthAsync(CancellationToken ct = default)
    {
        if (connection.Console is null) return [];
        string response = await Console.SendAsync(
            "soh",
            b => b.Contains("Command completed successfully") || b.Contains("pylon>"),
            5000, ct).ConfigureAwait(false);

        return SohParser.TryParse(response, out var cells) ? cells : [];
    }

    public async Task StartAsync(int intervalSeconds, CancellationToken ct = default)
    {
        _poll = CancellationTokenSource.CreateLinkedTokenSource(ct);
        int delayMs = Math.Max(1, intervalSeconds) * 1000;
        while (!_poll.IsCancellationRequested)
        {
            try { await PollOnceAsync(_poll.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { Error?.Invoke(ex.Message); }
            try { await Task.Delay(delayMs, _poll.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    public void Stop() => _poll?.Cancel();

    /// <summary>Sends an arbitrary console command (the web "/req" passthrough).</summary>
    public async Task<string> SendRawAsync(string command, CancellationToken ct = default)
    {
        if (connection.Console is null) return "";
        return await Console.SendAsync(
            command,
            b => b.Contains("pylon>") || b.Contains("Command completed successfully"),
            5000, ct).ConfigureAwait(false);
    }
}
