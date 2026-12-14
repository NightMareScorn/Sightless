"""Generate placeholder combat SFX for DEV-05 (stdlib only: wave, math, random, struct).

The real clips are sourced in AUD-02. These placeholders only need to be distinct
from each other and roughly match the band / length targets of GDD 3.2 and 3.5:

  sfx_saber_tell1_ph.wav   Tell 1, saber drawn from its sheath: metal scrape, ~200-800 Hz, 0.55 s
  sfx_saber_tell2_ph.wav   Tell 2, low long whoosh, ~200-800 Hz, 0.40 s, peaks at 0.25 s (= T)
  sfx_parry_perfect_ph.wav Perfect "keng": metal clang + 0.4 s ring + spark crackle (3 layers)
  sfx_parry_partial_ph.wav Partial: dull, short, lower "clack", no ring
  sfx_sword_whiff_ph.wav   No attack: light sword swish, no impact
  sfx_sword_whiff_early_ph.wav  Early press while a Tell is running: a much shorter (~80 ms)
                           tick of the same swish, so it does not mask Tell 2 (+250 ms)
  sfx_hit_taken_ph.wav     Hit taken: flesh thud + low boom

DEV-28, Tell 1 that tells how many hits a combo has (real clips in AUD-04). Built from the
real Tell 1 clips in Assets/_Project/Audio/SFX/ (48 kHz), written at 48 kHz:

  sfx_saber_tell1_n2_ph.wav  / _n3_ph   blade drawn (sfx_saber_tell1_a) + 1 / 2 blade taps
  sfx_spear_tell1_n1_ph.wav  / _n2_ph   1 / 2 spins cut from sfx_spear_tell1_a (which has 3)
  sfx_darts_tell1_n2_ph.wav  / _n3_ph   2 / 3 short jingles cut from sfx_darts_tell1
  Every one ends before Tell 2 of the first hit (lead 1.0 s minus the Tell 2 offset).

Output: Assets/_Project/Audio/SFX/_placeholder/ (mono, 16-bit PCM, 44.1 kHz).
Deterministic: a fixed seed per clip, so re-running produces identical files.

Usage (from the repo root or anywhere):  python tools/audio/gen_placeholder_sfx.py
"""

import math
import os
import random
import struct
import wave

SAMPLE_RATE = 44100
OUT_DIR = os.path.normpath(os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "..", "..",
    "Assets", "_Project", "Audio", "SFX", "_placeholder"))


# ---------- primitives ----------

def silence(seconds):
    return [0.0] * int(seconds * SAMPLE_RATE)


def noise(seconds, rng):
    return [rng.uniform(-1.0, 1.0) for _ in range(int(seconds * SAMPLE_RATE))]


def biquad(samples, kind, freq, q):
    """RBJ audio-EQ-cookbook biquad. kind: 'lowpass' | 'highpass' | 'bandpass'."""
    w0 = 2.0 * math.pi * freq / SAMPLE_RATE
    cos_w0 = math.cos(w0)
    alpha = math.sin(w0) / (2.0 * q)
    if kind == "lowpass":
        b0, b1, b2 = (1 - cos_w0) / 2, 1 - cos_w0, (1 - cos_w0) / 2
    elif kind == "highpass":
        b0, b1, b2 = (1 + cos_w0) / 2, -(1 + cos_w0), (1 + cos_w0) / 2
    elif kind == "bandpass":
        b0, b1, b2 = alpha, 0.0, -alpha
    else:
        raise ValueError(kind)
    a0, a1, a2 = 1 + alpha, -2 * cos_w0, 1 - alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    out = []
    x1 = x2 = y1 = y2 = 0.0
    for x in samples:
        y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, x, y1, y
        out.append(y)
    return out


def band(samples, low, high):
    return biquad(biquad(samples, "highpass", low, 0.707), "lowpass", high, 0.707)


def sine(seconds, freq_start, freq_end=None, phase=0.0):
    """Sine with a linear frequency glide."""
    freq_end = freq_start if freq_end is None else freq_end
    n = int(seconds * SAMPLE_RATE)
    out = []
    for i in range(n):
        f = freq_start + (freq_end - freq_start) * (i / max(n - 1, 1))
        phase += 2.0 * math.pi * f / SAMPLE_RATE
        out.append(math.sin(phase))
    return out


def envelope(samples, attack, decay_shape):
    """Linear attack (seconds), then decay_shape(t_after_attack_normalised) in [0, 1]."""
    n = len(samples)
    a = max(int(attack * SAMPLE_RATE), 1)
    out = []
    for i, s in enumerate(samples):
        if i < a:
            g = i / a
        else:
            g = decay_shape((i - a) / max(n - a, 1))
        out.append(s * g)
    return out


def exp_decay(rate):
    return lambda t: math.exp(-rate * t)


def mix(*layers):
    n = max(len(layer) for layer, _ in layers)
    out = [0.0] * n
    for layer, gain in layers:
        for i, s in enumerate(layer):
            out[i] += s * gain
    return out


