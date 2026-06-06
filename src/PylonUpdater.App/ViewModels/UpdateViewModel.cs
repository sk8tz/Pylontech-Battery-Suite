using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.Core.Devices;
using PylonUpdater.Core.Localization;
using PylonUpdater.Core.Logging;
using PylonUpdater.Core.Services;

namespace PylonUpdater.App.ViewModels;

/// <summary>Firmware-update page. Uses the shared connection; never opens its own port.</summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private readonly ConnectionService _conn;
    private readonly FirmwareUpdater _updater;
    private readonly Localizer _loc = Localizer.Instance;
    private readonly SessionLogger _logger = new();
    private readonly StringBuilder _log = new();

    public Action<Action> Post { get; set; } = a => a();
    public Action<Notification>? Notify { get; set; }
    public Func<Task<string?>>? PickFirmwareFileAsync { get; set; }
    public Strings L { get; } = Strings.Instance;

    public ObservableCollection<DeviceField> DeviceFields { get; } = [];

    [ObservableProperty] private string _binPath = "";
    [ObservableProperty] private bool _clearEeprom;
    [ObservableProperty] private bool _resumeLastUpdate;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private int _progressValue;
    [ObservableProperty] private string _progressText = "0%";
    [ObservableProperty] private string _checkText = "—";

    public UpdateViewModel(ConnectionService conn)
    {
        _conn = conn;
        _updater = new FirmwareUpdater(conn);
        _updater.Log += m => Post(() => AppendLog(m));
        _updater.Progress += p => Post(() => { ProgressValue = p; ProgressText = $"{p}%"; });
        _updater.StepChanged += s => Post(() => AppendLog($"• {s}"));
        _conn.DeviceUpdated += d => Post(() => ShowDevice(d));
        _conn.StateChanged += _ => Post(() => OnPropertyChanged(nameof(CanProgram)));
    }

    public bool CanProgram => _conn.IsConnected && !IsBusy && !string.IsNullOrWhiteSpace(BinPath);
    public string LogText => _log.ToString();

    // localized labels
    public string FirmwareHeader => _loc["firmware_file"];
    public string BrowseText => _loc["browse"];
    public string UpdateHeader => _loc["update_info"];
    public string ClearEepromText => _loc["clear_eeprom"];
    public string ResumeText => _loc["cancel_last_update"];
    public string LogHeader => _loc["log"];
    public string DeviceInfoHeader => _loc["device_info"];
    public string ProgramButtonText => _loc["program"];

    public void RefreshLocalization() => OnPropertyChanged(string.Empty);

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanProgram));
    partial void OnBinPathChanged(string value) => OnPropertyChanged(nameof(CanProgram));

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (PickFirmwareFileAsync is null) return;
        var path = await PickFirmwareFileAsync().ConfigureAwait(true);
        if (!string.IsNullOrEmpty(path)) BinPath = path;
    }

    [RelayCommand]
    private async Task ProgramAsync()
    {
        if (!CanProgram) return;
        var device = _conn.Device;
        var started = DateTimeOffset.Now;
        try
        {
            IsBusy = true;
            CheckText = "Sum Check";
            var result = ResumeLastUpdate
                ? await _updater.ResumeUpdateAsync(BinPath, ClearEeprom).ConfigureAwait(true)
                : await _updater.UpdateAsync(BinPath, ClearEeprom).ConfigureAwait(true);

            AppendLog((result.Success ? "OK: " : "FAIL: ") + result.Message);
            Notify?.Invoke(result.Success
                ? new(NotifyLevel.Success, "Update complete", result.Message)
                : new(NotifyLevel.Danger, "Update failed", result.Message));

            _logger.Append(new UpdateRecord
            {
                Timestamp = started,
                Port = _conn.Transport?.PortName ?? "",
                BaudRate = _conn.BaudRate,
                DeviceName = device?.DeviceName ?? "",
                Board = device?.Board ?? "",
                Barcode = device?.Barcode ?? "",
                SoftVersion = device?.SoftVersion ?? "",
                BinFile = System.IO.Path.GetFileName(BinPath),
                Success = result.Success,
                Message = result.Message,
                DurationSeconds = (DateTimeOffset.Now - started).TotalSeconds
            });
        }
        catch (Exception ex)
        {
            AppendLog($"Update error: {ex.Message}");
            Notify?.Invoke(new(NotifyLevel.Danger, "Update error", ex.Message));
        }
        finally { IsBusy = false; }
    }

    private void ShowDevice(DeviceInfo info)
    {
        DeviceFields.Clear();
        foreach (var f in _conn.Config.Connection.DeviceInfoFields.Where(f => f.Show))
            DeviceFields.Add(new DeviceField(f.Label ?? f.Key, info[f.Key] ?? ""));
    }

    private void AppendLog(string message)
    {
        _log.Append($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        OnPropertyChanged(nameof(LogText));
    }
}
