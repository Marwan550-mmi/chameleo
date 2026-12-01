"""Musique originale de la bande-annonce Chaméléo (composée par code, libre de droits) — Blender -b --python musique.py.
Structure calée sur le montage (montage.py) : intro mystérieuse, personnages, quatre mondes, manettes, final."""
import os, wave
import numpy as np

SR = 44100
DUR = 83.0
N = int(SR * DUR)
rng = np.random.default_rng(7)
t_all = np.arange(N) / SR
L = np.zeros(N); R = np.zeros(N)
BEAT = 0.6                     # 100 BPM
CHORDS = [(62, 66, 69), (57, 61, 64), (59, 62, 66), (55, 59, 62)]   # Ré, La, Si m, Sol
BASS = [38, 33, 35, 31]

def hz(m): return 440.0 * 2 ** ((m - 69) / 12)

def add(sig, start, gain=1.0, pan=0.0):
    i = int(start * SR)
    if i >= N: return
    sig = sig[: N - i]
    L[i:i + len(sig)] += sig * gain * (1 - max(pan, 0))
    R[i:i + len(sig)] += sig * gain * (1 + min(pan, 0))

def env(n, a=0.005, d=0.3, sus=0.0, rel=0.05):
    t = np.arange(n) / SR
    e = np.minimum(1, t / max(a, 1e-4)) * (sus + (1 - sus) * np.exp(-t / max(d, 1e-4)))
    r = int(rel * SR)
    if r > 0 and r < n: e[-r:] *= np.linspace(1, 0, r)
    return e

def lowpass(x, cutoff):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X / np.sqrt(1 + (f / cutoff) ** 4), len(x))

def highpass(x, cutoff):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X * (1 - 1 / np.sqrt(1 + (f / cutoff) ** 4)), len(x))

def saw(f, n, detune=0.0):
    t = np.arange(n) / SR
    return 2 * ((t * f * (1 + detune)) % 1) - 1

def pad(notes, dur, bright=1800):
    n = int(dur * SR); s = np.zeros(n)
    for m in notes:
        for d in (-0.004, 0.0, 0.005): s += saw(hz(m), n, d)
    s = lowpass(s, bright) * env(n, a=dur * 0.35, d=99, sus=1, rel=dur * 0.3)
    return s / (len(notes) * 3)

def pluck(m, dur=0.5, bright=1.0):
    n = int(dur * SR); t = np.arange(n) / SR; f = hz(m)
    s = sum(np.sin(2 * np.pi * f * k * t) * np.exp(-t * (6 + 5 * k / bright)) / k for k in range(1, 7))
    return s * env(n, 0.002, 0.25)

def bell(m, dur=2.5):
    n = int(dur * SR); t = np.arange(n) / SR; f = hz(m)
    s = np.sin(2 * np.pi * f * t + 2.2 * np.exp(-t * 3) * np.sin(2 * np.pi * f * 3.5 * t))
    return s * env(n, 0.002, 0.9)

def kick(gain=1.0):
    n = int(0.45 * SR); t = np.arange(n) / SR
    f = 45 + 95 * np.exp(-t * 28)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 7) * gain

def snare():
    n = int(0.3 * SR); t = np.arange(n) / SR
    noise = highpass(rng.standard_normal(n), 1500) * np.exp(-t * 16)
    return 0.55 * noise + 0.4 * np.sin(2 * np.pi * 190 * t) * np.exp(-t * 22)

def hat(open_=False):
    n = int((0.25 if open_ else 0.06) * SR); t = np.arange(n) / SR
    return highpass(rng.standard_normal(n), 7000) * np.exp(-t * (14 if open_ else 60)) * 0.35

def tom(m=40):
    n = int(0.8 * SR); t = np.arange(n) / SR
    f = hz(m) * (1 + 0.6 * np.exp(-t * 18))
    return (np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 4.5) + 0.2 * rng.standard_normal(n) * np.exp(-t * 25))

def boom():
    n = int(4.0 * SR); t = np.arange(n) / SR
    f = 32 + 60 * np.exp(-t * 6)
    return (np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 1.1) + lowpass(rng.standard_normal(n), 400) * np.exp(-t * 3) * 0.6)

def riser(dur):
    n = int(dur * SR); t = np.arange(n) / SR; k = t / dur
    s = highpass(rng.standard_normal(n), 600) * k ** 2.2 * 0.5
    s += np.sin(2 * np.pi * np.cumsum(200 + 1400 * k ** 2) / SR) * k ** 3 * 0.25
    return s

def whoosh(dur=0.7):
    n = int(dur * SR); t = np.arange(n) / SR; k = t / dur
    return lowpass(rng.standard_normal(n), 2500) * np.sin(np.pi * k) ** 2 * 0.6

def bass_note(m, dur):
    n = int(dur * SR)
    return lowpass(saw(hz(m), n) + 0.6 * np.sin(2 * np.pi * hz(m) * np.arange(n) / SR), 420) * env(n, 0.005, 0.6, 0.55, 0.06) * 0.5

def chord_at(time):
    return int(time / (BEAT * 4)) % 4

# ------------------------------------------------------------------ 0 → 9 s : intro mystérieuse
add(pad([50, 57, 62], 9.5, 900), 0.0, 0.55)
for i, m in enumerate([74, 81, 78, 76, 74, 69]):
    add(bell(m, 3.0), 0.6 + i * 1.05, 0.18, pan=(-0.4 if i % 2 else 0.4))
