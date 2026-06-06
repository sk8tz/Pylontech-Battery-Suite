namespace PylonUpdater.Core.Monitoring;

/// <summary>
/// Parses the <c>bat N</c> console command into per-cell data. The column layout varies between
/// firmwares, so this uses tolerant tokenisation rather than fixed offsets: a cell row is an
/// integer index followed by a plausible cell voltage (1000–5000 mV), current and temperature,
/// with optional trailing state words. Cell imbalance (max−min voltage) is the key output.
/// </summary>
public static class BatParser
{
    private const long MinCellMv = 1000;
    private const long MaxCellMv = 5000;

    public static bool TryParse(string response, int packIndex, out PackCells pack)
    {
        var cells = new List<Cell>();
        foreach (string raw in response.Replace("\r", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            string[] t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 4) continue;

            // index, voltage, current, temperature must be integers; voltage in cell range
            if (!int.TryParse(t[0], out int index)) continue;
            if (!long.TryParse(t[1], out long volt) || volt < MinCellMv || volt > MaxCellMv) continue;
            if (!long.TryParse(t[2], out long curr)) continue;
            if (!long.TryParse(t[3], out long tempr)) continue;

            // Real UP5000 bat rows also carry per-cell Coulomb % and capacity (… 60% 30056 mAH).
            int soc = -1;
            long capacity = -1;
            for (int i = 8; i < t.Length; i++)
            {
                if (soc < 0 && t[i].EndsWith('%') && int.TryParse(t[i].TrimEnd('%'), out int p)) soc = p;
                else if (capacity < 0 && long.TryParse(t[i], out long cap) && cap > 100) capacity = cap;
            }

            cells.Add(new Cell
            {
                Index = index,
                Voltage = volt,
                Current = curr,
                Temperature = tempr,
                BaseState = t.Length > 4 ? t[4] : "",
                VoltState = t.Length > 5 ? t[5] : "",
                CurrState = t.Length > 6 ? t[6] : "",
                TempState = t.Length > 7 ? t[7] : "",
                SocPercent = soc,
                Capacity = capacity
            });
        }

        pack = new PackCells { PackIndex = packIndex, Cells = cells };
        return cells.Count > 0;
    }
}
