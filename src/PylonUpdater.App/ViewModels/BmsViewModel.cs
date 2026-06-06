using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.App.Controls;
using PylonUpdater.Core.Protocol.Rs485;
using PylonUpdater.Core.Services;

namespace PylonUpdater.App.ViewModels;

/// <summary>
/// BMS data over the V2.8 binary RS485 protocol — the rich data the text console can't easily give:
/// cell analogs, cycle count, capacity, charge/discharge limits and management flags.
/// Available when the shared connection is in <see cref="LinkMode.Protocol"/> mode.
/// </summary>
public sealed partial class BmsViewModel : ObservableObject
{
    private readonly ConnectionService _conn;
    private CancellationTokenSource? _cts;

    public Action<Action> Post { get; set; } = a => a();
    public Action<Notification>? Notify { get; set; }
    public Strings L { get; } = Strings.Instance;

    public ObservableCollection<CellRow> Cells { get; } = [];
    public ObservableCollection<BmsSample> History { get; } = [];
    public int[] Intervals { get; } = [1, 2, 5, 10, 30];
    public string[] ChartMetrics { get; } = ["SOC", "Voltage", "Current", "Power", "Cell Δ", "All"];

    [ObservableProperty] private bool _showChart = true;
    [ObservableProperty] private string _selectedMetric = "SOC";
    [ObservableProperty] private IReadOnlyList<ChartSeries> _chartData = [];
    [ObservableProperty] private IReadOnlyList<DateTime> _chartTimes = [];

    private const int MaxHistory = 180;
    private static readonly IBrush GreenBrush = new ImmutableSolidColorBrush(Color.Parse("#16A34A"));
    private static readonly IBrush VioletBrush = new ImmutableSolidColorBrush(Color.Parse("#7C3AED"));
    private static readonly IBrush CyanBrush = new ImmutableSolidColorBrush(Color.Parse("#0891B2"));
    private static readonly IBrush BlueBrush = new ImmutableSolidColorBrush(Color.Parse("#2563EB"));
    private static readonly IBrush PinkBrush = new ImmutableSolidColorBrush(Color.Parse("#DB2777"));

    [ObservableProperty] private int _selectedInterval = 2;
    [ObservableProperty] private bool _isPolling;
    [ObservableProperty] private string _status = "";

    [ObservableProperty] private string _socText = "—";
    [ObservableProperty] private string _voltageText = "—";
    [ObservableProperty] private string _currentText = "—";
    [ObservableProperty] private string _powerText = "—";
    [ObservableProperty] private string _cyclesText = "—";
    [ObservableProperty] private string _capacityText = "—";
    [ObservableProperty] private string _deltaText = "—";

    [ObservableProperty] private IBrush _socBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _currentBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _powerBrush = MetricColors.Neutral;

    [ObservableProperty] private string _limitsText = "—";
    [ObservableProperty] private string _mgmtText = "—";
    [ObservableProperty] private bool _chargeEnable;
    [ObservableProperty] private bool _dischargeEnable;

    public BmsViewModel(ConnectionService conn)
    {
        _conn = conn;
        _conn.StateChanged += _ => Post(() =>
        {
            OnPropertyChanged(nameof(CanPoll));
            OnPropertyChanged(nameof(ProtocolHint));
        });
    }

    public bool CanPoll => _conn.IsConnected && _conn.Mode == LinkMode.Protocol && _conn.Protocol is not null;
    public bool ProtocolHint => !(_conn.IsConnected && _conn.Mode == LinkMode.Protocol);

    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (!CanPoll)
        {
            Notify?.Invoke(new(NotifyLevel.Warning, "RS485 mode required",
                "Connect with the Protocol (RS485) link mode to read BMS data."));
            return;
        }
        if (IsPolling) { _cts?.Cancel(); IsPolling = false; return; }

