"""Synthesises every game sound. Rules from the user: nothing squeaky, ever; and nothing muffled.
Usage: python tools/art/make_sfx.py assets/audio     (needs numpy and scipy)
The CUES, one for each pickup and buff, are written as cue_<name>.wav. New ones go at the end: all sounds share one
random generator, so anything earlier would change every sound after it.

step.wav is not made here: it is the soft "hit" of the first version (Roblox repository, commit 5b696af).

A squeak is a high *pitch*, or one that rises. A crack is high *noise*, which has no pitch, and it is what makes a gun
sound close and hard. So the combat sounds keep their noise up to 14 kHz, and their pitches low and falling. The checks
at the end fail the build if a sound has a high pitch in it, or if a combat sound starts slowly or loses its crack.
"""
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfiltfilt

RATE = 44100
rng = np.random.default_rng(7)


def t(sec):
    return np.arange(int(sec * RATE)) / RATE


def drop(sec, start, end, fall=18.0):
    """A tone that falls from start to end Hz and dies away."""
    x = t(sec)
    hz = end + (start - end) * np.exp(-x * fall)
    return np.sin(2 * np.pi * np.cumsum(hz) / RATE) * np.exp(-x * 5 / sec)


def noise(sec, low, high, decay=5.0):
    x = t(sec)
    band = butter(2, [low, high], "band", fs=RATE, output="sos")
    n = sosfiltfilt(band, rng.standard_normal(len(x)))
    return n / np.abs(n).max() * np.exp(-x * decay / sec)


def breath(sec, low, high):
    return noise(sec, low, high, 0) * np.sin(np.pi * t(sec) / sec) ** 2


def mix(*layers):
    """(start second, gain, samples) layers."""
    out = np.zeros(max(int(s * RATE) + len(a) for s, _, a in layers))
    for s, gain, a in layers:
        i = int(s * RATE)
        out[i : i + len(a)] += gain * a
    return out


def tone(sec, hz, fade=0.02):
    """A steady soft medical tone: a low pitch with a little warmth, no edge."""
    x = t(sec)
    a = np.sin(2 * np.pi * hz * x) + 0.22 * np.sin(4 * np.pi * hz * x) + 0.3 * np.sin(np.pi * hz * x)
    ramp = np.clip(np.minimum(x, sec - x) / fade, 0, 1)
    return a / np.abs(a).max() * ramp


def loop(sec, *layers):
    """Endless room noise: the end is faded into the start so the seam cannot be heard."""
    a = mix(*layers)
    n, k = int(sec * RATE), len(a) - int(sec * RATE)
    fade = np.sqrt(np.linspace(0, 1, k))
    a[:k] = a[:k] * fade + a[n:] * fade[::-1]
    return a[:n]


def blast(ms):
    """The pressure wave of an explosion: one hard push and the pull after it. Shorter is sharper."""
    x = t(ms * 8 / 1000) / (ms / 1000)
    return (1 - x) * np.exp(-x)


def burst(ms, low, high):
    """Noise that is loudest at once and falls to a third every `ms` milliseconds."""
    sec = ms * 7 / 1000
    band = butter(2, [low, high], "band", fs=RATE, output="sos")
    n = sosfiltfilt(band, rng.standard_normal(int(sec * RATE) + 4000))[2000:-2000]
    # Pushed into saturation, so the noise is dense and loud instead of a few lone peaks.
    return np.tanh(n / np.abs(n).max() * 4) * np.exp(-t(sec)[: len(n)] * 1000 / ms)


def tail(sec, start, end):
    """The shot rolling through a wet cave: noise that gets darker as it dies."""
    x = t(sec)
    n = rng.standard_normal(len(x))
    parts = [sosfiltfilt(butter(2, [90, hz], "band", fs=RATE, output="sos"), n) for hz in (start, (start * end) ** 0.5, end)]
    u = x / sec
    dark = np.clip(1 - 3 * u, 0, 1) * parts[0] + np.interp(u, [0, 0.33, 0.8], [0.3, 1, 0]) * parts[1] + np.clip(u * 2, 0, 1) * parts[2]
    ramp = np.clip(x / 0.012, 0, 1)
    return dark / np.abs(dark).max() * np.exp(-x * 6 / sec) * ramp


def crumble(sec, grains, low, high):
    """Bits of membrane breaking off: many tiny knocks, fewer and fewer."""
    out = np.zeros(int(sec * RATE) + 2000)
    for at in np.sort(rng.exponential(sec / 4, grains)):
        if at < sec:
            g = burst(rng.uniform(1.5, 4), low, high) * rng.uniform(0.3, 1) * (1 - at / sec)
            i = int(at * RATE)
            out[i : i + len(g)] += g[: len(out) - i]
    return out / np.abs(out).max()


