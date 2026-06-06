using System.Text.RegularExpressions;
using PylonUpdater.Core.Config;
using PylonUpdater.Core.Devices;
using PylonUpdater.Core.Protocol;

namespace PylonUpdater.Core.Services;

/// <summary>
/// Async firmware-flash pipeline (XMODEM handshake → transfer → post-update). Operates on the
/// shared <see cref="ConnectionService"/> — it never opens its own port, so connectivity lives
/// in exactly one place. Port of the original <c>MsgBackgroundWorker</c> update flow.
/// </summary>
public sealed class FirmwareUpdater(ConnectionService connection)
{
    private PylonConfig Config => connection.Config;
    private PylonConsole Console => connection.Console
        ?? throw new InvalidOperationException("Not connected.");

    private Regex Finish => new(Config.Update.FinishFlagRegex, RegexOptions.IgnoreCase);
    private Regex[] LastErrors => [.. Config.Update.LastErrorRegexes.Select(r => new Regex(r, RegexOptions.IgnoreCase))];
    private Regex[] BackToSystem => [.. Config.Update.BackToSystemRegexes.Select(r => new Regex(r, RegexOptions.IgnoreCase))];

    public event Action<string>? Log;
    public event Action<int>? Progress;
    public event Action<UpdateStep>? StepChanged;

    private static string Ack => UpdateConfig.AckStr;
    private static string Nak => UpdateConfig.NakStr;
    private static string Can => UpdateConfig.CanStr;

    public Task<UpdateResult> UpdateAsync(string binPath, bool clearEeprom, CancellationToken ct = default)
        => RunGuarded(() => DoUpdateAsync(binPath, clearEeprom, resume: false, ct));

    public Task<UpdateResult> ResumeUpdateAsync(string binPath, bool clearEeprom, CancellationToken ct = default)
        => RunGuarded(() => DoUpdateAsync(binPath, clearEeprom, resume: true, ct));

    private async Task<UpdateResult> RunGuarded(Func<Task<UpdateResult>> body)
    {
        try { return await body().ConfigureAwait(false); }
        catch (OperationCanceledException) { return UpdateResult.Fail("Cancelled."); }
        catch (Exception ex)
        {
            StepChanged?.Invoke(UpdateStep.Failed);
            return UpdateResult.Fail(ex.Message);
        }
    }

    private async Task<UpdateResult> DoUpdateAsync(string binPath, bool clearEeprom, bool resume, CancellationToken ct)
    {
        StepChanged?.Invoke(UpdateStep.BeforeStart);

        if (!resume)
            await connection.ReadDeviceInfoAsync(ct).ConfigureAwait(false);

        string deviceName = connection.Device?.DeviceName ?? "";
        string board = connection.Device?.Board ?? "";

        var selection = new FirmwareImageSelector(Config.Update).Select(binPath, deviceName, board);
        Log?.Invoke(selection.Info);
        if (!selection.Success)
        {
            StepChanged?.Invoke(UpdateStep.Failed);
            return UpdateResult.Fail(selection.Info);
        }

        StepChanged?.Invoke(UpdateStep.BinSelected);
        var image = XmodemImage.From(selection.Payload, Config.Update.UseXmodem1K);
        int n = image.PacketCount;
        Progress?.Invoke(0);

        if (resume && !await EnterBootloaderAsync(ct).ConfigureAwait(false))
            return UpdateResult.Fail("Failed to enter bootloader mode.");

        if (!await WaitForTransferStartAsync(ct).ConfigureAwait(false))
            return UpdateResult.Fail("Did not receive the flag to start the first packet.");

        connection.SetBaudRate(Config.Update.BaudRate);
        await Task.Delay(1000, ct).ConfigureAwait(false);

        var transfer = await TransferAsync(image, n, ct).ConfigureAwait(false);
        if (!transfer.Success) return transfer;

        StepChanged?.Invoke(UpdateStep.BinFinished);
        Console.ClearBuffer();

        if (resume)
        {
            Progress?.Invoke(80);
            StepChanged?.Invoke(UpdateStep.WaitingFinish);
            if (!await Console.WaitForRegexAsync(Finish, Config.Update.WaitFinishUpdateTimeoutSeconds * 1000, ct).ConfigureAwait(false))
            {
                StepChanged?.Invoke(UpdateStep.Failed);
                return UpdateResult.Fail("Did not receive the update-finished flag.");
            }
        }

        await FinishAsync(clearEeprom, ct).ConfigureAwait(false);
        StepChanged?.Invoke(UpdateStep.Complete);
        Progress?.Invoke(100);
        return UpdateResult.Ok();
    }

    private async Task<bool> EnterBootloaderAsync(CancellationToken ct)
    {
        Console.ClearBuffer();
        for (int i = 0; i < 5000; i++)
        {
            Console.WriteLine("pylon");
            if (Console.ResidueContains("Program start"))
            {
                StepChanged?.Invoke(UpdateStep.EnteringBootloader);
                return true;
            }
            await Task.Delay(1, ct).ConfigureAwait(false);
        }
        return false;
    }

    /// <summary>Waits ~15 s for the "C&lt;NAK&gt;&lt;NAK&gt;&lt;NAK&gt;" transfer-ready flag, nudging with the update command.</summary>
    private async Task<bool> WaitForTransferStartAsync(CancellationToken ct)
    {
        Console.ClearBuffer();
        string flag = Config.Update.UpdateStartFlag;
        for (int t = 0; t < 150; t++)
        {
            if (Console.ResidueContains(flag)) return true;
            if (t % 50 == 0) Console.WriteLine(Config.Update.Command);
            await Task.Delay(100, ct).ConfigureAwait(false);
        }
        return false;
    }

