using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PylonUpdater.App;

/// <summary>Semantic colours for live values (thread-safe immutable brushes).</summary>
public static class MetricColors
{
    public static readonly IBrush Green = New("#16A34A");
    public static readonly IBrush Amber = New("#D97706");
    public static readonly IBrush Red = New("#DC2626");
    public static readonly IBrush Blue = New("#2563EB");
    public static readonly IBrush Neutral = New("#6B7280");

    private static IBrush New(string hex) => new ImmutableSolidColorBrush(Color.Parse(hex));

    /// <summary>SOC: green ≥ 50 %, amber 20–49 %, red &lt; 20 %.</summary>
    public static IBrush Soc(double percent) => percent >= 50 ? Green : percent >= 20 ? Amber : Red;

    /// <summary>Charge/discharge flow: green charging (positive), red discharging (negative), neutral idle.</summary>
    public static IBrush Flow(double value) => value > 0.5 ? Green : value < -0.5 ? Red : Neutral;

    public static IBrush State(string baseState) => baseState switch
    {
        "Charge" => Green,
        "Dischg" => Amber,
        "Idle" => Neutral,
        "Balance" => Blue,
        _ => Red // Alarm!
    };

    public static IBrush Health(bool normal) => normal ? Green : Red;
}
