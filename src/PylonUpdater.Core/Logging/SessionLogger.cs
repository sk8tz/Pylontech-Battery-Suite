using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PylonUpdater.Core.Logging;

/// <summary>One firmware-update attempt, recorded for traceability.</summary>
public sealed record UpdateRecord
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public string Port { get; init; } = "";
    public int BaudRate { get; init; }
    public string DeviceName { get; init; } = "";
    public string Board { get; init; } = "";
    public string Barcode { get; init; } = "";
    public string SoftVersion { get; init; } = "";
    public string BinFile { get; init; } = "";
    public int PacketCount { get; init; }
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public double DurationSeconds { get; init; }
}

/// <summary>
/// Persists update records to CSV and JSON — the open, portable replacement for the
/// original Excel interop export. Thread-safe append.
/// </summary>
public sealed class SessionLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly Lock _gate = new();
    private readonly string _csvPath;
    private readonly string _jsonDir;

    public string Directory { get; }

    public SessionLogger(string? baseDir = null)
    {
        Directory = baseDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "PylonUpdater", "logs");
        System.IO.Directory.CreateDirectory(Directory);
        _csvPath = Path.Combine(Directory, "update-log.csv");
        _jsonDir = Path.Combine(Directory, "sessions");
        System.IO.Directory.CreateDirectory(_jsonDir);
    }

    public string CsvPath => _csvPath;

    public void Append(UpdateRecord record)
    {
        lock (_gate)
        {
            WriteCsv(record);
            WriteJson(record);
        }
    }

    private void WriteCsv(UpdateRecord r)
    {
        bool exists = File.Exists(_csvPath);
        using var writer = new StreamWriter(_csvPath, append: true, Encoding.UTF8);
        if (!exists)
            writer.WriteLine("Timestamp,Port,BaudRate,DeviceName,Board,Barcode,SoftVersion,BinFile,PacketCount,Success,DurationSeconds,Message");
        writer.WriteLine(string.Join(',',
            Csv(r.Timestamp.ToString("o", CultureInfo.InvariantCulture)),
            Csv(r.Port),
            r.BaudRate.ToString(CultureInfo.InvariantCulture),
            Csv(r.DeviceName),
            Csv(r.Board),
            Csv(r.Barcode),
            Csv(r.SoftVersion),
            Csv(r.BinFile),
            r.PacketCount.ToString(CultureInfo.InvariantCulture),
            r.Success ? "true" : "false",
            r.DurationSeconds.ToString("F1", CultureInfo.InvariantCulture),
            Csv(r.Message)));
    }

    private void WriteJson(UpdateRecord r)
    {
        string name = $"{r.Timestamp:yyyyMMdd-HHmmss}-{(r.Success ? "ok" : "fail")}.json";
        File.WriteAllText(Path.Combine(_jsonDir, name), JsonSerializer.Serialize(r, JsonOptions));
    }

    private static string Csv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
