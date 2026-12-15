#!/usr/bin/env python3
"""Procedural SFX generator for Project EAS (no external audio assets required).

Generates 22 mono 44.1 kHz 16-bit WAV clips into Assets/Audio/SFX using layered
filtered noise, resonant formants and low-pass thumps.
Run:  python3 Tools/generate_sfx.py
"""
import os
import wave
import numpy as np
from scipy import signal

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio", "SFX")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1234)


def t(d):
    return np.linspace(0, d, int(SR * d), endpoint=False)


def noise(d):
    return rng.standard_normal(int(SR * d))


def bp(x, lo, hi, order=3):
    sos = signal.butter(order, [lo, hi], btype="band", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def lp(x, fc, order=3):
    sos = signal.butter(order, fc, btype="low", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def hp(x, fc, order=3):
    sos = signal.butter(order, fc, btype="high", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def env(d, attack, decay_tau):
    tt = t(d)
    a = np.clip(tt / max(attack, 1e-4), 0, 1)
    return a * np.exp(-np.maximum(tt - attack, 0) / decay_tau)


def sweep_noise(d, f0, f1, width=0.5, order=2):
    """Noise through a band whose centre sweeps f0 -> f1 (whoosh)."""
    n = noise(d)
    out = np.zeros_like(n)
    steps = 24
    seg = len(n) // steps
    for i in range(steps):
        fc = f0 * (f1 / f0) ** (i / (steps - 1))
        lo, hi = fc * (1 - width), fc * (1 + width)
        hi = min(hi, SR / 2 - 100)
        part = bp(n[i * seg:(i + 1) * seg + 1 if i < steps - 1 else None], lo, hi, order)
        out[i * seg:i * seg + len(part)] = part
    return out


def tone(f, d, decay):
    tt = t(d)
    return np.sin(2 * np.pi * f * tt) * np.exp(-tt / decay)


def norm(x, peak=0.9):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak


def fade(x, ms=4):
    n = int(SR * ms / 1000)
    x = x.copy()
    x[:n] *= np.linspace(0, 1, n)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def save(name, x, peak=0.9):
    x = fade(norm(x, peak))
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", name, f"{len(x)/SR:.2f}s")


# ------------------------------------------------------------------ sword
def sword_swing(i):
    d = 0.32 + 0.04 * i
    f0, f1 = [(1400, 3600), (1800, 4200), (1100, 3000)][i]
    w = sweep_noise(d, f0, f1, 0.55)
    shape = np.sin(np.pi * np.clip(t(d) / d, 0, 1)) ** 1.6
    w = w * shape
    air = hp(noise(d), 5000) * 0.08 * shape
    save(f"SFX_Sword_Swing_0{i+1}", w + air, 0.8)


def sword_heavy():
    d = 0.55
    w = sweep_noise(d, 500, 3200, 0.6) * (np.sin(np.pi * np.clip(t(d) / d, 0, 1)) ** 1.3)
    thump = lp(noise(d), 160) * env(d, 0.01, 0.12) * 2.2
    ring = tone(1720, d, 0.25) * 0.15 + tone(2540, d, 0.18) * 0.08
    save("SFX_Sword_Heavy_Slash", w * 1.2 + thump * 0.35 + ring * 0.0, 0.9)


def sword_hit():
    d = 0.35
    slap = lp(noise(d), 1800) * env(d, 0.001, 0.045)
    thud = tone(110, d, 0.09) * 1.4 + tone(70, d, 0.12)
    metal = (tone(1480, d, 0.07) + tone(2210, d, 0.05) * 0.6 + tone(3330, d, 0.03) * 0.3) * 0.35
    save("SFX_Sword_Hit_Flesh", slap * 0.9 + thud * 0.8 + metal, 0.92)


def reaction():
    d = 0.7
    z = hp(noise(d), 2500) * env(d, 0.005, 0.12) * 0.5
    tt = t(d)
    ch = (np.sin(2 * np.pi * (500 + 1800 * tt / d) * tt) * np.exp(-tt / 0.3)) * 0.5
    ch += np.sin(2 * np.pi * 1320 * tt) * np.exp(-tt / 0.25) * 0.3
    boom = lp(noise(d), 220) * env(d, 0.003, 0.15) * 1.5
    save("SFX_Elemental_Reaction", z + ch + boom * 0.5, 0.85)


# ------------------------------------------------------------------ steps
def footstep(i):
    d = 0.22
    f = [420, 520, 360][i]
    body = bp(noise(d), f * 0.5, f * 1.8) * env(d, 0.002, 0.04)
    thud = tone(95 + i * 12, d, 0.05)
    grit = hp(noise(d), 3000) * env(d, 0.001, 0.015) * 0.25
    save(f"SFX_Footstep_0{i+1}", body + thud * 0.9 + grit, 0.7)


def jump():
    d = 0.3
    w = sweep_noise(d, 400, 1400, 0.5) * np.sin(np.pi * np.clip(t(d) / d, 0, 1)) * 0.6
    thud = tone(120, d, 0.06) * 0.9
    save("SFX_Jump", w + thud, 0.7)


def land():
    d = 0.35
    thud = tone(80, d, 0.1) * 1.6 + lp(noise(d), 500) * env(d, 0.001, 0.07)
    dust = bp(noise(d), 800, 3000) * env(d, 0.003, 0.08) * 0.4
    save("SFX_Land", thud + dust, 0.85)


def dash():
    d = 0.35
    w = sweep_noise(d, 3500, 700, 0.6) * (np.sin(np.pi * np.clip(t(d) / d, 0, 1)) ** 0.8)
    low = lp(noise(d), 300) * env(d, 0.01, 0.1) * 0.8
    save("SFX_Dash", w + low, 0.8)


def player_hurt():
    d = 0.4
    tt = t(d)
    f = 240 - 90 * tt / d
    v = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / 0.15)
    v = bp(v, 300, 2200) * 1.1 + bp(noise(d), 500, 1500) * env(d, 0.005, 0.09) * 0.4
    thud = tone(90, d, 0.06)
    save("SFX_Player_Hurt", v * 0.8 + thud * 0.6, 0.8)


def swap():
    d = 0.45
    tt = t(d)
    s = np.zeros_like(tt)
    for k, (f, dl) in enumerate([(880, 0.0), (1175, 0.07), (1568, 0.14)]):
        m = tt >= dl
        s[m] += np.sin(2 * np.pi * f * (tt[m] - dl)) * np.exp(-(tt[m] - dl) / 0.12) * 0.5
    shimmer = hp(noise(d), 6000) * env(d, 0.01, 0.1) * 0.12
    save("SFX_Player_Swap", s + shimmer, 0.7)


# ------------------------------------------------------------------ horse
def hoof(i):
    d = 0.3
    f = [220, 260][i]
    clop = tone(f, d, 0.035) * 1.0 + tone(f * 2.3, d, 0.02) * 0.4
    knock = bp(noise(d), 600, 2500) * env(d, 0.001, 0.025) * 1.0
    low = lp(noise(d), 250) * env(d, 0.002, 0.05)
    # tiny double-tap (front/back hoof)
    sig = clop + knock + low
    sig2 = np.roll(sig, int(SR * 0.045)) * 0.55
    sig2[:int(SR * 0.045)] = 0
    save(f"SFX_Horse_Hoof_0{i+1}", sig + sig2, 0.8)


def horse_mount():
    d = 0.7
    rustle = bp(noise(d), 900, 4000) * (np.sin(np.pi * np.clip(t(d) / d, 0, 1)) ** 1.5) * 0.5
    leather = hp(noise(d), 2500) * env(d, 0.04, 0.12) * 0.25
    thump = tone(100, d, 0.07) * np.where(t(d) > 0.28, 1, 0)
    thump = np.roll(tone(100, d, 0.07), int(SR * 0.3)) * 0.9
    thump[:int(SR * 0.3)] = 0
    snort = bp(noise(d), 300, 1200) * np.roll(env(d, 0.02, 0.06), int(SR * 0.42)) * 0.7
    save("SFX_Horse_Mount", rustle + leather + thump + snort, 0.8)


def neigh():
    d = 1.1
    tt = t(d)
    # pitch contour: quick rise, wobble, slow fall
    f = 450 + 520 * np.sin(np.pi * np.clip(tt / 0.35, 0, 1)) * (tt < 0.35)
    f = np.where(tt >= 0.35, 560 - 260 * (tt - 0.35) / 0.75, f)
    f = f * (1 + 0.04 * np.sin(2 * np.pi * 22 * tt))
    ph = 2 * np.pi * np.cumsum(f) / SR
    v = signal.sawtooth(ph) * 0.7 + np.sin(2 * ph) * 0.3
    # formants
    out = bp(v, 700, 1300) + 0.8 * bp(v, 1800, 2800) + 0.4 * bp(v, 3500, 5000)
    amp = np.clip(tt / 0.04, 0, 1) * np.exp(-np.maximum(tt - 0.5, 0) / 0.3)
    breath = bp(noise(d), 1500, 5000) * amp * 0.25
    save("SFX_Horse_Neigh", out * amp + breath, 0.8)


# ------------------------------------------------------------------ misc
def enemy_attack():
    d = 0.4
    tt = t(d)
    f = 150 + 110 * np.sin(np.pi * tt / d)
    v = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR)
    v = bp(v, 200, 1400) * np.sin(np.pi * np.clip(tt / d, 0, 1)) ** 0.7
    claw = sweep_noise(d, 1200, 3800, 0.5) * 0.4 * np.sin(np.pi * np.clip(tt / d, 0, 1))
    save("SFX_Enemy_Attack", v * 0.9 + claw, 0.8)


def enemy_death():
    d = 0.9
    tt = t(d)
    f = 260 * np.exp(-tt * 1.8) + 55
    v = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR)
    v = bp(v, 150, 1200) * np.exp(-tt / 0.35)
    thud = np.roll(tone(70, d, 0.12), int(SR * 0.28)) * 1.2
    thud[:int(SR * 0.28)] = 0
    dust = lp(noise(d), 700) * np.roll(env(d, 0.003, 0.12), int(SR * 0.28)) * 0.5
    save("SFX_Enemy_Death", v * 0.9 + thud + dust, 0.85)


