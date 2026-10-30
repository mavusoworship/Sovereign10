// Sovereign 10 · sound effects and haptics.
// Every sound is synthesised with the Web Audio API, so there are no audio files.
// All calls fail silently: a blocked feature must never break the game.

const STORAGE_KEY = 's10-effects';
let ctx = null;
let settings = { sound: true, haptics: true };

export function init() {
    try {
        const saved = JSON.parse(localStorage.getItem(STORAGE_KEY));
        if (saved) settings = { ...settings, ...saved };
    } catch { /* storage unavailable: keep defaults */ }

    // Browsers only allow audio after the user interacts with the page.
    const unlock = () => {
        try {
            const a = audio();
            if (a && a.state === 'suspended') a.resume();
        } catch { }
    };
    window.addEventListener('pointerdown', unlock, { once: true });
    window.addEventListener('keydown', unlock, { once: true });

    return settings;
}

export function setSound(on) {
    settings.sound = !!on;
    save();
    if (on) play('click');
}

export function setHaptics(on) {
    settings.haptics = !!on;
    save();
    if (on) vibrate([40]);
}

export function vibrate(pattern) {
    if (!settings.haptics) return;
    try {
        if (navigator.vibrate) navigator.vibrate(pattern);
    } catch { }
}

export function play(name) {
    if (!settings.sound) return;
    try {
        const a = audio();
        if (!a) return;
        if (a.state === 'suspended') a.resume();
        const sound = sounds[name];
        if (sound) sound(a.currentTime + 0.01);
    } catch { }
}

// Phones: open the share sheet (WhatsApp, etc.). Computers: copy the link.
export async function share(url, title) {
    const isTouch = window.matchMedia && window.matchMedia('(pointer: coarse)').matches;
    if (isTouch && navigator.share) {
        try {
            await navigator.share({ title, url });
            return 'shared';
        } catch (e) {
            if (e && e.name === 'AbortError') return 'cancelled';
        }
    }
    try {
        await navigator.clipboard.writeText(url);
        return 'copied';
    } catch {
        return 'failed';
    }
}

function save() {
    try { localStorage.setItem(STORAGE_KEY, JSON.stringify(settings)); } catch { }
}

function audio() {
    if (!ctx) {
        const AudioCtor = window.AudioContext || window.webkitAudioContext;
        if (!AudioCtor) return null;
        ctx = new AudioCtor();
    }
    return ctx;
}

// A short note that fades out, optionally sliding to another pitch.
function tone(freq, start, duration, type = 'sine', volume = 0.2, endFreq = null) {
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, start);
    if (endFreq) osc.frequency.exponentialRampToValueAtTime(endFreq, start + duration);
    gain.gain.setValueAtTime(0.0001, start);
    gain.gain.exponentialRampToValueAtTime(volume, start + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration);
    osc.connect(gain).connect(ctx.destination);
    osc.start(start);
    osc.stop(start + duration + 0.02);
}

// A burst of filtered noise: rattles, thuds and explosions.
function noise(start, duration, volume = 0.3, freq = 1200, q = 1) {
    const length = Math.max(1, Math.floor(ctx.sampleRate * duration));
    const buffer = ctx.createBuffer(1, length, ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < length; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / length);

    const source = ctx.createBufferSource();
    source.buffer = buffer;
    const filter = ctx.createBiquadFilter();
    filter.type = 'bandpass';
    filter.frequency.value = freq;
    filter.Q.value = q;
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(volume, start);
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration);
    source.connect(filter).connect(gain).connect(ctx.destination);
    source.start(start);
    source.stop(start + duration);
}

const sounds = {
    dice: t => {
        for (let i = 0; i < 7; i++) {
            noise(t + i * 0.075 + Math.random() * 0.02, 0.05, 0.35, 2200 + Math.random() * 1800, 3);
        }
    },
    hit: t => tone(190, t, 0.2, 'triangle', 0.28, 70),
    conquer: t => {
        noise(t, 0.7, 0.55, 260, 0.7);
        tone(110, t, 0.55, 'sine', 0.4, 38);
        tone(523, t + 0.18, 0.16, 'square', 0.06);
        tone(784, t + 0.32, 0.3, 'square', 0.06);
    },
    eliminate: t => {
        noise(t, 0.5, 0.35, 180, 0.5);
        tone(220, t, 1.0, 'sawtooth', 0.08, 98);
    },
    turn: t => {
        tone(660, t, 0.16, 'sine', 0.16);
        tone(990, t + 0.13, 0.3, 'sine', 0.16);
    },
    tick: t => tone(1250, t, 0.04, 'sine', 0.05),
    click: t => tone(820, t, 0.04, 'square', 0.05),
    win: t => {
        [523, 659, 784, 1047].forEach((f, i) => tone(f, t + i * 0.14, 0.35, 'square', 0.07));
        tone(1047, t + 0.6, 0.9, 'triangle', 0.14);
        tone(1568, t + 0.6, 0.9, 'triangle', 0.06);
    },
    lose: t => {
        [392, 330, 262, 196].forEach((f, i) => tone(f, t + i * 0.24, 0.42, 'triangle', 0.13));
    }
};
