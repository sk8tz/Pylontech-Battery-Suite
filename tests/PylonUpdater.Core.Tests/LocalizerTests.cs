using PylonUpdater.Core.Localization;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class LocalizerTests
{
    [Fact]
    public void SwitchingLanguage_ReturnsTranslatedStrings()
    {
        var loc = Localizer.Instance;
        loc.Current = "en";
        Assert.Equal("Monitor", loc.Get("nav_monitor"));
        Assert.Equal("State of charge", loc.Get("tile_soc"));

        loc.Current = "zh";
        Assert.Equal("监控", loc.Get("nav_monitor"));
        Assert.Equal("荷电状态", loc.Get("tile_soc"));

        loc.Current = "en"; // restore
    }

    [Fact]
    public void UnknownKey_FallsBackToKey()
    {
        Assert.Equal("totally_unknown_key", Localizer.Instance.Get("totally_unknown_key"));
    }
}
