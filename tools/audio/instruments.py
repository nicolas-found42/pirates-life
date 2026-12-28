"""The band. Every note is worked out from how the instrument makes its sound.
All voices return one mono note, starting at sample 0."""
import functools

import numpy as np

from dsp import (SR, TAU, bandpass, bell_eq, decay, fade, highpass, lowpass, metal, secs, smooth_random,
                 times, wood)

TABLE = 4096


def hz(midi):
    return 440 * 2 ** ((midi - 69) / 12)


@functools.lru_cache(4096)
def _table(amps):
    k = np.arange(1, len(amps) + 1)
    x = np.arange(TABLE + 1) / TABLE
    # Fixed scattered phases keep the wave from being all spike.
    phase = 2.4 * k * k % TAU
    y = (np.array(amps)[:, None] * np.sin(TAU * k[:, None] * x + phase[:, None])).sum(0)
    return y / np.sqrt((y ** 2).mean())


def wave(f, shape, top=11000):
    """A steady tone following the pitch curve f; shape(k, hz) is the strength of
    each harmonic."""
    # To the nearest semitone, so notes of one pitch share a table.
    f0 = hz(np.ceil(69 + 12 * np.log2(float(np.max(f)) / 440)))
    k = np.arange(1, max(2, int(top / f0)) + 1)
    table = _table(tuple(np.round(shape(k, k * f0), 5)))
    ph = np.cumsum(f) / SR % 1 * TABLE
    i = ph.astype(int)
    return table[i] + (table[i + 1] - table[i]) * (ph - i)


