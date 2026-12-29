"""The environmental loops. Everything here is circular, so there is no seam."""
import numpy as np

from dsp import (HOP, SR, TAU, add, around, bubble, impulses, lowpass, noise, pan, reverb, rise, ring, rng, room, secs, smooth_random, tilt, times, wood)


def ctl(x):
    """Read a full-rate curve at the moments noise() asks for."""
    n = len(x)
    return x[(np.arange(len(range(0, n + HOP, HOP))) * HOP) % n][None, :]


def swells(t, length, waves):
    """Sum of waves (when, rise, fall, height) that carry on round the loop."""
    out = 0
    for at, up, down, height in waves:
        d = (t - at + length * 0.3) % length - length * 0.3
        out = out + height * np.where(d < 0, np.exp(-0.5 * (d / up) ** 2), np.exp(-np.abs(d) / down))
    return out


def spaced(r, length, count, wander=0.25):
    """Evenly spread moments, each nudged off the grid."""
    gap = length / count
    return (np.arange(count) + r.uniform(-wander, wander, count)) * gap % length


def wide(n, r, gain, shared=0.5, **kw):
    """The same noise shape for both ears, partly shared between them."""
    mid = noise(n, r, gain, **kw) if shared else 0
    a, b = np.sqrt(shared), np.sqrt(1 - shared)
    return np.stack([a * mid + b * noise(n, r, gain, **kw) for _ in range(2)])


def gurgles(n, r, moments, per, lo, hi, spread=0.5, dur=(0.03, 0.09)):
    out = np.zeros((2, n))
    for at in moments:
        for _ in range(per):
            f = np.exp(r.uniform(np.log(lo), np.log(hi)))
            b = bubble(f, r.uniform(*dur), r.uniform(0.1, 0.5)) * r.uniform(0.2, 1) * (lo / f) ** 0.4
            add(out, pan(b, r.uniform(-0.8, 0.8)), secs(at + abs(r.normal(0, spread))), wrap=True)
    return out


def creak(r, dur, rates, low, ring_time=0.09, bright=0.8, rough=0.12, body=None):
    """Timber or rope under strain: it sticks and slips, and each slip is a tiny
    knock. `rates` are slips a second, start, middle and end."""
    n = secs(dur)
    rate = np.interp(times(n), [0, dur * 0.45, dur], rates) * (1 + 0.12 * smooth_random(n, r, 5, False))
    ph = np.cumsum(np.maximum(rate, 3)) / SR
    slips = np.flatnonzero(np.diff(np.floor(ph)) > 0)
    slips = slips + r.normal(0, rough * SR / np.mean(rates), len(slips))
    keep = slips[(slips > 0) & (slips < n - 1)].astype(int)
    shape = np.sin(np.pi * np.clip(keep / n, 0, 1)) ** 0.7
    x = impulses(n, keep, shape * r.uniform(0.35, 1, len(keep)))
    y = ring(x, body if body is not None else wood(r, 0.35, low, ring_time, bright, 16))
    y *= np.sin(np.pi * np.arange(n) / n) ** 0.25
    return y / (np.abs(y).max() + 1e-9)


def sea_calm():
    r, sec = rng("sea_calm"), 26
    n = secs(sec)
    big = [(a, r.uniform(.7, 1.1), r.uniform(1.0, 1.7), r.uniform(.5, 1)) for a in spaced(r, sec, 6)]
    laps = [(a, r.uniform(.10, .2), r.uniform(.25, .5), r.uniform(.3, 1)) for a in spaced(r, sec, 15, .4)]
    bed = wide(n, r, lambda f, t: tilt(f, 380, 4.8) * rise(f, 170, 5) * (0.5 + 0.8 * swells(t, sec, big)))
    lap = wide(n, r, lambda f, t: around(f, 620, 1.0) * swells(t, sec, laps), .3) * .6
    foam = wide(n, r, lambda f, t: around(f, 2600, .9) * swells(t - .35, sec, big), .2) * .11
    return bed + lap + foam + gurgles(n, r, [w[0] for w in laps], 7, 320, 1300) * .24


def sea_storm():
    r, sec = rng("sea_storm"), 30
    n = secs(sec)
    seas = [(a, r.uniform(.8, 1.2), r.uniform(1.3, 2.2), r.uniform(.6, 1)) for a in spaced(r, sec, 6)]
    slams = [(a[0] + r.uniform(0, .3), .05, r.uniform(.5, .9), r.uniform(.5, 1)) for a in seas]
    chop = [(a, .12, r.uniform(.3, .6), r.uniform(.3, .9)) for a in spaced(r, sec, 22, .45)]
    roar = wide(n, r, lambda f, t: tilt(f, 400, 3.2) * rise(f, 55, 6) * (.5 + .8 * swells(t, sec, seas)))
    crash = wide(n, r, lambda f, t: tilt(f, 900, 3) * rise(f, 120, 3)
                 * swells(t, sec, slams) ** (1 + .12 * np.log2(np.maximum(f / 200, 1))), .4) * 1.1
    spray = wide(n, r, lambda f, t: around(f, 4200, .9) * swells(t - .25, sec, slams + seas), .1) * .22
    wash = wide(n, r, lambda f, t: around(f, 800, 1) * swells(t, sec, chop), .2) * .4
    boom = noise(n, r, lambda f, t: around(f, 65, .5) * swells(t, sec, slams)) * 1.6
    return roar + crash + spray + wash + boom