        IsPolling = true;
        _cts = new CancellationTokenSource();
        await ReadOnceAsync(_cts.Token).ConfigureAwait(true);   // limits/mgmt once
        _ = Task.Run(() => LoopAsync(_cts.Token));
        Notify?.Invoke(new(NotifyLevel.Success, "BMS polling", $"Every {SelectedInterval}s"));
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await PollAnalogAsync(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { Post(() => Status = ex.Message); }
            try { await Task.Delay(Math.Max(1, SelectedInterval) * 1000, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ReadOnceAsync(CancellationToken ct)
    {
        var client = _conn.Protocol!;
        try
        {
            var p = await client.GetSystemParametersAsync(ct).ConfigureAwait(true);
            var m = await client.GetManagementAsync(ct).ConfigureAwait(true);
            var c = CultureInfo.InvariantCulture;
            LimitsText =
                $"Cell {p.CellLowVoltageLimit:F2}–{p.CellHighVoltageLimit:F2} V  •  " +
                $"Module {p.ModuleLowVoltageLimit:F1}–{p.ModuleHighVoltageLimit:F1} V  •  " +
                $"Charge ≤ {p.ChargeCurrentLimit:F0} A  •  Discharge ≤ {p.DischargeCurrentLimit:F0} A  •  " +
                $"Temp {p.ChargeLowTemperatureLimit:F0}…{p.ChargeHighTemperatureLimit:F0} °C";
            ChargeEnable = m.ChargeEnable;
            DischargeEnable = m.DischargeEnable;
            MgmtText =
                $"Charge V {m.ChargeVoltageLimit:F2}  •  Discharge V {m.DischargeVoltageLimit:F2}  •  " +
                $"Charge I {m.ChargeCurrentLimit:F0} A  •  Discharge I {m.DischargeCurrentLimit:F0} A" +
                (m.ShouldCharge ? "  •  charge requested" : "");
        }
        catch (Exception ex) { Status = $"Limits/mgmt: {ex.Message}"; }
    }

    private async Task PollAnalogAsync(CancellationToken ct)
    {
        var snap = await _conn.Protocol!.GetAnalogAsync(ct).ConfigureAwait(false);
        Post(() => Show(snap));
    }

    private void Show(AnalogSnapshot snap)
    {
        var c = CultureInfo.InvariantCulture;
        var m = snap.Modules.FirstOrDefault();
        double socPct = snap.StateOfCharge * 100;
        SocText = $"{socPct:F0} %";
        VoltageText = $"{snap.Voltage.ToString("F2", c)} V";
        CurrentText = $"{snap.Current.ToString("F1", c)} A";
        PowerText = $"{snap.TotalPower.ToString("F0", c)} W";
        SocBrush = MetricColors.Soc(socPct);
        CurrentBrush = MetricColors.Flow(snap.Current);
        PowerBrush = MetricColors.Flow(snap.TotalPower);

        History.Add(new BmsSample(DateTime.Now, socPct, snap.Voltage, snap.Current, snap.TotalPower, m?.CellDeltaMv ?? 0));
        while (History.Count > MaxHistory) History.RemoveAt(0);
        UpdateChart();
        CyclesText = m?.CycleNumber.ToString() ?? "—";
        CapacityText = m is null ? "—" : $"{m.RemainingCapacity:F1} / {m.TotalCapacity:F0} Ah";
        DeltaText = m is null ? "—" : $"{m.CellDeltaMv:F0} mV";

        Cells.Clear();
        if (m is null) return;
        for (int i = 0; i < m.CellVoltages.Length; i++)
        {
            double v = m.CellVoltages[i];
            bool isMin = Math.Abs(v - m.CellMin) < 1e-6;
            bool isMax = Math.Abs(v - m.CellMax) < 1e-6;
            string temp = i < m.Temperatures.Length ? m.Temperatures[i].ToString("F1", c) + " °C" : "—";
            Cells.Add(new CellRow(i, v.ToString("F3", c) + " V", temp, "—", isMax ? "max" : isMin ? "min" : "", "Normal"));
        }
    }

    partial void OnSelectedMetricChanged(string value) => UpdateChart();

    private ChartSeries Metric(string m) => m switch
    {
        "Voltage" => new([.. History.Select(x => x.Voltage)], BlueBrush, "Voltage", " V"),
        "Current" => new([.. History.Select(x => x.Current)], CyanBrush, "Current", " A"),
        "Power" => new([.. History.Select(x => x.Power)], VioletBrush, "Power", " W"),
        "Cell Δ" => new([.. History.Select(x => x.CellDelta)], PinkBrush, "Cell Δ", " mV"),
        _ => new([.. History.Select(x => x.Soc)], GreenBrush, "SOC", " %")
    };

    private void UpdateChart()
    {
        ChartData = SelectedMetric switch
        {
            "All" => [Metric("SOC"), Metric("Voltage"), Metric("Current"), Metric("Power"), Metric("Cell Δ")],
            _ => [Metric(SelectedMetric)]
        };
        ChartTimes = [.. History.Select(x => x.Time)];
    }
}

/// <summary>One BMS time-series sample (RS485) for the trend chart/table.</summary>
public sealed record BmsSample(DateTime Time, double Soc, double Voltage, double Current, double Power, double CellDelta);