def hard(drive, *layers):
    """Pushed into saturation, which squeezes the peak and makes the whole sound louder."""
    a = mix(*layers)
    return np.tanh(a / np.abs(a).max() * drive)


BEEP = 392  # the ward's one pitch: the monitors beep on it and the flatline holds it

SOUNDS = {
    # The four guns: pressure wave, crack, chest thump, the action moving, and the cave answering.
    "gun_macrophage": hard(1.6, (0, 0.8, blast(0.5)), (0, 1, burst(13, 900, 9000)), (0, 0.55, drop(0.16, 230, 62, 34)), (0, 0.4, burst(38, 200, 2400)), (0.055, 0.12, burst(5, 1200, 5000)), (0.01, 0.4, tail(0.42, 4200, 500))),
    "gun_neutrophil": hard(1.5, (0, 0.8, blast(0.25)), (0, 1, burst(8, 1400, 12000)), (0, 0.45, drop(0.09, 280, 95, 48)), (0, 0.35, burst(20, 350, 3200)), (0.03, 0.14, burst(4, 1500, 6000)), (0.008, 0.26, tail(0.2, 5000, 800))),
    "gun_bcell": hard(1.8, (0, 1, blast(0.2)), (0, 1.1, burst(15, 1600, 14000)), (0, 0.6, drop(0.24, 210, 50, 26)), (0, 0.5, burst(55, 250, 3800)), (0.17, 0.07, burst(6, 1000, 4500)), (0.26, 0.08, burst(7, 800, 4000)), (0.012, 0.6, tail(0.95, 5200, 380))),
    "gun_nkt": hard(2, (0, 1, blast(0.7)), (0, 1.1, burst(22, 700, 10000)), (0.007, 0.6, burst(18, 900, 9000)), (0, 0.75, drop(0.28, 170, 44, 22)), (0, 0.6, burst(60, 140, 2000)), (0.012, 0.6, tail(0.6, 3600, 350))),
    # The level 9 guns: a deep cough, a hissing jet, a dry fast crack, and two shells at once.
    "gun_macrophage_mortar": hard(1.8, (0, 1, blast(1.1)), (0, 0.9, burst(16, 500, 6500)), (0, 0.9, drop(0.34, 150, 40, 16)), (0, 0.6, burst(70, 120, 1500)), (0.015, 0.5, tail(0.6, 2800, 300))),
    "gun_neutrophil_spray": hard(1.4, (0, 0.6, blast(0.3)), (0, 1, burst(26, 1500, 11000)), (0, 0.35, drop(0.08, 200, 90, 40)), (0, 0.4, burst(30, 300, 2600))),
    "gun_bcell_repeater": hard(1.6, (0, 0.9, blast(0.2)), (0, 1.1, burst(10, 1700, 13000)), (0, 0.5, drop(0.14, 230, 70, 36)), (0, 0.4, burst(28, 300, 3400)), (0.05, 0.1, burst(5, 1200, 5000)), (0.01, 0.35, tail(0.42, 5000, 600))),
    "gun_nkt_double": hard(2.2, (0, 1, blast(1.0)), (0, 1.1, burst(28, 600, 9500)), (0.012, 0.9, burst(26, 700, 9000)), (0, 0.95, drop(0.42, 150, 36, 15)), (0, 0.7, burst(90, 110, 1800)), (0.014, 0.8, tail(0.9, 3400, 300))),
    # Flesh being hit and burst.
    "hit": hard(1.4, (0, 0.6, blast(0.3)), (0, 0.8, burst(5, 1000, 9000)), (0, 0.6, drop(0.09, 230, 95, 44)), (0, 0.4, burst(15, 250, 2000))),
    "weak": hard(1.6, (0, 0.8, blast(0.25)), (0, 1.1, burst(8, 1500, 12000)), (0, 0.55, drop(0.15, 300, 100, 36)), (0.03, 0.6, burst(12, 600, 6000)), (0.03, 0.35, drop(0.12, 180, 75, 30))),
    "kill": hard(1.8, (0, 0.9, blast(0.6)), (0, 1.1, burst(16, 900, 11000)), (0, 0.7, drop(0.32, 190, 46, 20)), (0.02, 0.5, burst(40, 220, 3200)), (0.035, 0.8, crumble(0.34, 34, 700, 8000)), (0.02, 0.4, tail(0.45, 3000, 400))),
    # Eating: two low swallows. The pitch only falls, so it is no bubble pop.
    "gulp": hard(1.6, (0, 0.6, blast(0.4)), (0, 0.6, burst(9, 400, 5000)), (0, 1, drop(0.15, 170, 62, 24)), (0.13, 0.9, drop(0.2, 130, 45, 20)), (0.13, 0.5, burst(12, 300, 4000)), (0.02, 0.3, breath(0.14, 250, 3500))),
    # Clonal Strike: a heavy throw with a rush of air behind it, then one deep stab for every enemy it reaches.
    "strike_cast": hard(2.0, (0, 1, blast(1.2)), (0, 0.8, burst(18, 700, 8000)), (0, 1, drop(0.42, 165, 38, 13)), (0, 0.5, burst(70, 130, 2200)), (0.02, 0.7, breath(0.4, 220, 6500)), (0.02, 0.4, tail(0.6, 3200, 300))),
    "strike_hit": hard(2.0, (0, 1, blast(0.5)), (0, 1.1, burst(12, 1100, 11000)), (0, 0.9, drop(0.3, 220, 44, 20)), (0.028, 0.8, burst(20, 500, 6000)), (0.028, 0.6, drop(0.22, 130, 40, 20)), (0.05, 0.6, crumble(0.3, 26, 600, 7000)), (0.015, 0.35, tail(0.4, 3000, 350))),
    "whoosh": mix((0, 1, breath(0.24, 160, 600)), (0, 0.6, breath(0.24, 600, 6000))),
    "land": hard(1.3, (0, 0.5, blast(0.8)), (0, 0.7, drop(0.17, 135, 50, 28)), (0, 0.6, burst(9, 500, 5000)), (0.01, 0.3, crumble(0.12, 10, 500, 5000))),
    "reload": hard(1.3, (0, 0.5, blast(0.25)), (0, 0.8, burst(5, 1200, 8000)), (0, 0.4, drop(0.06, 230, 120, 50)), (0.17, 0.7, blast(0.3)), (0.17, 1, burst(8, 900, 9000)), (0.17, 0.6, drop(0.1, 180, 85, 38))),
    "hook": hard(1.5, (0, 0.8, blast(0.4)), (0, 1, burst(9, 900, 9000)), (0, 0.55, drop(0.15, 200, 70, 28)), (0.02, 0.5, breath(0.34, 250, 5000))),
    # The organ taking damage: big, low and close.
    "organ_heart": hard(2, (0, 1, drop(0.26, 105, 44, 16)), (0, 0.4, burst(12, 250, 4000)), (0.2, 0.8, drop(0.28, 86, 38, 16)), (0.2, 0.3, burst(12, 200, 3000))),
    "organ_lungs": hard(1.8, (0, 0.9, breath(0.6, 160, 3500)), (0, 0.8, drop(0.3, 100, 45, 12)), (0, 0.4, burst(14, 300, 5000))),
    "organ_liver": hard(2, (0, 1, drop(0.42, 112, 38, 9)), (0, 0.6, burst(16, 250, 4000)), (0.02, 0.4, crumble(0.4, 24, 250, 3000))),
    # The lobby. Beeps stay low and soft; the flatline is two last beats and then the held tone.
    "beep": tone(0.13, BEEP, 0.025),
    "chime": mix((0, 1, tone(0.5, 330, 0.12)), (0.42, 0.9, tone(0.8, 262, 0.2))),
    "vent": mix((0, 1, breath(1.5, 180, 700)), (1.7, 0.7, breath(1.9, 120, 420)), (1.55, 0.35, drop(0.12, 120, 70, 20))),
    "room": loop(12, (0, 0.5, noise(14, 70, 240, 0)), (0, 0.22, tone(14, 60, 0.5)), (0, 0.12, noise(14, 300, 900, 0))),
    # The theatre outside the body. The game muffles these and plays them from above. The charge swells, it never rises.
    "alarm": mix(*[(at, 1, tone(0.15, BEEP, 0.025)) for at in (0, 0.22, 0.44, 0.84, 1.06)]),
    "charge": tone(2.2, 98, 0.1) * np.linspace(0.15, 1, int(2.2 * RATE)) ** 2 * (1 + 0.35 * np.sin(2 * np.pi * 14 * t(2.2))),
    "shock": hard(2, (0, 1, blast(1.2)), (0, 0.8, burst(30, 200, 3000)), (0, 1, drop(0.4, 140, 38, 14)), (0.16, 0.5, drop(0.3, 95, 45, 16)), (0.18, 0.35, burst(40, 200, 2500))),
    # Your own heart when you are nearly dead: felt more than heard.
    "pulse": mix((0, 1, drop(0.24, 78, 42, 16)), (0.21, 0.7, drop(0.26, 68, 38, 15))),
    "flatline": mix((0, 0.8, tone(0.13, BEEP, 0.025)), (1.0, 0.7, tone(0.13, BEEP, 0.025)), (2.3, 0.9, tone(4.6, BEEP, 0.03) * np.minimum(1, (4.6 - t(4.6)) / 2.2))),
}


