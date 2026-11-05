using Microsoft.JSInterop;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Shared.Services;

public sealed class GameEffects : IAsyncDisposable
{
    private const string ModulePath = "./_content/Sovereign10.Shared/js/effects.js?v=3";

    private readonly IJSRuntime _js;
    private readonly IAccountClient _account;
    private IJSObjectReference? _module;
    private Task? _init;

    public GameEffects(IJSRuntime js, IAccountClient account)
    {
        _js = js;
        _account = account;
    }

    public event Action? Changed;

    public PlayerSettings Settings { get; private set; } = PlayerSettings.Default;
    public bool IsSignedIn { get; private set; }
    public bool SoundOn => Settings.Sound;
    public bool HapticsOn => Settings.Haptics;
    public bool MusicOn => Settings.Music;

    public Task InitAsync() => _init ??= InitCoreAsync();

    private async Task InitCoreAsync()
    {
        try
        {
            _module = await _js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            var local = await _module.InvokeAsync<BrowserSettings?>("init");
            if (local is not null) Settings = local.ToSettings();
        }
        catch (Exception ex) when (IsHarmless(ex))
        {
            _module = null;
        }

        var saved = await _account.GetSettingsAsync();
        if (saved is not null)
        {
            IsSignedIn = true;
            Settings = saved;
            await PushAsync();
        }

        Changed?.Invoke();
    }

    public async Task UpdateAsync(Func<PlayerSettings, PlayerSettings> change)
    {
        Settings = change(Settings).Normalized();
        await PushAsync();
        Changed?.Invoke();

        if (IsSignedIn) await _account.SaveSettingsAsync(Settings);
    }

    public Task SetSoundAsync(bool on) => UpdateAsync(s => s with { Sound = on });

    public Task SetHapticsAsync(bool on) => UpdateAsync(s => s with { Haptics = on });

    public Task SetMusicAsync(bool on) => UpdateAsync(s => s with { Music = on });

    public Task SetMusicMoodAsync(string mood) => CallAsync("setMood", mood);

    public Task PlayAsync(string sound) => CallAsync("play", sound);

    public Task VibrateAsync(params int[] pattern) => CallAsync("vibrate", pattern);

    public async Task<string> ShareAsync(string url, string title)
    {
        if (_module is null) return "failed";

        try
        {
            return await _module.InvokeAsync<string>("share", url, title);
        }
        catch (Exception ex) when (IsHarmless(ex))
        {
            return "failed";
        }
    }

    private Task PushAsync() => CallAsync("apply", new
    {
        theme = Settings.Theme.ToString(),
        music = Settings.Music,
        musicVolume = Settings.MusicVolume,
        sound = Settings.Sound,
        haptics = Settings.Haptics,
        replay = Settings.Replay.ToString(),
        commentary = Settings.Commentary
    });

    private async Task CallAsync(string function, object argument)
    {
        if (_module is null) return;

        try
        {
            await _module.InvokeVoidAsync(function, argument);
        }
        catch (Exception ex) when (IsHarmless(ex))
        {
        }
    }

    private static bool IsHarmless(Exception ex) =>
        ex is JSException or JSDisconnectedException or TaskCanceledException
            or ObjectDisposedException or InvalidOperationException;

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;

        try
        {
            await _module.DisposeAsync();
        }
        catch (Exception ex) when (IsHarmless(ex))
        {
        }
    }
}

internal sealed record BrowserSettings(
    string? Theme, bool? Music, int? MusicVolume, bool? Sound, bool? Haptics, string? Replay, bool? Commentary)
{
    public PlayerSettings ToSettings()
    {
        var d = PlayerSettings.Default;
        return new PlayerSettings
        {
            Theme = Enum.TryParse<ThemeMode>(Theme, true, out var theme) ? theme : d.Theme,
            Music = Music ?? d.Music,
            MusicVolume = MusicVolume ?? d.MusicVolume,
            Sound = Sound ?? d.Sound,
            Haptics = Haptics ?? d.Haptics,
            Replay = Enum.TryParse<ReplaySpeed>(Replay, true, out var replay) ? replay : d.Replay,
            Commentary = Commentary ?? d.Commentary
        }.Normalized();
    }
}
