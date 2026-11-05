const STORAGE_KEY = 's10-effects';
const darkQuery = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

let ctx = null;
let started = false;
let unlocked = false;
let settings = {
    theme: 'Light',
    music: true,
    musicVolume: 35,
    sound: true,
    haptics: true,
    replay: 'Normal',
    commentary: true
};

export function init() {
    try {
        const saved = JSON.parse(localStorage.getItem(STORAGE_KEY));
        if (saved) settings = { ...settings, ...saved };
    } catch { }

    applyTheme();

    if (!started) {
        started = true;
        try {
            if (navigator.audioSession) navigator.audioSession.type = 'playback';
        } catch { }
        UNLOCK_EVENTS.forEach(name => window.addEventListener(name, unlockAudio, { passive: true }));
        document.addEventListener('visibilitychange', () => {
            if (document.visibilityState === 'visible' && ctx && ctx.state !== 'running') ctx.resume().catch(() => { });
            syncMusic();
        });
        if (darkQuery && darkQuery.addEventListener) darkQuery.addEventListener('change', applyTheme);
    }

    return settings;
}

const UNLOCK_EVENTS = ['pointerup', 'touchend', 'click', 'keydown'];

function unlockAudio() {
    unlocked = true;
    const a = audio();
    if (!a) return;

    try {
        const silence = a.createBufferSource();
        silence.buffer = a.createBuffer(1, 1, 22050);
        silence.connect(a.destination);
        silence.start(0);
    } catch { }

    const done = () => {
        if (a.state === 'running') UNLOCK_EVENTS.forEach(name => window.removeEventListener(name, unlockAudio));
        syncMusic();
    };

    if (a.state === 'running') done();
    else a.resume().then(done, done);
}

export function apply(next) {
    const before = settings;
    settings = { ...settings, ...next };
    save();
    applyTheme();
    syncMusic();
    if (settings.sound && !before.sound) play('click');
    if (settings.haptics && !before.haptics) vibrate([40]);
}

export function setSound(on) {
    apply({ sound: !!on });
}

export function setHaptics(on) {
    apply({ haptics: !!on });
}

