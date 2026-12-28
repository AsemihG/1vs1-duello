"""Trims, splits and levels raw recordings into Assets/Resources/Audio/<key>_NN.wav.

Usage (needs numpy and ffmpeg):  python process_audio.py <raw folder>
Raw folder: one sub folder per key (ak_shot/, step_dirt/ ...) holding any number of audio files.
"""
import glob
import os
import subprocess
import sys
import wave

import numpy as np

SR = 44100
OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Audio"))
# key: longest allowed length in seconds (reload parts must fit between the animation steps)
MAX_LEN = {"ak_shot": 0.9, "deagle_shot": 1.15, "ak_magout": 0.45, "ak_magin": 0.30, "ak_bolt": 0.45,
           "dg_magout": 0.45, "dg_magin": 0.22, "dg_slide": 0.35, "flashlight": 0.25, "flashbang": 1.8}
# Sounds that must hit instantly: cut to the main transient, not to the first noise before it.
START_DB = {"ak_shot": -9, "deagle_shot": -9, "land": -9, "step_wood": -9, "dg_magin": -12, "ak_magin": -12,
            "flashlight": -12, "flashbang": -9}
DRIVE = {"ak_shot": 2.2, "deagle_shot": 1.8, "flashbang": 1.5}        # soft saturation: fuller, louder shots


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(np.float64)
    return x - x.mean()


def env(x, ms=5):
    n = int(SR * ms / 1000)
    k = len(x) // n
    return np.sqrt((x[:k * n].reshape(k, n) ** 2).mean(1)), n


def trim(x, start_db=-30, end_db=-46):
    """Sound starts right at its attack: leading silence would feel like input lag."""
    e, n = env(x, 2)
    pk = e.max()
    a = np.argmax(e > pk * 10 ** (start_db / 20))
    b = len(e) - np.argmax(e[::-1] > pk * 10 ** (end_db / 20))
    return x[max(0, a * n - int(0.002 * SR)):b * n]


def finish(x, peak=0.89, limit=None, drive=0):
    if drive:
        x = np.tanh(x / np.abs(x).max() * drive)
    if limit and len(x) > limit * SR:
        x = x[:int(limit * SR)]
    x = x.copy()
    f = min(len(x) // 3, int(0.04 * SR))
    x[-f:] *= np.linspace(1, 0, f) ** 2
    i = int(0.001 * SR)
    x[:i] *= np.linspace(0, 1, i)
    return x * peak / np.abs(x).max()


def hits(x, gap=0.22, rel=0.22):
    """Start indices of separate loud events."""
    e, n = env(x, 5)
    thr, out, last = e.max() * rel, [], -1e9
    for i in range(len(e)):
        if e[i] > thr:
            if (i - last) * n / SR > gap:
                out.append(i * n)
            last = i
    return out


def loop(x, fade=0.5):
    f = int(fade * SR)
    t = np.linspace(0, np.pi / 2, f)
    y = x[:-f].copy()
    y[:f] = y[:f] * np.sin(t) + x[-f:] * np.cos(t)
    return y * 0.6 / np.abs(y).max()


def save(key, i, x):
    with wave.open(os.path.join(OUT, f"{key}_{i:02d}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())


def main(raw):
    os.makedirs(OUT, exist_ok=True)
    for key in sorted(os.listdir(raw)):
        files = sorted(f for f in glob.glob(os.path.join(raw, key, "*")) if f.endswith((".mp3", ".wav", ".ogg")))
        if not files:
            continue
        for old in glob.glob(os.path.join(OUT, key + "_[0-9][0-9].wav")):
            os.remove(old)
        n = 0
        for f in files:
            x = load(f)
            if key in ("wind", "flare"):
                parts = [loop(x, fade=0.35 if key == "flare" else 0.5)]
            elif key.startswith("step_"):
                at = hits(x) + [len(x)]
                parts = [finish(trim(x[max(0, a - int(0.02 * SR)):min(b - int(0.03 * SR), a + int(0.38 * SR))], START_DB.get(key, -30)))
                         for a, b in zip(at, at[1:]) if b - a > 0.12 * SR][:6]
            else:
                parts = [finish(trim(x, START_DB.get(key, -30)), limit=MAX_LEN.get(key), drive=DRIVE.get(key, 0))]
            for p in parts:
                n += 1
                save(key, n, p)
                r = 20 * np.log10(np.sqrt((p ** 2).mean()) + 1e-9)
                print(f"{key}_{n:02d} {len(p) / SR:.2f}s rms {r:.0f}dB attack {np.abs(p).argmax() / SR * 1000:.0f}ms events {len(hits(p, 0.06, 0.3))}")


main(sys.argv[1])
