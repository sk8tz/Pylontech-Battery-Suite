using System.Globalization;
using MQTTnet;
using MQTTnet.Protocol;

namespace PylonUpdater.Core.Monitoring;

/// <summary>MQTT connection settings (defaults mirror the original sketch).</summary>
public sealed class MqttSettings
{
    public bool Enabled { get; set; }
    public string Server { get; set; } = "192.168.0.6";
    public int Port { get; set; } = 1883;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string TopicRoot { get; set; } = "home/grid_battery/";
    public int PushFrequencySeconds { get; set; } = 2;
    public string ClientId { get; set; } = "PylonUpdaterMonitor";
}

/// <summary>
/// Publishes stack data to MQTT, faithful to <c>pushBatteryDataToMqtt</c>:
/// soc, temp(°C), estPowerAC, battery_count, base_state, is_normal, plus an availability
/// last-will. Values are only published when they change beyond a threshold (or when forced).
/// </summary>
public sealed class MqttPublisher(MqttSettings settings) : IAsyncDisposable
{
    private IMqttClient? _client;
    private BatteryStack? _last;
    private int _callCount;

    public bool IsConnected => _client?.IsConnected ?? false;
    public event Action<string>? Log;

    private string Topic(string leaf) => settings.TopicRoot + leaf;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        _client = new MqttClientFactory().CreateMqttClient();

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Server, settings.Port)
            .WithClientId(settings.ClientId)
            .WithWillTopic(Topic("availability"))
            .WithWillPayload("offline")
            .WithWillRetain(true)
            .WithWillQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce);

        if (!string.IsNullOrEmpty(settings.User))
            builder = builder.WithCredentials(settings.User, settings.Password);

        await _client.ConnectAsync(builder.Build(), ct).ConfigureAwait(false);
        await _client.PublishStringAsync(Topic("availability"), "online", retain: true, cancellationToken: ct)
            .ConfigureAwait(false);
        Log?.Invoke($"MQTT connected to {settings.Server}:{settings.Port}");
    }

    /// <summary>Publishes the stack; sends everything every 20th call (the original's force cadence).</summary>
    public async Task PublishAsync(BatteryStack stack, CancellationToken ct = default)
    {
        if (_client is null || !_client.IsConnected) return;

        bool force = _callCount % 20 == 0;
        var last = _last;

        await PublishFloat("soc", stack.Soc, last?.Soc ?? 0, 0, force, ct).ConfigureAwait(false);
        await PublishFloat("temp", stack.Temp / 1000.0, (last?.Temp ?? 0) / 1000.0, 0, force, ct).ConfigureAwait(false);
        await PublishInt("estPowerAC", stack.EstPowerAc, last?.EstPowerAc ?? 0, 10, force, ct).ConfigureAwait(false);
        await PublishInt("battery_count", stack.BatteryCount, last?.BatteryCount ?? 0, 0, force, ct).ConfigureAwait(false);
        await PublishString("base_state", stack.BaseState, last?.BaseState ?? "", force, ct).ConfigureAwait(false);
        await PublishInt("is_normal", stack.IsNormal ? 1 : 0, (last?.IsNormal ?? false) ? 1 : 0, 0, force, ct).ConfigureAwait(false);

        _callCount++;
        _last = stack;
    }

    private Task PublishFloat(string leaf, double value, double old, double minDiff, bool force, CancellationToken ct)
        => (force || Math.Abs(value - old) > minDiff)
            ? Publish(leaf, value.ToString("F2", CultureInfo.InvariantCulture), ct)
            : Task.CompletedTask;

    private Task PublishInt(string leaf, long value, long old, long minDiff, bool force, CancellationToken ct)
        => (force || Math.Abs(value - old) > minDiff)
            ? Publish(leaf, value.ToString(CultureInfo.InvariantCulture), ct)
            : Task.CompletedTask;

    private Task PublishString(string leaf, string value, string old, bool force, CancellationToken ct)
        => (force || value != old) ? Publish(leaf, value, ct) : Task.CompletedTask;

    private async Task Publish(string leaf, string payload, CancellationToken ct)
    {
        if (_client is null) return;
        await _client.PublishStringAsync(Topic(leaf), payload, cancellationToken: ct).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            try
            {
                if (_client.IsConnected)
                    await _client.PublishStringAsync(Topic("availability"), "offline", retain: true).ConfigureAwait(false);
                await _client.DisconnectAsync().ConfigureAwait(false);
            }
            catch { /* ignore */ }
            _client.Dispose();
            _client = null;
        }
    }
}