def note(hz, sec=0.26):
    """A soft mallet on something hollow: a coin's gesture, but far below a coin's pitch."""
    x = t(sec)
    a = np.sin(2 * np.pi * hz * x) + 0.18 * np.sin(4 * np.pi * hz * x) * np.exp(-x * 14) + 0.35 * np.sin(np.pi * hz * x)
    return a / np.abs(a).max() * np.exp(-x * 5.5 / sec)


def click(ms=4, low=1300, high=9000):
    return 1.7 * burst(ms, low, high)


def swell(sec, *hz):
    """A chord that opens like a chest filling with air."""
    x = t(sec)
    a = sum(np.sin(2 * np.pi * h * x + i) for i, h in enumerate(hz))
    return a / np.abs(a).max() * np.sin(np.pi * np.clip(x / sec, 0, 1) ** 0.6) ** 1.5


def purr(sec, hz, rate, low, high):
    """A tone and its breath, chopped up: a growl when slow, an engine when fast."""
    x = t(sec)
    chop = 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * rate * x)) * np.minimum(1, np.abs(np.sin(2 * np.pi * rate * x)) * 4)
    return (np.sin(2 * np.pi * hz * x) + 0.8 * noise(sec, low, high, 0)) * chop * np.exp(-x * 3.5 / sec)