def pickup():
    d = 0.4
    tt = t(d)
    s = np.sin(2 * np.pi * 1046 * tt) * np.exp(-tt / 0.1)
    s += np.sin(2 * np.pi * 1568 * np.maximum(tt - 0.07, 0)) * np.exp(-np.maximum(tt - 0.07, 0) / 0.14) * (tt > 0.07) * 0.8
    s += np.sin(2 * np.pi * 2093 * tt) * np.exp(-tt / 0.06) * 0.2
    save("SFX_Pickup", s, 0.6)


def ui_click():
    d = 0.1
    tt = t(d)
    s = np.sin(2 * np.pi * 1200 * tt) * np.exp(-tt / 0.015) + 0.5 * bp(noise(d), 2000, 6000) * env(d, 0.001, 0.01)
    save("SFX_UI_Click", s, 0.5)


if __name__ == "__main__":
    for i in range(3):
        sword_swing(i)
    sword_heavy(); sword_hit(); reaction()
    for i in range(3):
        footstep(i)
    jump(); land(); dash(); player_hurt(); swap()
    for i in range(2):
        hoof(i)
    horse_mount(); neigh()
    enemy_attack(); enemy_death(); pickup(); ui_click()
    print("done:", len([f for f in os.listdir(OUT) if f.endswith('.wav')]), "files")
