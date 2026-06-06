using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.Core.Monitoring;
using PylonUpdater.Core.Services;

namespace PylonUpdater.App.ViewModels;

/// <summary>Per-cell view (the <c>bat N</c> command): cell voltages/temps and pack balance.</summary>
public sealed partial class CellsViewModel : ObservableObject
{
    private readonly ConnectionService _conn;
    private readonly BatteryMonitor _monitor;

    public Action<Action> Post { get; set; } = a => a();
    public Action<Notification>? Notify { get; set; }
    public Strings L { get; } = Strings.Instance;

    public ObservableCollection<CellRow> Cells { get; } = [];
    public int[] PackOptions { get; } = [1, 2, 3, 4, 5, 6, 7, 8];

    [ObservableProperty] private int _selectedPack = 1;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _summary = "—";
    [ObservableProperty] private string _deltaText = "—";
    [ObservableProperty] private string _sohText = "—";
    [ObservableProperty] private string _cyclesText = "—";
    [ObservableProperty] private bool _hasData;

    public CellsViewModel(ConnectionService conn)
    {
        _conn = conn;
        _monitor = new BatteryMonitor(conn);
        _conn.StateChanged += _ => Post(() => OnPropertyChanged(nameof(CanFetch)));
    }

    public bool CanFetch => _conn.IsConnected && !IsBusy;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanFetch));

    [RelayCommand]
    private async Task FetchAsync()
    {
        if (!_conn.IsConnected)
        {
            Notify?.Invoke(new(NotifyLevel.Warning, "Not connected", "Connect to the battery first."));
            return;
        }
        try
        {
            IsBusy = true;
            var pack = await _monitor.FetchCellsAsync(SelectedPack).ConfigureAwait(true);
            if (pack is null || pack.Cells.Count == 0)
            {
                Notify?.Invoke(new(NotifyLevel.Warning, "No cell data", $"Pack {SelectedPack} returned no cells."));
                HasData = false;
                return;
            }

            var c = CultureInfo.InvariantCulture;
            Cells.Clear();
            foreach (var cell in pack.Cells)
            {
                bool isMin = cell.Voltage == pack.MinVoltage;
                bool isMax = cell.Voltage == pack.MaxVoltage;
                Cells.Add(new CellRow(
                    cell.Index,
                    cell.VoltageV.ToString("F3", c) + " V",
                    cell.TemperatureC.ToString("F1", c) + " °C",
                    cell.Capacity >= 0 ? $"{cell.Capacity / 1000.0:F1} Ah" : "—",
                    isMax ? "max" : isMin ? "min" : "",
                    cell.IsNormal ? "Normal" : "Alarm"));
            }
            HasData = true;
            DeltaText = $"{pack.VoltageDeltaMv} mV";
            Summary = $"Pack {SelectedPack}: {pack.Cells.Count} cells, " +
                      $"min {pack.MinVoltage / 1000.0:F3} V, max {pack.MaxVoltage / 1000.0:F3} V";

            // Enhance with State-of-Health (soh command → per-cell status + counter).
            var health = await _monitor.FetchHealthAsync().ConfigureAwait(true);
            if (health.Count > 0)
            {
                int abnormal = health.Count(h => !h.IsNormal);
                int maxCount = health.Max(h => h.SohCount);
                SohText = abnormal == 0 ? $"Healthy ({health.Count})" : $"{abnormal} abnormal";
                CyclesText = maxCount > 0 ? $"SOH cnt {maxCount}" : "SOH 0";
            }
            else { SohText = "—"; CyclesText = "—"; }

            if (pack.VoltageDeltaMv > 50)
                Notify?.Invoke(new(NotifyLevel.Warning, "Cell imbalance", $"Delta {pack.VoltageDeltaMv} mV on pack {SelectedPack}"));
        }
        catch (Exception ex)
        {
            Notify?.Invoke(new(NotifyLevel.Danger, "Cell read error", ex.Message));
        }
        finally { IsBusy = false; }
    }
}

public sealed record CellRow(int Index, string Voltage, string Temperature, string Capacity, string Marker, string Health);
