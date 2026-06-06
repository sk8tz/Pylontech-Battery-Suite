using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.App.Controls;
using PylonUpdater.Core.Logging;
using PylonUpdater.Core.Monitoring;
using PylonUpdater.Core.Services;

namespace PylonUpdater.App.ViewModels;

/// <summary>Battery monitoring dashboard (polls <c>pwr</c> over the shared connection).</summary>
public sealed partial class MonitorViewModel : ObservableObject
{
    private readonly ConnectionService _conn;
    private readonly BatteryMonitor _monitor;
    private MqttPublisher? _mqtt;
    private MonitorCsvLogger? _csv;
    private CancellationTokenSource? _cts;

    public Action<Action> Post { get; set; } = a => a();
    public Action<Notification>? Notify { get; set; }
    public Strings L { get; } = Strings.Instance;

    public ObservableCollection<PackRow> Packs { get; } = [];
    public ObservableCollection<MonitorSample> History { get; } = [];
    public int[] Intervals { get; } = [1, 2, 5, 10, 30, 60];
    public string[] ChartMetrics { get; } = ["SOC", "Power", "Current", "Voltage", "Temperature", "Power + Current", "All"];

    [ObservableProperty] private bool _showChart = true;
    [ObservableProperty] private string _selectedMetric = "SOC";
    [ObservableProperty] private IReadOnlyList<ChartSeries> _chartData = [];
    [ObservableProperty] private IReadOnlyList<DateTime> _chartTimes = [];

    private const int MaxHistory = 180;

    [ObservableProperty] private int _selectedInterval = 2;
    [ObservableProperty] private bool _isMonitoring;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _jsonOutput = "";

    [ObservableProperty] private string _socText = "—";
    [ObservableProperty] private string _stateText = "—";
    [ObservableProperty] private string _powerText = "—";
    [ObservableProperty] private string _currentText = "—";
    [ObservableProperty] private string _voltageText = "—";
    [ObservableProperty] private string _tempText = "—";
    [ObservableProperty] private string _countText = "—";
    [ObservableProperty] private string _healthText = "—";
    [ObservableProperty] private bool _isHealthy = true;

    // semantic value colours (mobile dashboard)
    [ObservableProperty] private IBrush _socBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _stateBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _powerBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _currentBrush = MetricColors.Neutral;
    [ObservableProperty] private IBrush _healthBrush = MetricColors.Neutral;

    [ObservableProperty] private bool _csvLogging;
    [ObservableProperty] private string _csvStatus = "";

    [ObservableProperty] private bool _mqttEnabled;
    [ObservableProperty] private string _mqttServer = "192.168.0.6";
    [ObservableProperty] private int _mqttPort = 1883;
    [ObservableProperty] private string _mqttTopicRoot = "home/grid_battery/";
    [ObservableProperty] private string _mqttStatus = "";

    public MonitorViewModel(ConnectionService conn)
    {
        _conn = conn;
        _monitor = new BatteryMonitor(conn);
        _monitor.StackUpdated += s => Post(() => OnStack(s));
        _monitor.Error += m => Post(() => StatusText = m);
        _conn.StateChanged += _ => Post(() => OnPropertyChanged(nameof(CanMonitor)));
    }

    public bool CanMonitor => _conn.IsConnected;

    [RelayCommand]
    private async Task ToggleMonitoringAsync()
    {
        if (!_conn.IsConnected)
        {
            Notify?.Invoke(new(NotifyLevel.Warning, "Not connected", "Connect to the battery first."));
            return;
        }
        if (IsMonitoring)
        {
            _monitor.Stop();
            IsMonitoring = false;
            await DisposeMqttAsync();
            _csv = null;
            Notify?.Invoke(new(NotifyLevel.Info, "Monitoring stopped", ""));
            return;
        }

        IsMonitoring = true;
        _cts = new CancellationTokenSource();
        if (CsvLogging) { _csv = new MonitorCsvLogger(); CsvStatus = $"Logging → {_csv.Path}"; }
        if (MqttEnabled) await StartMqttAsync();
        Notify?.Invoke(new(NotifyLevel.Success, "Monitoring started", $"Every {SelectedInterval}s"));
        _ = Task.Run(() => _monitor.StartAsync(SelectedInterval, _cts.Token));
    }