def whistle(n, r, centre, wander, width):
    """Wind singing past a rope: a narrow band that drifts in pitch."""
    f = centre * 2 ** (wander * smooth_random(n, r, .35) / 12)
    ph = np.cumsum(f) / SR
    ph *= np.round(ph[-1]) / ph[-1]
    return np.sin(TAU * ph + 0) * smooth_random(n, r, width) + np.cos(TAU * ph) * smooth_random(n, r, width)


def wind():
    """Kept steady: the game supplies the gusts by changing volume and pitch."""
    r, sec = rng("wind"), 22
    n = secs(sec)
    breath = ctl(1 + .13 * smooth_random(n, r, .5))
    air = wide(n, r, lambda f, t: around(f, 330, 1.15) * breath + .1 * around(f, 1900, 1), .3)
    ropes = np.zeros((2, n))
    for f, where, level in ((412, -.6, 1), (548, .5, .8), (731, -.2, .55), (1090, .7, .3)):
        x = whistle(n, r, f, .5, 14) * (1 + .35 * smooth_random(n, r, .4))
        ropes += pan(x, where) * level
    return air + ropes * .3


def rain():
    r, sec = rng("rain"), 16
    n = secs(sec)
    hiss = wide(n, r, lambda f, t: around(f, 5200, 1.2) + .25 * around(f, 900, 1), .1)
    drops = np.zeros((2, n))
    # On deck: many small taps, a few fat ones. On water: tiny plinks.
    for k in range(10):
        many = 110 if k < 7 else 45
        knock = (wood(r, .05, r.uniform(500, 1500), .03, .85, 8) if k < 7
                 else bubble(r.uniform(1400, 3200), .025, .3) * .6)
        knock = knock / np.abs(knock).max()
        for side in range(2):
            hits = impulses(n, r.integers(0, n, many * 8), r.exponential(.5, many * 8).clip(0, 2))
            drops[side] += ring(hits, knock, True)
    return hiss + drops * .55


def gull(r, calls, high):
    """A run of falling 'kee-ow' cries, quickest in the middle."""
    parts = []
    for i in range(calls):
        dur = r.uniform(.26, .4) * (1.25 if i == 0 else 1)
        t = times(secs(dur))
        x = t / dur
        f = high * np.interp(x, [0, .14, .45, 1], [.72, 1.12, 1.0, .62]) * r.uniform(.96, 1.04)
        ph = TAU * np.cumsum(f) / SR
        tone = sum(a * np.sin(k * ph) for k, a in ((1, .7), (2, 1), (3, .55), (4, .3), (5, .15)))
        rough = 1 + .45 * np.sin(TAU * r.uniform(48, 66) * t) * np.interp(x, [0, .3, 1], [.2, 1, .7])
        parts += [tone * rough * np.sin(np.pi * x ** .6) ** 1.3, np.zeros(secs(r.uniform(.05, .16)))]
    return lowpass(np.concatenate(parts), 4500)


def murmur(n, r, people=14):
    """Talk too far off to make out: syllables with no words in them."""
    out = np.zeros((2, n))
    t = times(n)
    for _ in range(people):
        x, at = np.zeros(n), r.uniform(0, 3)
        f0 = r.choice([r.uniform(95, 140), r.uniform(170, 230)])
        while at < n / SR - .5:
            if r.random() < .18:
                at += r.uniform(.6, 2.6)
                continue
            dur = r.uniform(.11, .26)
            tt = t[:secs(dur)]
            ph = np.cumsum(f0 * r.uniform(.88, 1.18) * (1 - .12 * tt / dur)) / SR
            one, two = r.choice([(300, 900), (450, 1100), (600, 1300), (400, 1800), (650, 1050)])
            s = sum(np.sin(TAU * k * ph) * (around(k * f0, one, .3) + .4 * around(k * f0, two, .22)) for k in range(1, 12))
            add(x, s * np.sin(np.pi * tt / dur) ** .8, secs(at), r.uniform(.4, 1))
            at += dur * r.uniform(.85, 1.3)
        out += pan(x, r.uniform(-.8, .8)) * r.uniform(.5, 1)
    return out