def envelope(n, attack, release, r=None):
    a, b = secs(attack), secs(release)
    e = np.ones(n)
    a, b = min(a, n // 2), min(b, n // 2)
    e[:a] = np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    e[n - b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    return e


def bend(n, midi, cents):
    return hz(midi) * 2 ** (cents / 1200)


# --- Plucked --------------------------------------------------------------

def pluck(midi, dur, vel, r, gut=True):
    """A pair of strings, plucked: each overtone dies at its own speed."""
    f0 = hz(midi)
    full = (2.4 if gut else 3.4) * (220 / f0) ** .45
    dark, stiff = (1300, 6e-5) if gut else (3000, 9e-5)
    n = secs(min(dur + .18, full))
    t = times(n)
    where = r.uniform(.14, .2)
    out = np.zeros(n)
    for detune in (-1, 1):
        f = f0 * 2 ** (detune * r.uniform(.6, 1.6) / 1200)
        k = np.arange(1, int(min(9000, 24 * f0) / f0) + 1)
        fk = k * f * np.sqrt(1 + stiff * k * k)
        amp = np.sin(np.pi * k * where) / k * np.exp(-fk / ((1500 if gut else 3600) * (.45 + vel)))
        t60 = full / (1 + (fk / dark) ** 1.2)
        for i in range(len(k)):
            m = min(n, secs(t60[i]) + 1)
            out[:m] += amp[i] * np.exp(-6.908 * t[:m] / t60[i]) * np.sin(TAU * fk[i] * t[:m])
    tick = bandpass(r.normal(size=secs(.012)), 900, 4000) * np.linspace(1, 0, secs(.012)) ** 2
    out[:len(tick)] += tick * .10 * vel
    out *= np.minimum(1, t / .0012)
    return fade(out, 0, min(.16, n / SR / 3)) * vel


def cittern(midi, dur, vel, r):
    return pluck(midi, dur, vel, r, gut=False)


# --- Blown and bowed ------------------------------------------------------

def reed(midi, dur, vel, r):
    """Concertina: two brass reeds a hair apart, pushed by uneven bellows."""
    n = secs(dur + .07)
    push = 1 + .05 * smooth_random(n, r, 3, False)
    e = envelope(n, .035 + .03 * (1 - vel), .07) * push * (.9 + .1 * np.sin(np.pi * np.arange(n) / n))
    cut = 1700 + 2300 * vel
    shape = lambda k, f: k ** -.55 * np.exp(-f / cut) * (1 + .7 * np.exp(-((f - 1350) / 600) ** 2)) * np.where(k % 2, 1, .75)
    x = sum(wave(bend(n, midi, d + 4 * (e - 1)), shape) for d in (-1.6, 1.9))
    puff = bandpass(r.normal(size=n), 1500, 5000) * .012
    return (x + puff) * e * vel * .5


def _bowed(midi, dur, vel, r, attack, release, vibrato, dark, players=1, spread=0.0, hair=.03):
    n = secs(dur + release)
    t = times(n)
    out = np.zeros(n)
    for _ in range(players):
        rate = r.uniform(5.1, 5.9)
        vib = vibrato * np.clip((t - .16) / .3, 0, 1) * np.sin(TAU * rate * t + r.uniform(0, 6))
        slide = -r.uniform(8, 22) * np.exp(-t / .025)
        f = bend(n, midi, vib + slide + r.normal(0, spread) + 1.2 * smooth_random(n, r, 4, False))
        x = wave(f, lambda k, h: k ** -.95 * np.exp(-h / dark))
        lag = secs(r.uniform(0, .012)) if players > 1 else 0
        out += np.roll(x, lag) / np.sqrt(players)
    e = envelope(n, attack, release)
    grain = bandpass(r.normal(size=n), 1200, 5200) * (hair + .12 * np.exp(-t / .03))
    return out, grain, e


def fiddle(midi, dur, vel, r):
    x, grain, e = _bowed(midi, dur, vel, r, .055 - .025 * vel, .07, 11, 2600 + 2200 * vel)
    n = len(x)
    swell = 1 + (.22 * np.sin(np.pi * np.arange(n) / n) if dur > .4 else 0)
    return (x + grain) * e * swell * vel


def fiddles(midi, dur, vel, r):
    x, grain, e = _bowed(midi, dur, vel, r, .05, .1, 13, 2400 + 2000 * vel, 4, 4)
    return (x + grain) * e * vel


def cello(midi, dur, vel, r):
    x, grain, e = _bowed(midi, dur, vel, r, .08, .12, 9, 1100 + 900 * vel, 2, 3)
    n = len(x)
    return (x + grain * .6) * e * (.85 + .3 * np.sin(np.pi * np.arange(n) / n)) * vel


def low_strings(midi, dur, vel, r):
    """Cellos and a bass digging in: short, with a bite at the front."""
    x, grain, e = _bowed(midi, dur, vel, r, .012, .06, 0, 900 + 1500 * vel, 3, 5, .05)
    t = times(len(x))
    return (x + grain * 1.4) * e * (.45 + .55 * np.exp(-t / .13)) * vel


def fiddle_body(x):
    for f, g, q in ((280, 4, 3), (480, 5, 3), (900, -3, 1.5), (2500, 5, 1.2)):
        x = bell_eq(x, f, g, q)
    return lowpass(highpass(x, 180), 6500)


def cello_body(x):
    for f, g, q in ((105, 4, 2.5), (220, 4, 2.5), (600, -3, 1.2), (1500, 3, 1.2)):
        x = bell_eq(x, f, g, q)
    return lowpass(highpass(x, 45), 4000)


def lute_body(x):
    for f, g, q in ((115, 4, 3), (230, 4, 3), (410, 3, 3), (1100, 1.5, 1)):
        x = bell_eq(x, f, g, q)
    return highpass(x, 60)


def horn(midi, dur, vel, r, players=1):
    """Brass: the harder the player blows, the more overtones appear."""
    n = secs(dur + .12)
    t = times(n)
    out = np.zeros(n)
    for _ in range(players):
        e = envelope(n, r.uniform(.035, .055) + .03 * (1 - vel), .12)
        blow = e * vel * (.82 + .3 * np.exp(-t / .12) + .1 * np.sin(np.pi * np.arange(n) / n))
        f = bend(n, midi, -35 * np.exp(-t / .03) + r.normal(0, 2.5) * (players > 1) + 1.5 * smooth_random(n, r, 5, False))
        levels = [wave(f, lambda k, h, c=c: np.exp(-(k - 1) / c) * np.exp(-h / 5200), 9000) for c in (1.3, 3, 7)]
        b = np.clip(blow, 0, 1) * 2
        x = levels[0] * np.clip(1 - b, 0, 1) + levels[1] * (1 - np.abs(b - 1)) + levels[2] * np.clip(b - 1, 0, 1)
        out += x * blow / np.sqrt(players)
    return out


def brass(midi, dur, vel, r):
    return horn(midi, dur, vel, r, 3)


def brass_body(x):
    return bell_eq(bell_eq(x, 1400, 5, 1), 180, -2, 1)


# --- Struck ---------------------------------------------------------------

SKIN = np.array([1, 1.59, 2.14, 2.30, 2.65, 2.92, 3.5, 3.6])


def skin(r, f0, t60, dur, drop=.18, bright=.6, click=(1200, 3500), click_level=.25):
    n = secs(dur)
    t = times(n)
    ph = TAU * f0 * (t + drop * .035 * (1 - np.exp(-t / .035)))
    x = sum(bright ** i * r.uniform(.7, 1.1) * np.sin(m * ph) * decay(t, t60 / m ** .7) for i, m in enumerate(SKIN))
    slap = bandpass(r.normal(size=n), *click) * decay(t, .03) * click_level * 3
    air = lowpass(r.normal(size=n), 500) * decay(t, .09) * .8
    return fade((x + slap + air) * np.minimum(1, t / .0008), 0, .03)


def dum(r):
    return np.tanh(skin(r, r.uniform(80, 83), .55, .6, .2, .5, (600, 2200), .12) * .9)


def tek(r):
    return skin(r, r.uniform(182, 192), .16, .25, .08, .8, (1300, 3600), .3) * .6


def ka(r):
    return skin(r, r.uniform(205, 222), .09, .16, .05, .8, (1800, 4800), .3) * .4


def great(r):
    """The deep war drum."""
    return np.tanh(skin(r, r.uniform(57, 59), 1.1, 1.3, .35, .55, (400, 1600), .16) * 1.5) * .9


def snare(r):
    n = secs(.32)
    t = times(n)
    head = skin(r, r.uniform(176, 184), .14, .32, .1, .7, (1500, 5000), .2)
    wires = bandpass(r.normal(size=n), 1500, 8000) * decay(t, .17) * (1 - .6 * np.exp(-t / .003))
    return head * .55 + wires * .85


def shaker(r):
    n = secs(.09)
    t = times(n)
    return bandpass(r.normal(size=n), 4200, 9500) * np.sin(np.pi * np.minimum(1, t / .085) ** .55) ** 2


def jingle(r):
    x = metal(r, .22, 4300, .16, .92, 8, (1.06, 1.2))
    return x / np.abs(x).max() * .5 + np.pad(shaker(r), (0, len(x) - secs(.09))) * .3


def stomp(r):
    x = wood(r, .28, r.uniform(72, 80), .16, .6, 10)
    return x / np.abs(x).max() + np.pad(wood(r, .1, 330, .04, .8), (0, secs(.28) - secs(.1))) * .2


DRUMS = {f.__name__: f for f in (dum, tek, ka, great, snare, shaker, jingle, stomp)}