    private async Task StartMqttAsync()
    {
        try
        {
            _mqtt = new MqttPublisher(new MqttSettings
            {
                Enabled = true, Server = MqttServer, Port = MqttPort,
                TopicRoot = MqttTopicRoot, PushFrequencySeconds = SelectedInterval
            });
            _mqtt.Log += m => Post(() => MqttStatus = m);
            await _mqtt.ConnectAsync(_cts?.Token ?? CancellationToken.None);
            MqttStatus = $"MQTT: connected to {MqttServer}:{MqttPort}";
        }
        catch (Exception ex)
        {
            MqttStatus = $"MQTT error: {ex.Message}";
            Notify?.Invoke(new(NotifyLevel.Danger, "MQTT error", ex.Message));
            await DisposeMqttAsync();
        }
    }

    private async Task DisposeMqttAsync()
    {
        if (_mqtt is not null) { await _mqtt.DisposeAsync(); _mqtt = null; }
    }

    partial void OnSelectedMetricChanged(string value) => UpdateChart();

    private static readonly IBrush VioletBrush = new ImmutableSolidColorBrush(Color.Parse("#7C3AED"));
    private static readonly IBrush CyanBrush = new ImmutableSolidColorBrush(Color.Parse("#0891B2"));
    private static readonly IBrush BlueBrush = new ImmutableSolidColorBrush(Color.Parse("#2563EB"));
    private static readonly IBrush OrangeBrush = new ImmutableSolidColorBrush(Color.Parse("#EA580C"));

    private ChartSeries Metric(string m) => m switch
    {
        "Power" => new([.. History.Select(x => x.Power)], VioletBrush, "Power", " W"),
        "Current" => new([.. History.Select(x => x.Current)], CyanBrush, "Current", " A"),
        "Voltage" => new([.. History.Select(x => x.Voltage)], BlueBrush, "Voltage", " V"),
        "Temperature" => new([.. History.Select(x => x.Temperature)], OrangeBrush, "Temp", " °C"),
        _ => new([.. History.Select(x => (double)x.Soc)], MetricColors.Green, "SOC", " %")
    };

    private void UpdateChart()
    {
        ChartData = SelectedMetric switch
        {
            "Power + Current" => [Metric("Power"), Metric("Current")],
            "All" => [Metric("SOC"), Metric("Power"), Metric("Current"), Metric("Voltage"), Metric("Temperature")],
            _ => [Metric(SelectedMetric)]
        };
        ChartTimes = [.. History.Select(x => x.Time)];
    }

    private void OnStack(BatteryStack s)
    {
        var c = CultureInfo.InvariantCulture;
        SocText = $"{s.Soc} %";
        StateText = s.BaseState;
        PowerText = $"{s.EstPowerAc} W AC / {s.PowerDC} W DC";
        CurrentText = $"{s.CurrentAmps.ToString("F2", c)} A";
        VoltageText = $"{s.AvgVoltageVolts.ToString("F2", c)} V";
        TempText = $"{s.TemperatureCelsius.ToString("F1", c)} °C";
        CountText = s.BatteryCount.ToString();
        IsHealthy = s.IsNormal;
        HealthText = s.IsNormal ? "Normal" : "Alarm!";
        JsonOutput = s.ToJson();

        SocBrush = MetricColors.Soc(s.Soc);
        StateBrush = MetricColors.State(s.BaseState);
        PowerBrush = MetricColors.Flow(s.PowerDC);
        CurrentBrush = MetricColors.Flow(s.CurrentAmps);
        HealthBrush = MetricColors.Health(s.IsNormal);

        Packs.Clear();
        foreach (var b in s.Batteries.Where(b => b.IsPresent))
            Packs.Add(new PackRow(b.Index, b.BaseState, $"{b.Soc}%",
                b.VoltageVolts.ToString("F2", c), b.CurrentAmps.ToString("F2", c),
                b.TemperatureCelsius.ToString("F1", c),
                $"{b.CellVoltLowV:F3}/{b.CellVoltHighV:F3}", b.IsNormal ? "Normal" : "Alarm"));

        History.Add(new MonitorSample(DateTime.Now, s.Soc, s.EstPowerAc, s.CurrentAmps, s.AvgVoltageVolts, s.TemperatureCelsius));
        while (History.Count > MaxHistory) History.RemoveAt(0);
        UpdateChart();

        _csv?.Append(s);
        if (_mqtt is not null) _ = _mqtt.PublishAsync(s, _cts?.Token ?? CancellationToken.None);

        if (!s.IsNormal)
            Notify?.Invoke(new(NotifyLevel.Warning, "Battery alarm", $"Stack state: {s.BaseState}"));
    }
}

public sealed record PackRow(int Index, string State, string Soc, string Voltage, string Current, string Temp, string CellVMinMax, string Health);

/// <summary>One time-series sample for the Monitor trend (table + chart).</summary>
public sealed record MonitorSample(DateTime Time, int Soc, double Power, double Current, double Voltage, double Temperature);
