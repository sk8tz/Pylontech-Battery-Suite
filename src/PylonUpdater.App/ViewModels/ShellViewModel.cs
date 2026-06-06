using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.Core.Localization;
using PylonUpdater.Core.Services;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.App.ViewModels;

/// <summary>
/// Application shell: owns the one shared <see cref="ConnectionService"/> and its connection bar,
/// the simple left navbar, the top menu, and routes toast/growl notifications. Every page works
/// off the same connection — connectivity lives here and nowhere else.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ISerialTransportFactory _factory;
    private readonly Localizer _loc = Localizer.Instance;

    public Strings L { get; } = Strings.Instance;

    public ConnectionService Connection { get; }

    public UpdateViewModel Update { get; }
    public MonitorViewModel Monitor { get; }
    public CellsViewModel Cells { get; }
    public ConsoleViewModel Console { get; }
    public BmsViewModel Bms { get; }

    public ObservableCollection<string> Ports { get; } = [];
    public int[] BaudRates { get; } = [1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200];
    public LinkMode[] Modes { get; } = [LinkMode.Console, LinkMode.Protocol];
    public string[] LanguageOptions { get; } = ["en", "zh"];

    [ObservableProperty] private string? _selectedPort;
    [ObservableProperty] private int _selectedBaud = 115200;
    [ObservableProperty] private LinkMode _selectedMode = LinkMode.Console;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _connectionStatus = "Disconnected";
    [ObservableProperty] private string _selectedLanguage = "en";
    [ObservableProperty] private object _currentPage;
    [ObservableProperty] private int _selectedNavIndex;
    [ObservableProperty] private bool _navExpanded = true;

    public double NavWidth => NavExpanded ? 208 : 56;
    partial void OnNavExpandedChanged(bool value) => OnPropertyChanged(nameof(NavWidth));

    [RelayCommand]
    private void ToggleNav() => NavExpanded = !NavExpanded;

    /// <summary>Raised when a page (or the shell) wants a toast/growl shown.</summary>
    public event Action<Notification>? NotifyRequested;

    public ShellViewModel()
    {
        _factory = AppServices.TransportFactory;
        Connection = new ConnectionService(AppServices.Config);
        SelectedBaud = AppServices.Config.Update.BaudRate;

        void Notify(Notification n) => NotifyRequested?.Invoke(n);

        Update = new UpdateViewModel(Connection) { Notify = Notify };
        Monitor = new MonitorViewModel(Connection) { Notify = Notify };
        Cells = new CellsViewModel(Connection) { Notify = Notify };
        Console = new ConsoleViewModel(Connection);
        Bms = new BmsViewModel(Connection) { Notify = Notify };
        _currentPage = Update;

        Connection.StateChanged += _ => Post(() =>
        {
            IsConnected = Connection.IsConnected;
            ConnectionStatus = Connection.State.ToString();
        });

        RefreshPorts();
        if (!_factory.IsFlashingSupported)
            ConnectionStatus = "Monitor only (no serial on this platform)";
    }

    /// <summary>UI-thread marshaller (set by the view).</summary>
    public Action<Action> Post { get; set; } = a => a();

    public bool IsSupported => _factory.IsFlashingSupported;

    public string TitleText => _loc["app_title"];

    partial void OnSelectedNavIndexChanged(int value) =>
        CurrentPage = value switch
        {
            1 => Monitor,
            2 => Cells,
            3 => Console,
            4 => Bms,
            _ => Update
        };

    partial void OnSelectedLanguageChanged(string value)
    {
        _loc.Current = value;
        Strings.Instance.Refresh();   // refreshes every {Binding L.*} across all pages
        OnPropertyChanged(string.Empty);
        Update.RefreshLocalization();
    }

    [RelayCommand]
    private void RefreshPorts()
    {
        Ports.Clear();
        foreach (var p in _factory.GetPortNames()) Ports.Add(p);
        SelectedPort ??= Ports.FirstOrDefault();
    }

    [RelayCommand]
    private async Task ToggleConnectAsync()
    {
        if (!IsSupported)
        {
            NotifyRequested?.Invoke(new(NotifyLevel.Warning, "Unsupported", _loc["monitor_only"]));
            return;
        }
        if (IsConnected) { await Connection.DisconnectAsync(); return; }
        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            NotifyRequested?.Invoke(new(NotifyLevel.Warning, "No port", "Select a serial port first."));
            return;
        }

        try
        {
            IsBusy = true;
            var transport = _factory.Create(SelectedPort!);
            bool ok = await Connection.ConnectAsync(transport, SelectedBaud, immediate: false, resumeLast: false, SelectedMode);
            NotifyRequested?.Invoke(ok
                ? new(NotifyLevel.Success, "Connected", $"{SelectedPort} @ {SelectedBaud} baud")
                : new(NotifyLevel.Danger, "Connection failed", "Could not reach the console."));
        }
        catch (Exception ex)
        {
            NotifyRequested?.Invoke(new(NotifyLevel.Danger, "Connection error", ex.Message));
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        var app = global::Avalonia.Application.Current;
        if (app is null) return;
        app.RequestedThemeVariant =
            app.ActualThemeVariant == global::Avalonia.Styling.ThemeVariant.Dark
                ? global::Avalonia.Styling.ThemeVariant.Light
                : global::Avalonia.Styling.ThemeVariant.Dark;
    }

    [RelayCommand]
    private void OpenLogs()
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PylonUpdater", "logs");
            Directory.CreateDirectory(dir);
            if (OperatingSystem.IsWindows())
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true });
            else
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open", $"\"{dir}\"") { UseShellExecute = true });
            NotifyRequested?.Invoke(new(NotifyLevel.Info, "Logs", dir));
        }
        catch (Exception ex) { NotifyRequested?.Invoke(new(NotifyLevel.Warning, "Logs", ex.Message)); }
    }

    [RelayCommand]
    private void About() =>
        NotifyRequested?.Invoke(new(NotifyLevel.Info, "Pylontech Battery Suite",
            "Firmware updater + battery monitor • .NET 10 • Avalonia + Huskui"));

    [RelayCommand]
    private void Exit() =>
        (global::Avalonia.Application.Current?.ApplicationLifetime
            as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
}