export function setMood(mood) {
    if (!MOODS[mood]) return;
    music.pending = mood === music.mood ? null : mood;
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

function applyTheme() {
    const dark = settings.theme === 'Dark' || (settings.theme === 'System' && !!darkQuery && darkQuery.matches);
    document.documentElement.setAttribute('data-theme', dark ? 'dark' : 'light');
}

function audio() {
    if (!ctx) {
        const AudioCtor = window.AudioContext || window.webkitAudioContext;
        if (!AudioCtor) return null;
        ctx = new AudioCtor();
    }
    return ctx;
}

// ---------- Background music (generated live, no audio files) ----------

const MOODS = {
    calm: {
        bpm: 118,
        chords: [[48, 52, 55], [43, 47, 50], [45, 48, 52], [41, 45, 48]],
        melody: [
            [[0, 64, 2], [2, 67, 2], [4, 72, 4], [8, 71, 2], [10, 67, 2], [12, 64, 4]],
            [[0, 62, 2], [2, 67, 2], [4, 71, 4], [8, 69, 2], [10, 67, 2], [12, 62, 4]],
            [[0, 60, 2], [2, 64, 2], [4, 69, 4], [8, 67, 2], [10, 64, 2], [12, 60, 4]],
            [[0, 69, 2], [2, 67, 2], [4, 65, 2], [6, 64, 2], [8, 62, 4], [12, 67, 4]]
        ],
        bassEvery: 2,
        kick: [0, 8, 10],
        snare: [4, 12],
        hatEvery: 2,
        lead: 'square',
        leadVol: 0.04,
        padVol: 0.03,
        bassVol: 0.13
    },
    battle: {
        bpm: 150,
        chords: [[50, 53, 57], [46, 50, 53], [48, 52, 55], [45, 49, 52]],
        melody: [
            [[0, 62, 2], [2, 65, 2], [4, 69, 2], [6, 65, 2], [8, 62, 2], [10, 57, 2], [12, 62, 2], [14, 65, 2]],
            [[0, 62, 2], [2, 65, 2], [4, 70, 2], [6, 65, 2], [8, 62, 2], [10, 58, 2], [12, 62, 2], [14, 65, 2]],
            [[0, 64, 2], [2, 67, 2], [4, 72, 2], [6, 67, 2], [8, 64, 2], [10, 60, 2], [12, 64, 2], [14, 67, 2]],
            [[0, 61, 2], [2, 64, 2], [4, 69, 2], [6, 64, 2], [8, 61, 2], [10, 57, 2], [12, 64, 4]]
        ],
        bassEvery: 1,
        kick: [0, 4, 8, 12],
        snare: [4, 12],
        hatEvery: 1,
        lead: 'square',
        leadVol: 0.04,
        padVol: 0.025,
        bassVol: 0.11
    }
};

const STEPS_PER_BAR = 16;

const music = { timer: null, bus: null, noise: null, nextTime: 0, step: 0, loop: 0, mood: 'calm', pending: null };

function syncMusic() {
    const shouldPlay = settings.music && unlocked && document.visibilityState !== 'hidden';
    if (shouldPlay) startMusic();
    else stopMusic();
    if (music.bus && ctx) music.bus.gain.setTargetAtTime(shouldPlay ? musicLevel() : 0, ctx.currentTime, 0.3);
}

function musicLevel() {
    return Math.max(0, Math.min(100, Number(settings.musicVolume) || 0)) / 100 * 0.6;
}

function startMusic() {
    if (music.timer) return;
    const a = audio();
    if (!a) return;
    if (a.state === 'suspended') a.resume();

    if (!music.bus) {
        music.bus = a.createGain();
        music.bus.gain.value = 0;
        music.bus.connect(a.destination);
    }

    music.nextTime = a.currentTime + 0.1;
    music.step = 0;
    music.timer = setInterval(schedule, 60);
}

function stopMusic() {
    if (!music.timer) return;
    clearInterval(music.timer);
    music.timer = null;
}

function schedule() {
    if (!ctx) return;
    if (music.nextTime < ctx.currentTime - 0.2) music.nextTime = ctx.currentTime + 0.05;

    while (music.nextTime < ctx.currentTime + 0.3) {
        if (music.pending && music.step % STEPS_PER_BAR === 0) {
            music.mood = music.pending;
            music.pending = null;
            music.step = 0;
            music.loop = 0;
        }

        const mood = MOODS[music.mood];
        playStep(mood, music.step, music.nextTime);
        music.nextTime += 60 / mood.bpm / 4;
        music.step++;
        if (music.step >= mood.chords.length * STEPS_PER_BAR) {
            music.step = 0;
            music.loop++;
        }
    }
}

function playStep(mood, step, t) {
    const sixteenth = 60 / mood.bpm / 4;
    const bar = Math.floor(step / STEPS_PER_BAR);
    const s = step % STEPS_PER_BAR;
    const chord = mood.chords[bar];
    const phrase = music.loop % 4;

    if (s === 0) chord.forEach(n => voice(pitch(n + 12), t, sixteenth * STEPS_PER_BAR, 'triangle', mood.padVol, 0.06));

    if (s % mood.bassEvery === 0) {
        const up = (s / mood.bassEvery) % 2 === 1 ? 12 : 0;
        voice(pitch(chord[0] - 12 + up), t, sixteenth * mood.bassEvery * 0.9, 'triangle', mood.bassVol, 0.005);
    }

    if (phrase === 2) {
        if (s % 2 === 0) voice(pitch(chord[(s / 2) % chord.length] + 24), t, sixteenth * 1.6, 'sine', 0.05, 0.005);
    } else {
        for (const [at, note, length] of mood.melody[bar]) {
            if (at !== s) continue;
            voice(pitch(note), t, sixteenth * length * 0.95, mood.lead, mood.leadVol, 0.005);
            if (phrase === 1 || phrase === 3) voice(pitch(note + 12), t, sixteenth * length * 0.9, 'sine', mood.leadVol, 0.005);
        }
    }

    if (mood.kick.includes(s)) kick(t);
    if (mood.snare.includes(s)) hiss(t, 0.14, 0.2, 1800, 'bandpass');
    if (s % mood.hatEvery === 0) hiss(t, 0.03, s % 4 === 0 ? 0.05 : 0.03, 7000, 'highpass');
}

function pitch(midi) {
    return 440 * Math.pow(2, (midi - 69) / 12);
}

function voice(freq, t, duration, type, volume, attack) {
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, t);
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(volume, t + attack);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + duration);
    osc.connect(gain).connect(music.bus);
    osc.start(t);
    osc.stop(t + duration + 0.05);
}

function kick(t) {
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.frequency.setValueAtTime(140, t);
    osc.frequency.exponentialRampToValueAtTime(45, t + 0.12);
    gain.gain.setValueAtTime(0.45, t);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.2);
    osc.connect(gain).connect(music.bus);
    osc.start(t);
    osc.stop(t + 0.22);
}

function hiss(t, duration, volume, freq, type) {
    if (!music.noise) {
        const length = ctx.sampleRate;
        music.noise = ctx.createBuffer(1, length, ctx.sampleRate);
        const data = music.noise.getChannelData(0);
        for (let i = 0; i < length; i++) data[i] = Math.random() * 2 - 1;
    }
    const source = ctx.createBufferSource();
    source.buffer = music.noise;
    const filter = ctx.createBiquadFilter();
    filter.type = type;
    filter.frequency.value = freq;
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(volume, t);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + duration);
    source.connect(filter).connect(gain).connect(music.bus);
    source.start(t, Math.random() * 0.5);
    source.stop(t + duration);
}

// ---------- Sound effects ----------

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
