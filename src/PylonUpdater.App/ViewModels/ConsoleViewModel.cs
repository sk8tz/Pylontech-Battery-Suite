using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PylonUpdater.Core.Services;

namespace PylonUpdater.App.ViewModels;

/// <summary>Live terminal + command passthrough over the shared connection (the old web "/req").</summary>
public sealed partial class ConsoleViewModel : ObservableObject
{
    private readonly ConnectionService _conn;
    private readonly StringBuilder _terminal = new();

    public Action<Action> Post { get; set; } = a => a();
    public Strings L { get; } = Strings.Instance;

    [ObservableProperty] private string _command = "pwr";

    public ConsoleViewModel(ConnectionService conn)
    {
        _conn = conn;
        _conn.Terminal += t => Post(() => AppendTerminal(t));
        _conn.StateChanged += _ => Post(() => OnPropertyChanged(nameof(CanSend)));
    }

    public bool CanSend => _conn.IsConnected;
    public string TerminalText => _terminal.ToString();

    [RelayCommand]
    private async Task SendAsync()
    {
        if (!_conn.IsConnected || string.IsNullOrWhiteSpace(Command)) return;
        try { await _conn.SendCommandAsync(Command).ConfigureAwait(true); }
        catch (Exception ex) { AppendTerminal($"\r\n[error] {ex.Message}\r\n"); }
    }

    /// <summary>One-tap diagnostic commands (the command set used across the HA/ESPHome/ioBroker tools).</summary>
    public string[] QuickCommands { get; } = ["pwr", "bat 1", "soh", "stat", "info", "log", "time", "pwrsys", "help"];

    /// <summary>IntelliSense suggestions for the command box — the known Pylontech console verbs + common args.</summary>
    public string[] CommandSuggestions { get; } =
    [
        "help", "pwr", "pwrsys", "soh", "stat", "info", "unit", "sysinfo", "time", "log", "bsserr",
        "bat 1", "bat 2", "bat 3", "bat 4", "bat 5", "bat 6", "bat 7", "bat 8",
        "soh 1", "soh 2", "soh 3", "soh 4",
        "stat 1", "stat 2", "stat 3", "stat 4",
        "info 1", "info 2", "info 3", "info 4",
        "pwr 1", "pwr 2", "pwr 3", "pwr 4"
    ];

    [RelayCommand]
    private async Task QuickAsync(string? cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return;
        Command = cmd;
        await SendAsync();
    }

    [RelayCommand]
    private void Clear()
    {
        _terminal.Clear();
        OnPropertyChanged(nameof(TerminalText));
    }

    private void AppendTerminal(string text)
    {
        _terminal.Append(text);
        if (_terminal.Length > 200_000) _terminal.Remove(0, 100_000);
        OnPropertyChanged(nameof(TerminalText));
    }
}