# One for each pickup and buff. Notes climb when you gain something and stay on one pitch when something gets ready.
CUES = {
    # Being hit: a fist on a heavy sack, close by.
    "hurt": mix((0, 1, drop(0.32, 130, 42, 20)), (0, 0.8, burst(22, 200, 4500)), (0.015, 0.7, noise(0.2, 60, 700, 6)), (0, 0.5, drop(0.18, 70, 34, 10))),
    # Things you pick up or get back.
    "antigen_tag": mix((0, 0.7, click(3)), (0, 1, note(294, 0.16)), (0.075, 0.6, click(3)), (0.075, 1.1, note(440, 0.34)), (0.09, 0.35, burst(9, 500, 4000))),
    "recycle": mix((0, 0.5, click(4)), (0, 0.8, breath(0.18, 300, 5000)), (0.12, 0.7, click(4)), (0.12, 1, note(392, 0.16)), (0.22, 1, note(262, 0.3))),
    "opsonin_shield": mix((0, 1, click(6, 1500, 11000)), (0, 0.9, note(220, 0.3)), (0, 0.6, note(330, 0.22))),
    "rapid_phagocytosis": mix(*[(i * 0.045, 0.9, click(4)) for i in range(4)], (0.18, 1, note(196, 0.28)), (0.18, 0.6, click(6, 900, 7000))),
    "memory_recall": mix((0, 0.6, click(3)), (0, 0.9, note(262, 0.14)), (0.09, 0.6, click(3)), (0.09, 0.9, note(262, 0.14)), (0.18, 0.7, click(5)), (0.18, 1.1, note(392, 0.36))),
    "hook_reload": mix(*[layer for at in (0, 0.13) for layer in ((at, 1, click(7, 900, 8000)), (at, 1, drop(0.12, 190, 90, 34)))], (0.13, 0.5, note(175, 0.26))),
    "body_check": mix((0, 1, drop(0.2, 150, 48, 24)), (0, 0.8, burst(14, 400, 6000)), *[(0.09 + i * 0.03, 0.6, click(3, 1500, 9000)) for i in range(5)]),
    "evasive_reload": mix((0, 0.8, breath(0.16, 300, 6500)), (0.11, 1, click(6, 1000, 9000)), (0.11, 0.9, drop(0.12, 220, 100, 36)), (0.0, 0.5, click(3))),
    "vortex_engulf": mix((0, 1, blast(1.4)), (0, 0.9, burst(16, 500, 7000)), (0, 1.2, drop(0.45, 150, 36, 12)), (0.03, 0.9, breath(0.5, 180, 5000))),  # a wave now, not a pickup
    "cytokine_echo": mix((0, 1, blast(0.9)), (0, 1, burst(20, 700, 9000)), (0, 1.1, purr(0.55, 98, 38, 300, 6000)), (0, 0.9, drop(0.4, 190, 52, 14))),
    "trap_jump": mix((0, 0.8, click(6, 900, 9000)), (0, 0.9, drop(0.2, 120, 60, 12)), (0.05, 0.9, breath(0.3, 300, 6500)), (0.1, 1, note(220, 0.16)), (0.19, 1.1, note(330, 0.36))),
    "wall_hunter": mix((0, 1, click(5, 900, 7000)), (0, 0.8, drop(0.09, 210, 120, 40))),
    "airborne": mix((0, 0.5, click(3)), (0, 0.9, breath(0.22, 350, 6000)), (0.06, 1, note(349, 0.24))),
    # Health.
    "blood_tether": mix((0, 1, drop(0.18, 95, 48, 20)), (0, 0.45, click(4)), (0.13, 0.8, drop(0.18, 85, 45, 20)), (0.13, 0.9, note(220, 0.2)), (0.22, 1, note(294, 0.34)), (0.22, 0.4, click(3))),
    "adrenal_siphon": mix((0, 0.6, breath(0.09, 400, 5000)), (0.03, 0.7, click(3)), (0.03, 1, note(330, 0.14))),
    "tissue_graft": mix((0, 0.9, burst(16, 300, 5000)), (0, 0.8, drop(0.16, 140, 60, 26)), (0.05, 1, note(196, 0.4)), (0.05, 0.7, note(294, 0.4))),
    # The hit an extra skin takes, and getting that skin.
    "flesh_shield": mix((0, 0.8, burst(18, 300, 5500)), (0, 1, drop(0.2, 130, 62, 20)), (0.07, 0.7, burst(12, 500, 6000)), (0.07, 0.7, note(147, 0.28))),
    "flesh_shield_block": mix((0, 1, blast(0.9)), (0, 1, drop(0.32, 160, 42, 16)), (0, 0.9, burst(10, 1000, 10000)), (0.02, 0.6, crumble(0.22, 20, 500, 7000))),
    # Your ability comes back.
    "germinal_poise": mix((0, 0.6, click(3)), (0, 1, note(392, 0.3)), (0.06, 0.8, note(294, 0.4))),
    "repair_conduit": mix((0, 0.7, click(4)), (0, 1, purr(0.3, 110, 26, 500, 5000)), (0.2, 0.8, note(220, 0.24))),
    "most_wanted": mix((0, 0.7, click(4)), (0, 1, note(196, 0.16)), (0.1, 0.6, click(4)), (0.1, 1, note(262, 0.16)), (0.2, 0.8, click(6)), (0.2, 1.2, note(392, 0.46)), (0.2, 0.7, note(196, 0.46))),
    # Buffs that start or grow.
    "rally": mix((0, 0.5, click(5)), (0, 0.6, drop(0.3, 130, 60, 14)), (0, 1.1, swell(0.75, 131, 196, 262)), (0, 0.55, breath(0.6, 250, 5000))),
    "engulfment_dash": mix((0, 0.8, burst(8, 500, 6000)), (0, 0.8, drop(0.1, 140, 70, 34)), (0.09, 0.8, burst(8, 500, 6000)), (0.09, 1, note(262, 0.22))),
    "ligand_beacon": mix((0, 0.6, click(4)), (0, 1, note(330, 0.3)), (0.2, 0.55, note(330, 0.3)), (0.4, 0.3, note(330, 0.3)), (0, 0.6, drop(0.3, 110, 55, 14))),
    "giant_cell": mix((0, 0.5, burst(10, 400, 6000)), (0, 1, purr(0.36, 72, 17, 200, 3000)), (0, 0.8, drop(0.34, 120, 52, 10))),
    "combo_chamber": mix((0, 1, click(5, 900, 8000)), (0, 0.7, drop(0.08, 220, 120, 40)), (0.07, 1.1, click(6, 1200, 10000)), (0.07, 0.9, drop(0.12, 260, 120, 34))),
    "bloodlust_momentum": mix(*[layer for i in range(4) for layer in ((i * 0.085, 0.7 + i * 0.12, drop(0.16, 110 + i * 14, 50, 22)), (i * 0.085, 0.5, click(4)))], (0.255, 0.8, purr(0.36, 98, 22, 400, 6000))),
    "second_wind": mix((0, 0.5, click(3)), (0, 1, breath(0.4, 300, 6500)), (0.16, 0.8, swell(0.4, 175, 262))),
    "affinity_maturation": mix((0, 0.6, click(3, 1500, 9000)), (0, 1, note(415, 0.24))),
    "untouched_focus": mix((0, 0.45, click(3)), (0, 0.9, swell(0.55, 165, 247, 330)), (0.02, 0.5, note(165, 0.5))),
    "held_breath": mix((0, 0.7, breath(0.2, 250, 3500)), (0.15, 1, click(4, 1500, 11000)), (0.15, 1, note(175, 0.26)), (0, 0.4, click(3))),
    "savage_momentum": mix((0, 0.8, burst(12, 700, 9000)), (0, 1.1, purr(0.42, 88, 31, 300, 4500)), (0, 0.5, drop(0.3, 170, 70, 12))),
    "meat_grinder": mix(*[(i * 0.028, 0.8 - i * 0.07, click(4, 700, 8000)) for i in range(7)], (0, 0.9, purr(0.26, 130, 36, 300, 4000))),
    "tight_choke": mix((0, 0.8, click(5, 1100, 9000)), (0, 0.9, drop(0.14, 300, 130, 26)), (0.08, 0.7, click(3, 1700, 10000))),
    "chemotaxis": mix((0, 0.5, click(3)), (0, 0.9, breath(0.1, 500, 6000)), (0.13, 0.9, breath(0.13, 500, 6000)), (0.13, 0.5, note(247, 0.2))),
    # Ultimates that change you or the fight for a while.
    "fever": mix((0, 1, blast(1.4)), (0, 1, drop(0.6, 130, 40, 7)), (0, 0.8, burst(40, 200, 5000)), (0.05, 1, crumble(0.9, 90, 500, 6000)), (0.05, 0.8, swell(1.0, 110, 131, 165))),
    "regenerate": mix((0, 0.5, click(5)), (0, 0.8, drop(0.3, 90, 45, 14)), (0.22, 0.8, drop(0.3, 90, 45, 14)), (0.1, 1.2, swell(1.2, 131, 196, 262, 330)), (0.1, 0.4, breath(1.0, 250, 4000))),
    "overdrive": mix((0, 1, blast(1.0)), (0, 0.9, burst(18, 600, 9000)), (0, 1.2, purr(0.9, 65, 24, 200, 5000)), (0.3, 0.8, drop(0.4, 150, 60, 9))),
    "antibody_storm": mix((0, 0.9, blast(0.6)), *[(i * 0.05, 0.55 + 0.05 * i, click(5, 1200, 10000)) for i in range(9)], (0, 1, swell(0.8, 147, 220, 294)), (0, 0.7, breath(0.6, 300, 6500))),
    "perfect_match": mix((0, 0.6, click(4)), (0, 1, note(220, 0.5)), (0.12, 0.6, click(4)), (0.12, 1, note(330, 0.5)), (0.24, 0.7, click(4)), (0.24, 1.1, note(440, 0.8)), (0.24, 0.8, note(110, 0.8))),
    "rip_cord": mix(*[(i * 0.034, 0.5 + 0.05 * i, click(4, 800, 8000)) for i in range(10)], (0, 0.6, breath(0.36, 300, 6000)), (0.36, 1.2, blast(0.8)), (0.36, 1, drop(0.4, 170, 46, 14)), (0.36, 0.8, burst(16, 700, 9000))),
    # New ones go to the end: they share one random generator, so anything earlier would change what follows it.
    # Objectives. A knock and two low calls when one starts; notes that climb when it is won, sink when it is lost.
    "goal_start": mix((0, 1, drop(0.4, 120, 40, 14)), (0, 0.8, burst(18, 300, 6000)), (0.02, 1, note(196, 0.3)), (0.24, 0.6, click(4)), (0.24, 1.1, note(262, 0.6)), (0.24, 0.7, note(131, 0.6))),
    "goal_won": mix((0, 0.6, click(4)), (0, 1, note(262, 0.3)), (0.12, 0.6, click(4)), (0.12, 1, note(330, 0.3)), (0.24, 0.8, click(5)), (0.24, 1.1, note(392, 0.8)), (0.24, 0.9, note(196, 0.8)), (0.24, 0.6, swell(0.8, 131, 196, 262))),
    "goal_lost": mix((0, 0.8, burst(20, 200, 4000)), (0, 1, note(220, 0.35)), (0.2, 1, note(165, 0.4)), (0.42, 1.1, note(110, 0.8)), (0.42, 0.9, drop(0.6, 95, 38, 8))),
    "wound_closed": mix((0, 1, burst(14, 250, 4500)), (0, 0.9, drop(0.18, 150, 58, 24)), (0.07, 0.8, burst(9, 500, 6000)), (0.09, 1, note(247, 0.3))),
    "cell_taken": mix((0, 0.7, burst(10, 300, 5000)), (0, 1, drop(0.14, 140, 70, 26)), (0.05, 0.9, note(233, 0.22))),
    "cell_dropped": mix((0, 1, drop(0.24, 160, 50, 18)), (0, 0.9, burst(16, 250, 5000)), (0.05, 0.5, crumble(0.2, 14, 400, 5000))),
    "cell_given": mix((0, 0.8, breath(0.2, 250, 5000)), (0, 0.5, click(3)), (0.06, 1, note(294, 0.2)), (0.14, 1, note(349, 0.45)), (0.14, 0.7, drop(0.3, 90, 48, 16))),
    "tumor_split": mix((0, 1, burst(16, 250, 4500)), (0, 1, drop(0.24, 170, 60, 14)), (0.08, 0.8, crumble(0.2, 16, 400, 6000))),
    "base_placed": mix((0, 0.9, click(4)), (0, 0.8, burst(8, 500, 6000)), (0, 1, note(262, 0.18)), (0.07, 1, note(330, 0.3)), (0, 0.7, drop(0.16, 130, 64, 24))),
    "base_wrong": mix((0, 1, burst(16, 250, 4500)), (0, 1, note(156, 0.3)), (0.02, 1, note(147, 0.34)), (0.1, 0.8, crumble(0.2, 14, 400, 5000))),
    "signal_passed": mix((0, 0.8, burst(10, 600, 8000)), (0, 0.7, crumble(0.14, 22, 700, 9000)), (0.02, 1, note(294, 0.2)), (0.09, 1, note(392, 0.36))),
    "signal_lost": mix((0, 0.8, burst(14, 300, 5000)), (0, 1, note(294, 0.22)), (0.12, 1, note(196, 0.4)), (0.12, 0.6, drop(0.4, 120, 45, 12))),
    "plaque_broken": mix((0, 1, burst(20, 300, 7000)), (0, 1, drop(0.3, 170, 45, 14)), (0.03, 1, crumble(0.4, 34, 500, 8000))),
    "pace_beat": mix((0, 1, drop(0.26, 120, 42, 16)), (0, 0.6, burst(9, 300, 4500)), (0.13, 0.7, drop(0.24, 95, 38, 16))),
}