add(riser(2.4), 4.6, 0.6)
add(boom(), 7.0, 0.9)

# ------------------------------------------------------------------ 9 → 22 s : les quatre caméléons (arpèges, percussions légères)
for b in range(int(13 / BEAT)):
    tb = 9.0 + b * BEAT
    ch = CHORDS[chord_at(tb - 9.0)]
    for k, m in enumerate((ch + (ch[0] + 12,))[:4]):
        add(pluck(m + 12, 0.45), tb + k * BEAT / 4, 0.16, pan=(k - 1.5) / 3)
    if b % 4 == 0: add(pad(list(ch), BEAT * 4, 1400), tb, 0.35)
    add(kick(0.7), tb, 0.55) if b % 2 == 0 else add(hat(), tb, 0.6)
for tc in (9.0, 11.6, 14.2, 16.8, 19.4):
    add(tom(38), tc, 0.5); add(whoosh(0.5), tc - 0.35, 0.35)

# ------------------------------------------------------------------ 22 → 62 s : les quatre mondes (rythme complet, montée)
start, end = 22.4, 62.0
melody = [74, 76, 78, 81, 78, 76, 74, 73, 71, 73, 74, 76, 78, 76, 74, 69]
for b in range(int((end - start) / BEAT)):
    tb = start + b * BEAT
    ch = CHORDS[chord_at(tb - start)]
    if b % 4 == 0:
        add(pad(list(ch), BEAT * 4, 2200), tb, 0.3)
        add(bass_note(BASS[chord_at(tb - start)], BEAT * 1.9), tb, 0.8)
        add(bass_note(BASS[chord_at(tb - start)], BEAT * 1.9), tb + BEAT * 2, 0.7)
    add(kick(), tb, 0.75 if b % 2 == 0 else 0.45)
    if b % 2 == 1: add(snare(), tb, 0.45)
    add(hat(), tb + BEAT / 2, 0.5); add(hat(), tb, 0.3)
    m = melody[b % len(melody)]
    add(pluck(m, 0.55, 1.6), tb, 0.2, pan=0.2)
    if (tb - start) > 18: add(pluck(m + 12, 0.35, 2.0), tb + BEAT / 2, 0.1, pan=-0.3)
for tc in (22.4, 28.0, 46.2, 57.0):           # entrée de chaque map : impact + souffle
    add(boom(), tc, 0.55); add(whoosh(0.8), tc - 0.6, 0.45)
add(riser(3.0), 59.0, 0.55)

# ------------------------------------------------------------------ 62 → 72 s : la télévision et les manettes (groove plus léger)
for b in range(int(10 / BEAT)):
    tb = 62.0 + b * BEAT
    ch = CHORDS[chord_at(tb - 62.0)]
    if b % 4 == 0: add(pad(list(ch), BEAT * 4, 1600), tb, 0.32); add(bass_note(BASS[chord_at(tb - 62.0)], BEAT * 3.5), tb, 0.6)
    add(kick(0.8), tb, 0.5) if b % 2 == 0 else add(snare(), tb, 0.25)
    add(pluck(ch[b % 3] + 12, 0.3, 2.5), tb + BEAT / 2, 0.13, pan=0.35 * (1 if b % 2 else -1))
add(riser(2.6), 69.4, 0.65)

# ------------------------------------------------------------------ 72 → 83 s : final spectaculaire et logo
add(boom(), 72.0, 1.0)
for i, ch in enumerate([CHORDS[0], CHORDS[3], CHORDS[1], CHORDS[0]]):
    add(pad(list(ch) + [ch[0] + 12], 2.6, 3200), 72.0 + i * 1.3, 0.42)
for i, m in enumerate([74, 78, 81, 86, 85, 81, 86]):
    add(bell(m, 2.5), 72.3 + i * 0.6, 0.2, pan=(-0.3 if i % 2 else 0.3))
for b in range(8):
    add(kick(), 72.0 + b * BEAT, 0.6); add(tom(43 - b % 3), 72.0 + b * BEAT + BEAT / 2, 0.35)
add(boom(), 77.6, 1.0)
add(pad([62, 66, 69, 74], 5.4, 2600), 77.6, 0.5)
add(bell(86, 4.0), 77.7, 0.25)

# ------------------------------------------------------------------ réverbération, mixage, export
def reverb(x, seconds=2.2, mix=0.25):
    n = int(seconds * SR); t = np.arange(n) / SR
    ir = rng.standard_normal(n) * np.exp(-t * 3.2); ir[0] = 0
    ir = ir / np.sqrt((ir ** 2).sum())
    size = 1 << int(np.ceil(np.log2(len(x) + n)))
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)[: len(x)]
    return x + mix * y

L = reverb(L); R = reverb(R)
fade = int(1.2 * SR); L[-fade:] *= np.linspace(1, 0, fade); R[-fade:] *= np.linspace(1, 0, fade)
peak = max(np.max(np.abs(L)), np.max(np.abs(R)))
st = np.stack([L, R], axis=1) / peak * 0.89
st = np.tanh(st * 1.3) / np.tanh(1.3)
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bande_son.wav")
with wave.open(out, "wb") as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((st * 32767).astype("<i2").tobytes())
print("MUSIQUE_OK", out, DUR)