def normalise(samples, peak):
    m = max(abs(s) for s in samples) or 1.0
    return [s * peak / m for s in samples]


def fade_out(samples, seconds=0.01):
    n = min(int(seconds * SAMPLE_RATE), len(samples))
    out = list(samples)
    for i in range(n):
        out[len(out) - n + i] *= 1.0 - (i + 1) / n
    return out


def write_wav(name, samples):
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    samples = fade_out(samples)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        frames = b"".join(
            struct.pack("<h", int(max(-1.0, min(1.0, s)) * 32767)) for s in samples)
        w.writeframes(frames)
    print(f"wrote {path}  ({len(samples) / SAMPLE_RATE:.3f} s)")


# ---------- clips ----------

def saber_tell1():
    """Metal scrape rising through the 200-800 Hz band, ends with a faint ring."""
    rng = random.Random(101)
    dur = 0.55
    scrape = band(noise(dur, rng), 250, 900)
    n = len(scrape)
    # Rough, grainy scrape: fast irregular amplitude modulation.
    grain = [0.55 + 0.45 * math.sin(2 * math.pi * 37 * i / SAMPLE_RATE + 3 * math.sin(i / 900.0))
             for i in range(n)]
    scrape = [s * g for s, g in zip(scrape, grain)]
    scrape = envelope(scrape, 0.06, lambda t: 1.0 if t < 0.75 else max(0.0, (1 - t) / 0.25))
    sweep = envelope(sine(dur, 320, 760), 0.05, lambda t: 0.6 * (1 - t) + 0.2)
    ring = silence(0.42) + envelope(sine(0.13, 800), 0.002, exp_decay(5))
    return normalise(mix((scrape, 1.0), (sweep, 0.35), (ring, 0.3)), 0.8)


def saber_tell2():
    """Low long whoosh, 0.4 s, swelling to a peak at 0.25 s (the moment of impact)."""
    rng = random.Random(202)
    dur = 0.40
    whoosh = band(noise(dur, rng), 200, 800)
    peak_at = 0.25 / dur

    def shape(t):
        if t < peak_at:
            return (t / peak_at) ** 2
        return max(0.0, 1.0 - (t - peak_at) / (1.0 - peak_at)) ** 1.5

    n = len(whoosh)
    whoosh = [s * shape(i / n) for i, s in enumerate(whoosh)]
    body = sine(dur, 180, 420)
    body = [s * shape(i / n) for i, s in enumerate(body)]
    return normalise(mix((whoosh, 1.0), (body, 0.25)), 0.85)


def parry_perfect():
    """Three layers: bright inharmonic clang, 0.4 s ring, spark crackle."""
    rng = random.Random(303)
    dur = 0.55
    clang = mix(*[(envelope(sine(dur, f), 0.001, exp_decay(d)), g)
                  for f, d, g in ((1870, 18, 1.0), (2790, 22, 0.7), (4130, 28, 0.5), (5650, 35, 0.3))])
    ring = envelope(mix((sine(dur, 1240), 1.0), (sine(dur, 1253), 0.6)), 0.003,
                    lambda t: math.exp(-6.0 * t) if t < 0.75 else math.exp(-6.0 * t) * (1 - t) * 4)
    sparks = [0.0] * int(dur * SAMPLE_RATE)
    for _ in range(14):
        start = int(rng.uniform(0.01, 0.22) * SAMPLE_RATE)
        length = int(0.004 * SAMPLE_RATE)
        for k in range(length):
            if start + k < len(sparks):
                sparks[start + k] += rng.uniform(-1, 1) * (1 - k / length)
    sparks = biquad(sparks, "highpass", 3000, 0.707)
    return normalise(mix((clang, 1.0), (ring, 0.55), (sparks, 0.6)), 0.95)


def parry_partial():
    """Dull, short, low "clack": no ring."""
    rng = random.Random(404)
    dur = 0.14
    knock = envelope(sine(dur, 340, 260), 0.001, exp_decay(30))
    click = envelope(band(noise(dur, rng), 300, 1500), 0.0005, exp_decay(55))
    return normalise(biquad(mix((knock, 1.0), (click, 0.7)), "lowpass", 1800, 0.707), 0.8)


def sword_whiff():
    """Light swish, quiet, higher and shorter than the saber whoosh."""
    rng = random.Random(505)
    dur = 0.20
    swish = band(noise(dur, rng), 1000, 3500)
    n = len(swish)
    swish = [s * math.sin(math.pi * i / n) ** 2 for i, s in enumerate(swish)]
    return normalise(swish, 0.35)


def sword_whiff_early():
    """~80 ms swish: the same band as sword_whiff, compressed so it ends well before Tell 2."""
    rng = random.Random(707)
    dur = 0.08
    swish = band(noise(dur, rng), 1000, 3500)
    n = len(swish)
    swish = [s * math.sin(math.pi * i / n) ** 2 for i, s in enumerate(swish)]
    return normalise(swish, 0.35)