def squish(gen, sec, deep, wet):
    """A foot pressed into wet flesh: a soft push, slime squeezed out of it, and the flesh letting go. All of it only falls.
    `deep` is the pitch of the push in Hz, `wet` how much slime there is (1 damp, 2 wet, 3 soaked)."""
    x = t(sec)

    def slime(start, end, length):
        # Noise through a band that closes, torn into grains, as slime is.
        y = t(length)
        n = gen.standard_normal(len(y))
        bands = [sosfiltfilt(butter(2, [hz * 0.6, hz * 1.5], "band", fs=RATE, output="sos"), n) for hz in (start, (start * end) ** 0.5, end)]
        u = np.linspace(0, 2, len(y))
        a = sum(b / b.std() * np.clip(1 - abs(u - i), 0, 1) for i, b in enumerate(bands))
        grains = np.interp(y, np.arange(0, length + 0.02, 0.011), gen.uniform(0.15, 1, len(np.arange(0, length + 0.02, 0.011))) ** 1.5)
        return a * grains * np.clip(y / 0.006, 0, 1) * np.exp(-y * 4 / length)

    push = np.sin(2 * np.pi * np.cumsum(deep * (0.5 + 0.5 * np.exp(-x * 22))) / RATE) * np.exp(-x * 7 / sec) * np.clip(x / 0.004, 0, 1)
    layers = [(0, 0.9, push), (0, 0.5 + 0.3 * wet, slime(2000, 420, sec * 0.55)), (sec * 0.42, 0.15 + 0.3 * wet, slime(1500, 380, sec * 0.55))]
    for _ in range(2 * wet): # bubbles that pop low and sink
        y = t(0.035)
        hz = gen.uniform(190, 330)
        layers.append((gen.uniform(0.02, sec * 0.7), gen.uniform(0.12, 0.3), np.sin(2 * np.pi * np.cumsum(hz * (0.6 + 0.4 * np.exp(-y * 60))) / RATE) * np.sin(np.pi * y / 0.035)))
    return mix(*layers)