    private async Task<UpdateResult> TransferAsync(XmodemImage image, int n, CancellationToken ct)
    {
        for (int i = 0; i < n; i++)
        {
            if (i == 1) StepChanged?.Invoke(UpdateStep.Transferring);
            byte[] frame = image.Frames[i].ToBytes();
            int progress = (i + 1) * 70 / n;
            await Task.Delay(Config.Update.PacketIntervalMs, ct).ConfigureAwait(false);

            int timeout = i == 0 ? 10_000 : Config.Update.WaitPacketTimeoutSeconds * 1000;
            var result = await SendPackageAsync(frame, timeout, ct).ConfigureAwait(false);
            if (result == PackageResult.Ack) { Progress?.Invoke(progress); continue; }

            int naks = 0;
            while (true)
            {
                result = await SendPackageAsync(frame, Config.Update.WaitPacketTimeoutSeconds * 1000, ct).ConfigureAwait(false);
                switch (result)
                {
                    case PackageResult.UpdateAgain: return UpdateResult.Fail("Device asked to update again.");
                    case PackageResult.BackToSystem: return UpdateResult.Fail("Device returned to BMS system.");
                    case PackageResult.PortError: return UpdateResult.Fail("Serial port error during transfer.");
                    case PackageResult.Ack: break;
                }
                if (result == PackageResult.Ack) break;
                if (++naks > Config.Update.ResendCount)
                    return UpdateResult.Fail($"Packet {i + 1}: exceeded {Config.Update.ResendCount} retries.");
                Log?.Invoke($"Packet {i + 1}: NAK, retry {naks}/{Config.Update.ResendCount}.");
            }
            Progress?.Invoke(progress);
        }

        try { Console.WriteBytes([UpdateConfig.Eot]); }
        catch { return UpdateResult.Fail("Failed to send EOT after transfer."); }
        Progress?.Invoke(79);
        return UpdateResult.Ok("Transfer finished.");
    }

    private async Task<PackageResult> SendPackageAsync(byte[] frame, int timeoutMs, CancellationToken ct)
    {
        Console.ClearBuffer();
        try { Console.WriteBytes(frame); }
        catch { return PackageResult.PortError; }

        bool matched = await Console.WaitForAsync(
            b => b.Contains(Ack) || b.Contains(Nak) || b.Contains(Can), timeoutMs, ct).ConfigureAwait(false);

        string residue = Console.Residue;
        if (!matched)
        {
            if (LastErrors.Any(r => r.IsMatch(residue))) return PackageResult.UpdateAgain;
            if (BackToSystem.Any(r => r.IsMatch(residue))) return PackageResult.BackToSystem;
            return PackageResult.Nak;
        }
        if (residue.Contains(Nak)) return PackageResult.Nak;
        if (residue.Contains(Ack)) return PackageResult.Ack;
        if (residue.Contains(Can)) return PackageResult.Cancel;
        return PackageResult.Unknown;
    }

    private async Task FinishAsync(bool clearEeprom, CancellationToken ct)
    {
        connection.MarkDisconnectedState();

        if (!await ReconnectConsoleAsync(ct).ConfigureAwait(false))
        {
            StepChanged?.Invoke(UpdateStep.Failed);
            return;
        }
        StepChanged?.Invoke(UpdateStep.ConnectedAfterUpdate);

        if (clearEeprom)
        {
            string r = await Console.SendAsync(Config.Update.ClearEEpromCommand, ConnectionService.RegularDone, 5000, ct).ConfigureAwait(false);
            StepChanged?.Invoke(r.Contains(Config.Update.ClearEEpromFlag) ? UpdateStep.EEpromCleared : UpdateStep.EEpromClearFailed);
            Progress?.Invoke(85);
            Console.WriteLine(Config.Update.ResetCommand);
            Progress?.Invoke(90);
            StepChanged?.Invoke(UpdateStep.Reset);
            connection.MarkDisconnectedState();
            if (!await ReconnectConsoleAsync(ct).ConfigureAwait(false))
            {
                StepChanged?.Invoke(UpdateStep.Failed);
                return;
            }
        }

        if (Config.Update.WriteBarcode && !string.IsNullOrEmpty(connection.Device?.Barcode))
        {
            string cmd = $"{Config.Update.WriteBarcodeCommand} {connection.Device!.Barcode}";
            string r = await Console.SendAsync(cmd, ConnectionService.RegularDone, 5000, ct).ConfigureAwait(false);
            StepChanged?.Invoke(r.Contains(Config.Update.WriteBarcodeFlag) ? UpdateStep.BarcodeWritten : UpdateStep.BarcodeWriteFailed);
        }

        await connection.ReadDeviceInfoAsync(ct).ConfigureAwait(false);
        connection.MarkConnectedState();
    }

    private async Task<bool> ReconnectConsoleAsync(CancellationToken ct)
    {
        for (int attempt = 0; attempt < Config.Update.ConnectCount; attempt++)
        {
            if (await connection.ShiftToConsoleAsync(ct).ConfigureAwait(false)) return true;
            await Task.Delay(3000, ct).ConfigureAwait(false);
        }
        return false;
    }
}
