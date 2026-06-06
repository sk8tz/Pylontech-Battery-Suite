using System.Text;
using System.Text.RegularExpressions;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.Core.Services;

/// <summary>
/// Async wrapper over an <see cref="ISerialTransport"/>. Accumulates an ASCII receive
/// buffer ("residue"), surfaces raw output for a live terminal, and offers awaitable
/// wait/send primitives. Replaces the original <c>PylonSerialPort</c>'s
/// AutoResetEvent-driven blocking model with Tasks.
/// </summary>
public sealed class PylonConsole(ISerialTransport transport) : IDisposable
{
    private readonly StringBuilder _rx = new();
    private readonly Lock _gate = new();
    private TaskCompletionSource<bool>? _waiter;
    private Func<string, bool>? _predicate;

    /// <summary>Raw text exactly as it arrives from the port (for a terminal view).</summary>
    public event EventHandler<string>? Output;

    public ISerialTransport Transport => transport;

    public string Residue
    {
        get { lock (_gate) return _rx.ToString(); }
    }

    public void Attach() => transport.DataReceived += OnData;

    public void ClearBuffer()
    {
        lock (_gate) _rx.Clear();
    }

    public bool ResidueContains(string token)
    {
        lock (_gate) return _rx.ToString().Contains(token);
    }

    private void OnData(object? sender, byte[] data)
    {
        string text = Encoding.ASCII.GetString(data);
        Output?.Invoke(this, text);
        lock (_gate)
        {
            _rx.Append(text);
            if (_predicate is not null && _predicate(_rx.ToString()))
            {
                _waiter?.TrySetResult(true);
                _predicate = null;
                _waiter = null;
            }
        }
    }

    /// <summary>Waits until <paramref name="predicate"/> holds over the residue, or times out.</summary>
    public async Task<bool> WaitForAsync(Func<string, bool> predicate, int timeoutMs, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (predicate(_rx.ToString())) return true;
            _predicate = predicate;
            _waiter = tcs;
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        await using var reg = cts.Token.Register(() => tcs.TrySetResult(false));
        bool matched = await tcs.Task.ConfigureAwait(false);

        lock (_gate)
        {
            if (ReferenceEquals(_waiter, tcs)) { _predicate = null; _waiter = null; }
        }
        return matched;
    }

    public Task<bool> WaitForStringAsync(string token, int timeoutMs, CancellationToken ct = default)
        => WaitForAsync(buffer => buffer.Contains(token), timeoutMs, ct);

    public Task<bool> WaitForRegexAsync(Regex regex, int timeoutMs, CancellationToken ct = default)
        => WaitForAsync(buffer => regex.IsMatch(buffer), timeoutMs, ct);

    /// <summary>Clears the buffer, sends a line, and waits for a completion predicate. Returns residue.</summary>
    public async Task<string> SendAsync(string command, Func<string, bool> donePredicate, int timeoutMs, CancellationToken ct = default)
    {
        ClearBuffer();
        WriteLine(command);
        await WaitForAsync(donePredicate, timeoutMs, ct).ConfigureAwait(false);
        return Residue;
    }

    public void WriteLine(string command) => WriteRaw(command + "\r");

    public void WriteRaw(string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        transport.Write(bytes, 0, bytes.Length);
    }

    public void WriteBytes(byte[] frame) => transport.Write(frame, 0, frame.Length);

    public void Dispose()
    {
        transport.DataReceived -= OnData;
    }
}