def squishes():
    """Steps and landings, in three wetnesses to choose from. They have their own random generator, so they change nothing else."""
    for wet in (1, 2, 3):
        gen = np.random.default_rng(100 + wet)
        for i, deep in enumerate((96, 88, 104)):
            yield f"step_wet{wet}_{i}", squish(gen, 0.2 + 0.02 * wet, deep, wet)
        yield f"land_wet{wet}", mix((0, 1, squish(gen, 0.34 + 0.04 * wet, 84, wet)), (0.03, 0.7, squish(gen, 0.3, 70, wet)))


LOOPS = {"room"}
SOFT = {"beep", "chime", "vent", "room", "flatline", "alarm", "charge", "pulse"}  # the lobby stays calm: nothing above 1.8 kHz
SLOW = SOFT | {"whoosh", "organ_heart", "organ_lungs", "organ_liver", "shock"}  # no crack


def finish(name, a):
    low = butter(4, 1800 if name in SOFT else 15000, "low", fs=RATE, output="sos")
    if name in LOOPS:
        a = sosfiltfilt(low, np.tile(a, 3))[len(a) : 2 * len(a)]
        return a / np.abs(a).max() * 0.89
    a = sosfiltfilt(low, np.pad(a, (0, RATE // 50)))
    ramp = min(len(a) // 4, RATE // 60)
    # A click of a fade-in would blunt the crack, so only the calm sounds get one.
    start = 60 if name in SOFT else 4
    a[:start] *= np.linspace(0, 1, start)
    a[-ramp:] *= np.linspace(1, 0, ramp)
    a = np.tanh(a / np.abs(a).max() * 1.4)
    return a / np.abs(a).max() * 0.94


def spikes(a):
    """Slices of the sound with a high pitch in them: one that towers over its neighbours, as in a squeak."""
    size, found = 2048, 0
    pad = np.pad(a, (0, size))
    b = np.fft.rfftfreq(size, 1 / RATE)
    for i in range(0, len(a), size // 2):
        f = np.abs(np.fft.rfft(pad[i : i + size] * np.hanning(size))) ** 2
        k = np.where(b > 900)[0][f[b > 900].argmax()]
        found += f[k] > 60 * np.median(f[k - 40 : k + 40]) and f[k] > 0.05 * f.max() and f.max() > 1e-3
    return found


def check(name, a, cue=False):
    power = np.abs(np.fft.rfft(a)) ** 2
    hz = np.fft.rfftfreq(len(a), 1 / RATE)
    peak = hz[power.argmax()]
    crack = power[hz > 2000].sum() / power.sum()
    high = spikes(a)
    top = np.abs(a).max()
    attack = np.argmax(np.abs(a) > 0.7 * top) / RATE * 1000
    loud = 20 * np.log10(np.sqrt(np.mean(a[: int(0.05 * RATE)] ** 2)))
    print(f"{name:15} {len(a) / RATE:5.2f}s  loudest {peak:4.0f} Hz  above 2 kHz {crack:6.1%}  attack {attack:5.1f} ms  first 50 ms {loud:5.1f} dB  spikes {high}")
    assert peak < 450, f"{name}: loudest pitch is {peak:.0f} Hz"
    assert high < 2, f"{name}: there is a high pitch in it"
    if name in SOFT:
        assert crack < 0.01, f"{name}: too bright for the lobby"
    elif cue:
        assert np.argmax(np.abs(a) > 0.12 * top) / RATE < 0.03, f"{name}: starts late"
        assert crack > 0.008, f"{name}: muffled"
    elif "_wet" in name:
        assert crack < 0.2, f"{name}: hard as concrete"
        assert power[(hz > 300) & (hz < 3000)].sum() / power.sum() > 0.12, f"{name}: a dull thud, not wet"
    elif name not in SLOW:
        assert attack < 4, f"{name}: takes {attack:.1f} ms to hit"
        assert crack > 0.04, f"{name}: muffled"


if __name__ == "__main__":
    squeak = np.sin(2 * np.pi * np.cumsum(np.linspace(1500, 2600, 6000)) / RATE) * 0.3
    assert spikes(finish("hit", mix((0, 1, SOUNDS["kill"]), (0.1, 1, squeak)))) > 1, "the squeak check is blind"
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    for name, raw in SOUNDS.items():
        a = finish(name, raw)
        check(name, a)
        wavfile.write(out / f"{name}.wav", RATE, (a * 32767).astype(np.int16))

    for name, raw in CUES.items():
        a = finish(name, raw)
        check(name, a, True)
        wavfile.write(out / f"cue_{name}.wav", RATE, (a * 32767).astype(np.int16))

    def loud(a):
        return np.sqrt(np.mean(a[: RATE // 6] ** 2))

    wet = {name: finish(name, raw) for name, raw in squishes()}
    for name, a in wet.items():
        # A pair of feet: the steps of one wetness are equally loud. Pushed into saturation until they are.
        most = max(loud(b) for other, b in wet.items() if other[:-1] == name[:-1])
        drive = 0.1
        while name.startswith("step") and loud(a) < most * 0.97 and drive < 6:
            a = np.tanh(wet[name] * drive) / np.tanh(drive) * 0.94
            drive += 0.1
        check(name, a)
        wavfile.write(out / f"{name}.wav", RATE, (a * 32767).astype(np.int16))
