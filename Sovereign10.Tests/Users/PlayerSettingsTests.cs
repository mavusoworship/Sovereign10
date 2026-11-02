using Sovereign10.Domain.Users;
using Xunit;

namespace Sovereign10.Tests.Users;

public class PlayerSettingsTests
{
    [Fact]
    public void Defaults_match_a_fresh_player()
    {
        var d = PlayerSettings.Default;

        Assert.Equal(ThemeMode.Light, d.Theme);
        Assert.True(d.Music);
        Assert.True(d.Sound);
        Assert.True(d.Haptics);
        Assert.True(d.Commentary);
        Assert.Equal(ReplaySpeed.Normal, d.Replay);
        Assert.InRange(d.MusicVolume, 0, PlayerSettings.MaxVolume);
    }

    [Theory]
    [InlineData(-50, 0)]
    [InlineData(0, 0)]
    [InlineData(70, 70)]
    [InlineData(500, 100)]
    public void Volume_is_kept_between_0_and_100(int volume, int expected)
    {
        var settings = (PlayerSettings.Default with { MusicVolume = volume }).Normalized();

        Assert.Equal(expected, settings.MusicVolume);
    }

    [Fact]
    public void Unknown_theme_or_speed_falls_back_to_the_default()
    {
        var settings = (PlayerSettings.Default with { Theme = (ThemeMode)42, Replay = (ReplaySpeed)7 }).Normalized();

        Assert.Equal(ThemeMode.Light, settings.Theme);
        Assert.Equal(ReplaySpeed.Normal, settings.Replay);
    }

    [Fact]
    public void Changing_one_setting_keeps_the_others()
    {
        var settings = PlayerSettings.Default with { Theme = ThemeMode.Dark, Music = false };

        Assert.Equal(ThemeMode.Dark, settings.Theme);
        Assert.False(settings.Music);
        Assert.True(settings.Sound);
        Assert.Equal(PlayerSettings.Default.MusicVolume, settings.MusicVolume);
    }
}
