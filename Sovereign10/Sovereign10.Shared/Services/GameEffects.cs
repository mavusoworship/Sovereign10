using Microsoft.JSInterop;

namespace Sovereign10.Shared.Services;

public sealed record EffectSettings(bool Sound, bool Haptics);

// C# side of effects.js. Every call is "best effort": if the browser blocks audio or
// vibration, or the connection drops, the game carries on silently.
public sealed class GameEffects : IAsyncDisposable
{
    private const string ModulePath = "./_content/Sovereign10.Shared/js/effects.js";

    private readonly IJSRuntime _js;
    private IJSObjectReference? _module;

    public bool SoundOn { get; private set; } = true;
    public bool HapticsOn { get; private set; } = true;

    public GameEffects(IJSRuntime js) => _js = js;

    // Call only after the page is interactive (e.g. OnAfterRenderAsync).
    public async Task InitAsync()
    {
        if (_module is not null) return;

        try
        {
            _module = await _js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            var settings = await _module.InvokeAsync<EffectSettings>("init");
            SoundOn = settings.Sound;
            HapticsOn = settings.Haptics;
        }
        catch (Exception ex) when (IsHarmless(ex))
        {
            _module = null;
        }
    }

    public Task PlayAsync(string sound) => CallAsync("play", sound);

    public Task VibrateAsync(params int[] pattern) => CallAsync("vibrate", pattern);

    // Returns "shared", "copied", "cancelled" or "failed".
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

    public async Task SetSoundAsync(bool on)
    {
        SoundOn = on;
        await CallAsync("setSound", on);
    }

    public async Task SetHapticsAsync(bool on)
    {
        HapticsOn = on;
        await CallAsync("setHaptics", on);
    }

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