def harbour():
    r, sec = rng("harbour"), 30
    n = secs(sec)
    quay = room("quay", 1.5, 2500, ((.03, .5), (.055, .4), (.09, .3)), .015)
    laps = [(a, .07, r.uniform(.18, .4), r.uniform(.3, 1)) for a in spaced(r, sec, 21, .45)]
    water = wide(n, r, lambda f, t: tilt(f, 420, 6) * rise(f, 240, 5) * .42
                 + around(f, 850, .9) * swells(t, sec, laps) * .75, .3)
    water += gurgles(n, r, [w[0] for w in laps], 6, 420, 1700, .25) * .22
    far = murmur(n, r) * .05
    for at in (3.1, 3.65, 4.2, 4.78, 16.4, 16.93, 17.5, 18.04, 18.6):  # a carpenter at work
        add(far, pan(wood(r, .3, 640, .09, .8), .55), secs(at + r.normal(0, .015)), .16, True)
    for at in (8.6, 22.7):  # a cask set down
        add(far, pan(wood(r, .5, 150, .16, .7), -.6), secs(at), .4, True)
    for at in (11.9, 26.2):  # a block hauled round
        add(far, pan(creak(r, .8, (22, 38, 30), 700, .04), -.3), secs(at), .12, True)
    return water * .5 + far * 1.5 + reverb(far, quay, True) * 1.2


def coastal_birds():
    r, n = rng("headland"), secs(30)
    far = wide(n, r, lambda f, t: around(f, 1600, .8), .2) * .065
    for at, calls, high, where, level in ((1.2, 5, 1020, -.7, .3), (9.6, 3, 1180, .6, .2), (13.8, 6, 960, .1, .26),
                                          (20.1, 2, 1110, -.4, .2), (24.4, 4, 1240, .8, .17)):
        add(far, pan(gull(r, calls, high), where), secs(at), level, True)
    return far


def bow_wash():
    r, sec = rng("bow"), 14
    n = secs(sec)
    laps = [(at, .10, .34, r.uniform(.3, 1)) for at in spaced(r, sec, 17, .35)]
    water = wide(n, r, lambda f, t: around(f, 1100, 1.4) * (.25 + swells(t, sec, laps)), .3)
    return water + gurgles(n, r, [at for at, *_ in laps], 11, 310, 2200, .18) * .28


def hull_creak():
    r, sec = rng("hull_creak"), 28
    n = secs(sec)
    hold = room("hold", .5, 1800, ((.007, .5), (.013, .5), (.021, .3)))
    roll = [(a, 1.0, 1.4, 1) for a in np.arange(5) * sec / 5]
    hush = wide(n, r, lambda f, t: tilt(f, 220, 6) * rise(f, 120, 5) * (.6 + .5 * swells(t, sec, roll)), .5)
    x = np.zeros((2, n))
    # The hull works as she rolls, so the creaks gather around each roll.
    for i, (at, *_) in enumerate(roll):
        for _ in range(3):
            a = creak(r, r.uniform(.5, 1.5), r.uniform(14, 30) * np.array([.7, 1.3, .8]), r.uniform(170, 300), .1, .82)
            add(x, pan(a, r.uniform(-.7, .7)), secs(at + r.normal(.2, .9)), r.uniform(.35, .9), True)
        rope = creak(r, r.uniform(.5, 1.0), r.uniform(60, 120) * np.array([.8, 1.2, 1]), r.uniform(700, 1100), .025, .85)
        add(x, pan(rope, r.uniform(-.8, .8)), secs(at + 1.4 + r.normal(0, .5)), .22, True)
        knock = wood(r, .4, r.uniform(110, 190), .14, .6)
        add(x, pan(knock, r.uniform(-.5, .5)), secs(at + r.uniform(1.5, 3.8)), .3, True)
    return hush * .06 + x * .55 + reverb(x, hold, True) * .45


def shoal_surf():
    """A warning: quick, bright breakers that hiss back over rock."""
    r, sec = rng("shoal_surf"), 18
    n = secs(sec)
    hits = spaced(r, sec, 6, .12)
    breaks = [(a, .16, r.uniform(.5, .75), r.uniform(.75, 1)) for a in hits]
    drags = [((a + 1.15) % sec, .45, .55, r.uniform(.5, .9)) for a in hits]
    seethe = wide(n, r, lambda f, t: around(f, 3300, 1.1) * .25 + tilt(f, 500, 4) * rise(f, 200, 6) * .1, .1)
    crash = wide(n, r, lambda f, t: around(f, 1700, 1.6) * swells(t, sec, breaks), .3) * 1.3
    hiss = wide(n, r, lambda f, t: around(f, 5600, .8) * swells(t - .15, sec, breaks), .1) * .6
    drag = wide(n, r, lambda f, t: around(f, 2600, .6) * swells(t, sec, drags), .1)
    grit = 1 + .5 * smooth_random(n, r, 45)
    thump = noise(n, r, lambda f, t: around(f, 95, .5) * swells(t, sec, [(a, .06, .22, h) for a, _, _, h in breaks]))
    return seethe + crash + hiss + drag * grit * .5 + thump * .9


LOOPS = {f.__name__: f for f in (sea_calm, sea_storm, wind, rain, harbour, hull_creak, shoal_surf, coastal_birds, bow_wash)}
