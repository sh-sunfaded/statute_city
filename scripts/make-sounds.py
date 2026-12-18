#!/usr/bin/env python3
"""Synthesises the desk's sound effects (stamp, paper turn, tab) as 16-bit mono WAV files.

The sounds are made from scratch here (noise and sine waves, fixed seed), so they have no third-party source and are
dedicated to the public domain (CC0 1.0) like the other self-made material (docs/assets.md). Re-running the script
writes the same files.

    python3 scripts/make-sounds.py [output dir]   (default: unity/StatuteCity/Assets/StatuteCity/Resources/Ui/Sounds)
"""
import os
import sys
import wave

import numpy as np

RATE = 44100
rng = np.random.default_rng(20261218)


def t_axis(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def one_pole_lowpass(x, cutoff):
    a = np.exp(-2.0 * np.pi * cutoff / RATE)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1.0 - a) * v + a * acc
        y[i] = acc
    return y


def bandpass(x, low, high):
    return one_pole_lowpass(x, high) - one_pole_lowpass(x, low)


def stamp():
    """A rubber-and-wood stamp hitting paper on a desk: a low thud, a short knock and a soft paper slap."""
    t = t_axis(0.42)
    freq = 70.0 + 55.0 * np.exp(-t * 30.0)                      # the pitch drops as the desk swallows the hit
    phase = 2.0 * np.pi * np.cumsum(freq) / RATE
    thud = np.sin(phase) * np.exp(-t * 14.0)
    knock = np.sin(2.0 * np.pi * 310.0 * t) * np.exp(-t * 60.0) * 0.35
    slap = bandpass(rng.standard_normal(len(t)), 400.0, 3500.0) * np.exp(-t * 45.0) * 0.9
    attack = np.minimum(1.0, t / 0.002)
    return (thud * 0.9 + knock + slap) * attack


def paper():
    """A sheet turned over: a swish of filtered noise with a little crinkle."""
    t = t_axis(0.32)
    env = np.sin(np.pi * np.clip(t / 0.30, 0.0, 1.0)) ** 1.5
    swish = bandpass(rng.standard_normal(len(t)), 900.0, 6500.0) * env
    crinkle = np.zeros(len(t))
    for _ in range(14):
        at = int(rng.uniform(0.03, 0.27) * RATE)
        n = int(0.004 * RATE)
        crinkle[at:at + n] += rng.standard_normal(n) * np.exp(-np.arange(n) / (0.0012 * RATE)) * rng.uniform(0.2, 0.6)
    crinkle = bandpass(crinkle, 1500.0, 9000.0)
    return swish * 0.9 + crinkle


def tab():
    """A light tap of a paper tab: a short bright tick over a soft knock."""
    t = t_axis(0.12)
    tick = bandpass(rng.standard_normal(len(t)), 1800.0, 8000.0) * np.exp(-t * 90.0)
    knock = np.sin(2.0 * np.pi * 520.0 * t) * np.exp(-t * 70.0) * 0.25
    return tick + knock


def write(path, x, peak):
    x = x / max(1e-9, np.max(np.abs(x))) * peak
    fade = min(len(x), int(0.01 * RATE))
    x[-fade:] *= np.linspace(1.0, 0.0, fade)
    data = (np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2").tobytes()
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print("wrote", path, len(x), "samples")


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "unity", "StatuteCity", "Assets", "StatuteCity", "Resources", "Ui", "Sounds")
    os.makedirs(out, exist_ok=True)
    write(os.path.join(out, "stamp.wav"), stamp(), 0.9)
    write(os.path.join(out, "paper.wav"), paper(), 0.55)
    write(os.path.join(out, "tab.wav"), tab(), 0.4)


if __name__ == "__main__":
    main()
