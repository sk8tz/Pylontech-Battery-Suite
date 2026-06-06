namespace PylonUpdater.Core.Monitoring;

/// <summary>Per-cell state-of-health row from the <c>soh</c> console command.</summary>
public sealed class CellHealth
{
    public int Index { get; init; }
    public long Voltage { get; init; }       // mV
    public int SohCount { get; init; } = -1;  // SOHCount (firmware health counter)
    public string SohStatus { get; init; } = ""; // SOHStatus, e.g. "Normal"
    public int SohPercent { get; init; } = -1;   // % when a firmware reports one instead

    public bool IsNormal => SohStatus is "" or "Normal";
}

/// <summary>
/// Parses the <c>soh</c> command. Validated against a real UP5000-family capture whose format is
/// <c>Battery Voltage SOHCount SOHStatus</c> (per cell, e.g. <c>0 3421 0 Normal</c>) — i.e. a health
/// status + counter, not a percentage. Also accepts a percentage form if a firmware reports one.
/// Tolerant tokenisation so it survives column differences between models.
/// </summary>
public static class SohParser
{
    public static bool TryParse(string response, out List<CellHealth> cells)
    {
        cells = [];
        foreach (string raw in response.Replace("\r", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 2) continue;
            if (!int.TryParse(t[0], out int index)) continue;

            long voltage = -1;
            int count = -1, percent = -1;
            string status = "";

            for (int i = 1; i < t.Length; i++)
            {
                string tok = t[i];
                if (tok.EndsWith('%') && int.TryParse(tok.TrimEnd('%'), out int p)) { percent = p; continue; }
                if (long.TryParse(tok, out long n))
                {
                    if (voltage < 0 && n is >= 1000 and <= 5000) voltage = n;   // cell mV
                    else if (count < 0) count = (int)n;                          // SOHCount
                    continue;
                }
                if (status.Length == 0 && tok.Length > 1) status = tok;          // SOHStatus word
            }

            // A real health row has at least a status, a count, or a percentage.
            if (status.Length == 0 && count < 0 && percent < 0) continue;

            cells.Add(new CellHealth
            {
                Index = index,
                Voltage = voltage < 0 ? 0 : voltage,
                SohCount = count,
                SohStatus = status,
                SohPercent = percent
            });
        }
        return cells.Count > 0;
    }
}
