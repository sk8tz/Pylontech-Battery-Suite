using System.IO.Compression;
using System.Text;
using PylonUpdater.Core.Config;

namespace PylonUpdater.Core.Devices;

/// <summary>Result of resolving which firmware payload to flash.</summary>
public readonly record struct FirmwareSelection(bool Success, byte[] Payload, string Info)
{
    public static FirmwareSelection Fail(string info) => new(false, [], info);
    public static FirmwareSelection Ok(byte[] payload, string info) => new(true, payload, info);
}

/// <summary>
/// Resolves the firmware payload for a connected device. A plain <c>.bin</c> is loaded as-is;
/// a <c>.zip</c> is searched for the single <c>.bin</c> whose embedded board-info + version
/// satisfy the configured <see cref="BoardBinRule"/>s. Port of <c>XModemData.UnzipBinFile</c>,
/// using <see cref="ZipArchive"/> instead of disk extraction.
/// </summary>
public sealed class FirmwareImageSelector(UpdateConfig config)
{
    public FirmwareSelection Select(string path, string deviceName, string board)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return FirmwareSelection.Ok(File.ReadAllBytes(path), $"Using bin file: {Path.GetFileName(path)}");

        using var archive = ZipFile.OpenRead(path);
        var matches = new List<(string Name, byte[] Bytes)>();

        foreach (var entry in archive.Entries)
        {
            if (entry.Length == 0) continue;
            byte[] bytes = ReadEntry(entry);
            string binBoardInfo = ReadString(bytes, config.BinBoardInfoOffset, config.BinBoardInfoLength);
            int binVersion = ReadInt32(bytes, config.BinVersionOffset, config.BinVersionLength);

            if (config.Rules.Any(r => r.Matches(deviceName, board, binVersion, binBoardInfo)))
                matches.Add((entry.FullName, bytes));
        }

        return matches switch
        {
            { Count: 0 } => FirmwareSelection.Fail("Zip contains no bin file usable for the current device."),
            { Count: > 1 } => FirmwareSelection.Fail(
                "Zip contains multiple bin files usable for the current device:\r\n" +
                string.Join(" ", matches.Select(m => m.Name))),
            _ => FirmwareSelection.Ok(matches[0].Bytes, $"Using bin file: {matches[0].Name}")
        };
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static string ReadString(byte[] bytes, int offset, int length)
    {
        if (offset + length > bytes.Length) return "";
        return Encoding.ASCII.GetString(bytes, offset, length).Trim('\0').Trim();
    }

    private static int ReadInt32(byte[] bytes, int offset, int length)
    {
        if (length < 4 || offset + 4 > bytes.Length) return -1;
        return BitConverter.ToInt32(bytes, offset);
    }
}
