namespace PylonUpdater.Core.Monitoring;

/// <summary>
/// Parses the console <c>pwr</c> response into a <see cref="BatteryStack"/>. Aggregation logic is
/// a faithful port of <c>parsePwrResponse</c> (Pylontech-Battery-Monitoring), but field extraction
/// uses <b>positional tokenisation</b> rather than fixed character offsets so it works across the
/// differing column widths of US2000/US2000C/US3000C/US5000/UP/Force firmwares.
/// Column order: idx, volt, curr, tempr, tlow, thigh, vlow, vhigh, base, volt.st, curr.st, temp.st,
/// coulomb(%), date, time, b.v.st, b.t.st.
/// </summary>
public static class PwrParser
{
    public static bool TryParse(string response, out BatteryStack stack)
    {
        stack = new BatteryStack();
        if (!response.Contains("Command completed successfully"))
            return false;

        int chargeCnt = 0, dischargeCnt = 0, idleCnt = 0, alarmCnt = 0;
        int socAvg = 0, socLow = 0, tempHigh = 0, tempLow = 0;

        for (int ix = 0; ix < BatteryStack.MaxBatteries; ix++)
        {
            int index = ix + 1;
            string? line = FindRow(response, index);
            if (line is null) break;

            string[] t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var bat = new PylonBattery { Index = index };

            bool absent = line.Contains("Absent") || (t.Length > 8 && t[8] == "Absent");
            if (absent || t.Length < 13)
            {
                bat.IsPresent = false;
                bat.BaseState = "Absent";
                stack.Batteries.Add(bat);
                continue;
            }

            bat.IsPresent = true;
            bat.Voltage = Atol(t[1]);
            bat.Current = Atol(t[2]);
            bat.Tempr = Atol(t[3]);
            bat.CellTempLow = Atol(t[4]);
            bat.CellTempHigh = Atol(t[5]);
            bat.CellVoltLow = Atol(t[6]);
            bat.CellVoltHigh = Atol(t[7]);
            bat.BaseState = t[8];
            bat.VoltageState = t[9];
            bat.CurrentState = t[10];
            bat.TempState = t[11];
            bat.Soc = Atol(t[12].TrimEnd('%'));
            // B.V.St / B.T.St are the last two state words when the firmware reports them.
            if (t.Length >= 17)
            {
                bat.BVSt = t[^2];
                bat.BTSt = t[^1];
            }

            stack.Batteries.Add(bat);
            stack.BatteryCount++;
            stack.CurrentDC += bat.Current;
            stack.AvgVoltage += bat.Voltage;
            socAvg += (int)bat.Soc;

            if (!bat.IsNormal) alarmCnt++;
            else if (bat.IsCharging) chargeCnt++;
            else if (bat.IsDischarging) dischargeCnt++;
            else if (bat.IsIdle) idleCnt++;
            else alarmCnt++;

            if (stack.BatteryCount == 1)
            {
                socLow = (int)bat.Soc;
                tempLow = (int)bat.CellTempLow;
                tempHigh = (int)bat.CellTempHigh;
            }
            else
            {
                if (socLow > bat.Soc) socLow = (int)bat.Soc;
                if (tempHigh < bat.CellTempHigh) tempHigh = (int)bat.CellTempHigh;
                if (tempLow > bat.CellTempLow) tempLow = (int)bat.CellTempLow;
            }
        }

        if (stack.BatteryCount == 0)
            return false;

        stack.AvgVoltage /= stack.BatteryCount;
        stack.Soc = socLow;
        stack.Temp = tempHigh > 15000 ? tempHigh : tempLow;

        if (alarmCnt > 0)
            stack.BaseState = "Alarm!";
        else if (chargeCnt == stack.BatteryCount)
        {
            stack.BaseState = "Charge";
            stack.Soc = socAvg / stack.BatteryCount;
        }
        else if (dischargeCnt == stack.BatteryCount)
            stack.BaseState = "Dischg";
        else if (idleCnt == stack.BatteryCount)
            stack.BaseState = "Idle";
        else
            stack.BaseState = "Balance";

        return true;
    }

    private static string? FindRow(string response, int index)
    {
        string prefix = index + " ";
        foreach (string raw in response.Replace("\r", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith(prefix, StringComparison.Ordinal))
                return line;
        }
        return null;
    }

    /// <summary>C# equivalent of <c>atol</c>: optional sign + leading digits, else 0.</summary>
    private static long Atol(string s)
    {
        int i = 0;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
        int start = i;
        while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
        if (i == start) return 0;
        return long.TryParse(s.AsSpan(0, i), out long v) ? v : 0;
    }
}