def hit_taken():
    """Flesh thud + low boom."""
    rng = random.Random(606)
    dur = 0.38
    boom = envelope(sine(dur, 95, 42), 0.002, exp_decay(7))
    thud = envelope(biquad(noise(dur, rng), "lowpass", 600, 0.707), 0.001, exp_decay(28))
    return normalise(mix((boom, 1.0), (thud, 1.2)), 0.95)


CLIPS = {
    "sfx_saber_tell1_ph.wav": saber_tell1,
    "sfx_saber_tell2_ph.wav": saber_tell2,
    "sfx_parry_perfect_ph.wav": parry_perfect,
    "sfx_parry_partial_ph.wav": parry_partial,
    "sfx_sword_whiff_ph.wav": sword_whiff,
    "sfx_sword_whiff_early_ph.wav": sword_whiff_early,
    "sfx_hit_taken_ph.wav": hit_taken,
}


# ---------- DEV-28: Tell 1 by number of hits ----------

SFX_DIR = os.path.normpath(os.path.join(OUT_DIR, ".."))
COUNT_RATE = 48000


def read_wav(name):
    """Mono float samples of a real clip in Assets/_Project/Audio/SFX/ (16- or 24-bit PCM, 48 kHz)."""
    with wave.open(os.path.join(SFX_DIR, name), "rb") as w:
        assert w.getnchannels() == 1 and w.getframerate() == COUNT_RATE, name
        width = w.getsampwidth()
        data = w.readframes(w.getnframes())
    scale = float(1 << (8 * width - 1))
    return [int.from_bytes(data[i:i + width], "little", signed=True) / scale
            for i in range(0, len(data), width)]


def cut(samples, start, end, fade=0.012):
    """samples[start:end] (seconds) with a short fade in and out."""
    part = samples[int(start * COUNT_RATE):int(end * COUNT_RATE)]
    n = min(len(part) // 2, int(fade * COUNT_RATE))
    for i in range(n):
        k = (i + 1) / n
        part[i] *= k
        part[-1 - i] *= k
    return part


def place(length, parts):
    """Silence of <length> s with each (start s, samples) added in."""
    out = [0.0] * int(length * COUNT_RATE)
    for start, samples in parts:
        o = int(start * COUNT_RATE)
        for i, x in enumerate(samples):
            if o + i < len(out):
                out[o + i] += x
    return out


def blade_tap(rng):
    """A short metallic tap of a blade against its guard: a bright ringing click, ~90 ms."""
    sr = COUNT_RATE
    n = int(0.09 * sr)
    out = []
    for i in range(n):
        t = i / sr
        ring = (math.sin(2 * math.pi * 2650 * t) * 0.6 + math.sin(2 * math.pi * 4100 * t) * 0.4) * math.exp(-t * 45)
        click = rng.uniform(-1.0, 1.0) * math.exp(-t * 400)
        out.append(ring + click * 0.5)
    peak = max(abs(x) for x in out)
    return [x / peak * 0.55 for x in out]


def saber_tell1_hits(hits):
    rng = random.Random(2800 + hits)
    draw = read_wav("sfx_saber_tell1_a.wav")
    parts = [(0.0, draw)] + [(0.42 + 0.15 * k, blade_tap(rng)) for k in range(hits - 1)]
    return place(0.42 + 0.15 * (hits - 2) + 0.1, parts)


def spear_tell1_hits(hits):
    spin = cut(read_wav("sfx_spear_tell1_a.wav"), 0.0, 0.13)
    return place(0.22 * (hits - 1) + 0.14, [(0.22 * k, spin) for k in range(hits)])


def darts_tell1_hits(hits):
    jingle = cut(read_wav("sfx_darts_tell1.wav"), 0.0, 0.2)
    return place(0.27 * (hits - 1) + 0.21, [(0.27 * k, jingle) for k in range(hits)])


COUNT_CLIPS = {
    "sfx_saber_tell1_n2_ph.wav": lambda: saber_tell1_hits(2),
    "sfx_saber_tell1_n3_ph.wav": lambda: saber_tell1_hits(3),
    "sfx_spear_tell1_n1_ph.wav": lambda: spear_tell1_hits(1),
    "sfx_spear_tell1_n2_ph.wav": lambda: spear_tell1_hits(2),
    "sfx_darts_tell1_n2_ph.wav": lambda: darts_tell1_hits(2),
    "sfx_darts_tell1_n3_ph.wav": lambda: darts_tell1_hits(3),
}


def write_wav_48k(name, samples):
    path = os.path.join(OUT_DIR, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(COUNT_RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s)) * 32767)) for s in samples))
    print(f"wrote {path}  ({len(samples) / COUNT_RATE:.3f} s)")


def main():
    for name, make in CLIPS.items():
        write_wav(name, make())
    for name, make in COUNT_CLIPS.items():
        write_wav_48k(name, make())


if __name__ == "__main__":
    main()
