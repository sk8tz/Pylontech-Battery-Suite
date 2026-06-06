using PylonUpdater.Core.Protocol.Rs485;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.Core.Services;

/// <summary>
/// Talks the PYLON LFP RS232/RS485 binary protocol (V2.8) over an <see cref="ISerialTransport"/>:
/// sends an ASCII-hex request frame and awaits the <c>~…\r</c> response frame. Exposes the rich
/// data the text console can't easily give — cell analogs, cycles, capacity, limits, alarms.
/// </summary>
public sealed class PylonProtocolClient(ISerialTransport transport) : IDisposable
{
    private readonly List<byte> _rx = [];
    private readonly Lock _gate = new();
    private TaskCompletionSource<byte[]>? _waiter;

    public int Address { get; set; } = 2;

    public void Attach() => transport.DataReceived += OnData;

    private void OnData(object? sender, byte[] data)
    {
        lock (_gate)
        {
            _rx.AddRange(data);
            if (_waiter is null) return;
            if (TryExtractFrame(out var frame))
            {
                _waiter.TrySetResult(frame);
                _waiter = null;
            }
        }
    }

    private bool TryExtractFrame(out byte[] frame)
    {
        frame = [];
        int soi = _rx.IndexOf(PylonFrame.Soi);
        if (soi < 0) { _rx.Clear(); return false; }
        int eoi = _rx.IndexOf(PylonFrame.Eoi, soi + 1);
        if (eoi < 0) return false;
        frame = _rx.GetRange(soi, eoi - soi + 1).ToArray();
        _rx.RemoveRange(0, eoi + 1);
        return true;
    }

    public async Task<PylonFrame.Frame> SendAsync(int cid2, string info = "", int timeoutMs = 2000, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _rx.Clear();
            _waiter = tcs;
        }

        byte[] request = PylonFrame.Encode(Address, cid2, info);
        transport.Write(request, 0, request.Length);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        await using var reg = cts.Token.Register(() => tcs.TrySetCanceled());
        byte[] raw = await tcs.Task.ConfigureAwait(false);
        return PylonFrame.Decode(raw);
    }

    public async Task<AnalogSnapshot> GetAnalogAsync(CancellationToken ct = default)
        => BmsParsers.ParseAnalog((await SendAsync(0x42, "FF", 2000, ct).ConfigureAwait(false)).Info);

    public async Task<SystemParameters> GetSystemParametersAsync(CancellationToken ct = default)
        => BmsParsers.ParseSystemParameters((await SendAsync(0x47, "", 2000, ct).ConfigureAwait(false)).Info);

    public async Task<ManagementInfo> GetManagementAsync(CancellationToken ct = default)
        => BmsParsers.ParseManagement((await SendAsync(0x92, $"{Address:X2}", 2000, ct).ConfigureAwait(false)).Info);

    public async Task<(string DeviceName, string SoftwareVersion, string Manufacturer)> GetManufacturerAsync(CancellationToken ct = default)
        => BmsParsers.ParseManufacturer((await SendAsync(0x51, "", 2000, ct).ConfigureAwait(false)).Info);

    public async Task<string> GetSerialNumberAsync(CancellationToken ct = default)
        => BmsParsers.ParseSerialNumber((await SendAsync(0x93, $"{Address:X2}", 2000, ct).ConfigureAwait(false)).Info);

    public void Dispose() => transport.DataReceived -= OnData;
}
