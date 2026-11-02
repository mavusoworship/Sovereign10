namespace Sovereign10.Domain.Users;

public enum ThemeMode
{
    System,
    Light,
    Dark
}

public enum ReplaySpeed
{
    Normal,
    Fast
}

public sealed record PlayerSettings
{
    public const int MaxVolume = 100;

    public static readonly PlayerSettings Default = new();

    public ThemeMode Theme { get; init; } = ThemeMode.Light;
    public bool Music { get; init; } = true;
    public int MusicVolume { get; init; } = 35;
    public bool Sound { get; init; } = true;
    public bool Haptics { get; init; } = true;
    public ReplaySpeed Replay { get; init; } = ReplaySpeed.Normal;
    public bool Commentary { get; init; } = true;

    public PlayerSettings Normalized() => this with
    {
        Theme = Enum.IsDefined(Theme) ? Theme : ThemeMode.Light,
        Replay = Enum.IsDefined(Replay) ? Replay : ReplaySpeed.Normal,
        MusicVolume = Math.Clamp(MusicVolume, 0, MaxVolume)
    };
}
