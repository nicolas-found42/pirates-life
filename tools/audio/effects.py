"""The one-shots. Each returns mono sound; build.py sets the peak level."""
import numpy as np

import instruments as band
from ambience import creak
from dsp import (SR, TAU, add, around, bandpass, bubble, decay, fade, highpass, hump, impulses, metal, modes,
                 noise, reverb, rise, ring, room, secs, smooth_random, tilt, times, wood)

HORN_A, HORN_D = 69, 74


def canvas(n, r, moments, heavy=1.0):
    """Sails flapping: a soft crack at each beat, then a flutter of cloth."""
    out = np.zeros(n)
    for at, v in moments:
        d = secs(.16)
        t = times(d)
        flap = noise(d, r, lambda f, t: tilt(f, 420, 4) * rise(f, 90, 6) * decay(t, .10 * (500 / f) ** .3)
                     * np.minimum(1, t / .006), hi=9000)
        flap += .5 * np.sin(TAU * (115 * t - 160 * t * t)) * decay(t, .11) * heavy
        add(out, fade(flap, 0, .03), secs(at), v)
    return out


def splinters(n, r, count, start, spread, low=700, high=3800):
    """Bits of timber breaking off and landing, thinning out."""
    out = np.zeros(n)
    for at in start + r.exponential(spread, count):
        f = np.exp(r.uniform(np.log(low), np.log(high)))
        x = wood(r, .12, f, .045, .8, 9)
        add(out, x / np.abs(x).max(), secs(at), r.uniform(.15, 1) * np.exp(-(at - start) / (spread * 3)))
    return out


# --- Guns -----------------------------------------------------------------

def gun(r, dur=3.2, size=1.0):
    n = secs(dur)
    t = times(n)
    blast = noise(n, r, lambda f, t: tilt(f, 240, 3.0) * rise(f, 50, 4) * decay(t, 1.05 * (120 / f) ** .5)
                  * np.minimum(1, t / .002)) * 1.0
    boom = np.sin(TAU * np.cumsum(41 / size + 85 * np.exp(-t / .045)) / SR) * decay(t, .75) * 2.4
    push = np.sin(TAU * np.cumsum(88 / size + 120 * np.exp(-t / .03)) / SR) * decay(t, .5) * 1.4
    crack = highpass(r.normal(size=n), 700) * decay(t, .05) * 2.2
    shot = np.tanh((blast + boom + push + crack) * .8)
    # The report rolls away over the water.
    rolls = [(.22, .5), (.55, .38), (1.0, .25), (1.6, .13)]
    roll = noise(n, r, lambda f, t: tilt(f, 170, 5.5) * rise(f, 45, 6)
                 * sum(a * hump(t, at + r.uniform(-.05, .05), .08, .4) for at, a in rolls))
    return shot + roll * .38


def broadside(r, guns, spread):
    n = secs(3.3 + spread)
    out = np.zeros(n)
    at = np.sort(np.concatenate([[0], r.uniform(.04, spread, guns - 1)]))
    for i, a in enumerate(at):
        add(out, gun(r, size=r.uniform(.88, 1.15)), secs(a), 1 if i == 0 else r.uniform(.6, 1))
    return fade(np.tanh(out * .62), 0, .5)


def broadside_1(r): return broadside(r, 6, .62)
def broadside_2(r): return broadside(r, 7, .85)
def broadside_3(r): return broadside(r, 5, .48)


def cannon_far(r):
    n = secs(3.0)
    t = times(n)
    thud = np.sin(TAU * np.cumsum(52 + 40 * np.exp(-t / .06)) / SR) * decay(t, .7) * np.minimum(1, t / .012)
    roll = noise(n, r, lambda f, t: tilt(f, 150, 7) * rise(f, 50, 6)
                 * (hump(t, .05, .03, .16) + .5 * hump(t, .42, .1, .3) + .33 * hump(t, .95, .15, .4)))
    return fade(thud * .7 + roll, .002, .6)


# --- Shot striking --------------------------------------------------------

def hull_hit(r, low, bits):
    n = secs(1.3)
    t = times(n)
    thump = np.sin(TAU * np.cumsum(low + 70 * np.exp(-t / .02)) / SR) * decay(t, .3)
    planks = sum(np.pad(wood(r, .6, low * k, .22, .85, 18), (secs(d), n - secs(.6) - secs(d))) * a
                 for k, d, a in ((1.7, 0, .9), (2.6, .011, .7), (4.1, .024, .6)))
    crunch = noise(n, r, lambda f, t: around(f, 1500, 1.4) * decay(t, .22 * (1200 / f) ** .3)) * (
        1 + .8 * np.sign(smooth_random(n, r, 160)))
    return fade(np.tanh(1.3 * thump + planks * .8 + crunch * .55) + splinters(n, r, bits, .03, .16) * .5, 0, .2)


def hit_hull_1(r): return hull_hit(r, 78, 26)
def hit_hull_2(r): return hull_hit(r, 95, 38)
def hit_hull_3(r): return hull_hit(r, 66, 30)


def tear(r, dur, start, end):
    n = secs(dur + .25)
    t = times(n)
    rate = np.interp(t, [0, dur], [start, end]) * (1 + .35 * smooth_random(n, r, 12, False)).clip(.3)
    pops = np.flatnonzero(np.diff(np.floor(np.cumsum(rate) / SR)) > 0)
    threads = ring(impulses(n, pops, r.exponential(.7, len(pops)).clip(.1, 2.2)),
                   r.normal(size=secs(.007)) * np.linspace(1, 0, secs(.007)) ** 2)
    rip = threads + .35 * noise(n, r, lambda f, t: np.ones_like(f * t)) * (1 + .5 * smooth_random(n, r, 60))
    env = np.interp(t, [0, .015, dur * .7, dur, dur + .25], [0, 1, .8, .25, 0])
    # The pitch of a tear climbs as it runs.
    low, high = bandpass(rip, 700, 2600), bandpass(rip, 1800, 6500)
    x = np.interp(t, [0, dur], [0, 1])
    return (low * (1 - .6 * x) + high * (.35 + .65 * x)) * env


def hit_sail_1(r):
    x = np.pad(tear(r, .5, 90, 260), (secs(.03), secs(.3)))
    return fade(x / np.abs(x).max() + canvas(len(x), r, ((0, .5), (.62, .25), (.75, .14))) * .5, 0, .1)


def hit_sail_2(r):
    x = np.pad(np.concatenate([tear(r, .2, 130, 220), tear(r, .42, 100, 330)]), (secs(.02), secs(.25)))
    return fade(x / np.abs(x).max() + canvas(len(x), r, ((0, .55), (.42, .2), (.85, .2))) * .5, 0, .1)


def hit_guns(r):
    n = secs(1.5)
    out = np.zeros(n)
    add(out, metal(r, 1.4, 330, 1.0, .88, 16), 0, .5)
    add(out, metal(r, .8, 870, .4, .9, 12), secs(.006), .3)
    add(out, hull_hit(r, 88, 14), 0, .55)
    for at, v in ((.34, .28), (.47, .16), (.55, .1)):   # the gun settles
        add(out, metal(r, .5, 410, .35, .8, 10), secs(at), v)
        add(out, wood(r, .3, 120, .14, .7), secs(at), v)
    return fade(out, 0, .3)


def hit_crew(r):
    n = secs(1.1)
    t = times(n)
    out = np.sin(TAU * np.cumsum(62 + 45 * np.exp(-t / .03)) / SR) * decay(t, .22) * 1.2
    out += noise(n, r, lambda f, t: tilt(f, 220, 7) * decay(t, .14)) * .8
    for at, f, v in ((.17, 420, .5), (.27, 610, .38), (.33, 520, .3), (.46, 700, .2), (.52, 640, .16), (.57, 660, .1)):
        x = wood(r, .25, f, .07, .75)
        add(out, x / np.abs(x).max(), secs(at + r.normal(0, .008)), v)
    add(out, metal(r, .35, 1500, .16, .8, 8), secs(.30), .07)
    return fade(out, 0, .2)


def splash(r, size):
    n = secs(1.7)
    out = noise(n, r, lambda f, t: tilt(f, 170, 5) * rise(f, 60, 6) * decay(t, .22)) * 1.0
    out += noise(n, r, lambda f, t: around(f, 1500 / size, 1.3) * hump(t, .07, .03, .17 * size)) * 1.1
    out += noise(n, r, lambda f, t: around(f, 3800, .9) * hump(t, .32 * size, .13, .24)) * .38
    for at in .25 + r.gamma(2.2, .16 * size, 150):      # the column falling back
        add(out, bubble(np.exp(r.uniform(np.log(500), np.log(3200))), r.uniform(.012, .05)), secs(at), r.uniform(.05, .3))
    return fade(out, .001, .35)


def splash_1(r): return splash(r, 1.0)
def splash_2(r): return splash(r, 1.25)
def splash_3(r): return splash(r, .85)


# --- Loading --------------------------------------------------------------

KNOCKS = (.60, .79)     # seconds into guns_ready; check.py listens for them
KNOCK_HZ = (1174.66, 1760.0)


def guns_ready(r):
    """The one that must be known with eyes shut. The guns rumble out, thud home,
    then two bell-like knocks, low then high. Nothing else in a battle rings two
    clean rising notes."""
    n = secs(1.45)
    t = times(n)
    roll = np.interp(t, [0, .06, .40, .44, .47], [0, .5, 1, .8, 0])
    bumps = np.flatnonzero(np.diff(np.floor(np.cumsum(np.interp(t, [0, .45], [17, 34])) / SR)) > 0)
    bumps = bumps[bumps < secs(.45)]
    trucks = ring(impulses(n, bumps, r.uniform(.5, 1, len(bumps))), wood(r, .2, 95, .1, .72, 12))
    out = trucks / np.abs(trucks).max() * roll * .5
    out += noise(n, r, lambda f, t: tilt(f, 160, 5) * rise(f, 70, 6)) * roll * .22
    thud = wood(r, .4, 72, .2, .6)
    add(out, thud / np.abs(thud).max(), secs(.445), .6)
    for at, f, v in zip(KNOCKS, KNOCK_HZ, (.85, 1.0)):
        ding = modes(.62, [f, f * 2.005, f * 2.99, f * 4.07], [.55, .33, .2, .12], [1, .38, .2, .12])
        tok = wood(r, .1, 560, .035, .8, 10)
        add(out, ding, secs(at), .62 * v)
        add(out, tok / np.abs(tok).max(), secs(at), .5 * v)
    return fade(out, 0, .2)


def gun_loaded(r):
    x = wood(r, .09, 900, .03, .85, 9)
    return fade(x / np.abs(x).max() + modes(.09, [2600, 4150], [.05, .03], [.35, .25]), 0, .03)


# --- Sails and weather ----------------------------------------------------

def sail_set(r):
    """Canvas shaken out, then a deep clap as it fills."""
    n = secs(1.6)
    fall = noise(n, r, lambda f, t: around(f, 700 + 900 * np.clip(t / .8, 0, 1), 1.2) * hump(t, .62, .28, .06)) * .35
    fall *= 1 + .5 * smooth_random(n, r, 14)
    out = fall + canvas(n, r, ((.12, .25), (.26, .35), (.38, .4), (.52, .5), (.63, .5)))
    t = times(n) - .82
    fill = noise(n, r, lambda f, t: tilt(f, 260, 4.5) * rise(f, 60, 6) * decay(t - .82, .42 * (250 / f) ** .3)
                 * np.clip((t - .82) / .008, 0, 1))
    fill += np.sin(TAU * np.cumsum(72 + 60 * np.exp(-np.maximum(t, 0) / .04)) / SR) * decay(t, .35) * .9
    add(out, fill, 0, 1.0)
    add(out, creak(r, .5, (50, 90, 60), 620, .035), secs(.95), .16)
    return fade(out, .02, .25)


def sail_reef(r):
    """The reverse: the flapping slows and quietens, then a rope is made fast."""
    n = secs(1.6)
    beats = [(.0, .8), (.09, .7), (.19, .75), (.30, .6), (.42, .5), (.56, .4), (.72, .28), (.90, .16)]
    out = canvas(n, r, beats)
    out += noise(n, r, lambda f, t: around(f, 1300 - 500 * np.clip(t, 0, 1), .9) * hump(t, .15, .1, .32)) * .2
    add(out, creak(r, .55, (130, 100, 50), 850, .03), secs(.55), .2)
    for at, v in ((1.12, .35), (1.24, .25)):
        x = wood(r, .15, 300, .06, .7)
        add(out, x / np.abs(x).max(), secs(at), v)
    return fade(out, .003, .25)


def wind_shift(r):
    n = secs(2.1)
    gust = noise(n, r, lambda f, t: around(f, 260 * 2 ** (1.6 * np.exp(-((t - 1.05) / .5) ** 2)), .75)
                 * hump(t, 1.05, .42, .42))
    beats, at = [], .55
    while at < 1.75:
        beats.append((at, .55 * float(np.exp(-((at - 1.15) / .4) ** 2)) * r.uniform(.7, 1.2)))
        at += r.uniform(.075, .125)
    return fade(gust + canvas(n, r, beats) * .9, .08, .3)


def thunder(r, dur, crack, claps, dull):
    n = secs(dur)
    out = noise(n, r, lambda f, t: tilt(f, 90, dull) * rise(f, 38, 6)
                * sum(a * hump(t, at, .03 + .03 * at, .16 + .12 * at) for at, a in claps)) * (
        1 + .3 * smooth_random(n, r, 9, False))
    if crack:
        rip = noise(n, r, lambda f, t: around(f, 1800, 1.5) * decay(t, .5 * (900 / f) ** .5))
        out += rip * (1 + .9 * smooth_random(n, r, 55, False)).clip(0) * crack
    return fade(np.tanh(out * .42), .002, 1.2)


def thunder_1(r):
    return thunder(r, 5.0, .75, [(.05, 1.2), (.38, .9), (.8, .65), (1.5, .6), (2.3, .35), (3.1, .2)], 4.2)


def thunder_2(r):
    return thunder(r, 6.0, 0, [(.12, .6), (.7, 1), (1.6, .7), (2.1, .8), (3.0, .45), (4.0, .22)], 6.2)


# --- Boarding -------------------------------------------------------------

def grapple(r):
    n = secs(2.7)
    out = np.zeros(n)
    for at, f, v in ((.0, 760, .8), (.21, 930, .65), (.48, 690, .75)):    # hooks bite
        x = metal(r, .6, f, .35, .85, 12)
        add(out, x / np.abs(x).max(), secs(at), v * .6)
        x = wood(r, .3, 150, .13, .75)
        add(out, x / np.abs(x).max(), secs(at + .012), v * .7)
    add(out, creak(r, .8, (70, 130, 150), 620, .03), secs(.55), .25)       # ropes take the strain
    grind = creak(r, 1.6, (24, 46, 18), 120, .13, .84, .2)
    add(out, grind, secs(.85), .85)
    rub = noise(n, r, lambda f, t: around(f, 340, 1.1) * hump(t, 1.6, .35, .3)) * (1 + .7 * smooth_random(n, r, 32))
    out += rub * .3
    x = wood(r, .5, 74, .3, .7)
    add(out, x / np.abs(x).max(), secs(.95), .8)                           # hull meets hull
    return fade(out, 0, .3)


def clash(r):
    n = secs(2.2)
    out = np.zeros(n)
    at = 0.0
    while at < 1.75:
        x = metal(r, .7, r.uniform(1150, 2300), r.uniform(.22, .5), .92, 13, (1.1, 1.35))
        x /= np.abs(x).max()
        x[:secs(.004)] += r.normal(size=secs(.004)) * np.linspace(.5, 0, secs(.004))
        add(out, x, secs(at), r.uniform(.45, 1))
        if r.random() < .35:                                               # blade slides on blade
            d = secs(.2)
            slide = noise(d, r, lambda f, t: around(f, 3300 + 9000 * t, .35)) * np.hanning(d)
            add(out, slide, secs(at + .02), .22)
        if r.random() < .6:                                                # boots on planking
            y = wood(r, .2, r.uniform(110, 170), .1, .6)
            add(out, y / np.abs(y).max(), secs(at + r.uniform(.03, .12)), .4)
        at += r.choice([.13, .19, .27, .36])
    return fade(out, 0, .35)


def cheer(r):
    """A drum flourish: a swelling roll and three strokes."""
    n = secs(2.5)
    out = np.zeros(n)
    kit = [band.snare(r) for _ in range(6)]
    at, k = 0.0, 0
    while at < 1.15:
        add(out, kit[k % 6], secs(at + r.normal(0, .002) if k else 0), (.16 + .55 * (at / 1.15) ** 1.6) * r.uniform(.85, 1.1))
        at, k = at + .058, k + 1
    for at, v in ((1.20, .95), (1.42, .6), (1.53, .7), (1.75, 1.1)):
        add(out, kit[int(at * 100) % 6], secs(at), v)
    for at, v in ((1.20, .7), (1.75, 1.0)):
        add(out, band.great(r), secs(at), v)
    return fade(out + reverb(out, room("deck", .5, 3000)) * .2, 0, .3)


def sink(r):
    n = secs(4.4)
    out = np.zeros(n)
    for at, d, rates, low, v in ((0, 1.7, (34, 20, 11), 92, .9), (.9, 1.8, (26, 15, 8), 70, 1), (2.0, 1.5, (18, 12, 7), 58, .7)):
        add(out, creak(r, d, rates, low, .24, .8, .1), secs(at), v)
    out += noise(n, r, lambda f, t: tilt(f, 200, 5) * rise(f, 60, 6) * hump(t, 2.5, .9, .6)) * .2
    for at in r.normal(2.55, .72, 230).clip(.4, 4.1):
        f = np.exp(r.uniform(np.log(130), np.log(850)))
        add(out, bubble(f, r.uniform(.05, .16) * (300 / f) ** .3, .6), secs(at), r.uniform(.08, .5) * (200 / f) ** .3)
    return fade(out, .01, .5)


# --- Ship and purse -------------------------------------------------------

def ship_bell(r):
    f = 880
    x = modes(3.2, [f / 2, f, f * 1.003, f * 1.19, f * 1.5, f * 2, f * 2.006, f * 2.67, f * 3.01, f * 4.1],
              [3.4, 2.8, 2.6, 2.0, 1.3, 1.6, 1.5, .8, .6, .35], [.35, .8, .4, .45, .3, .7, .4, .3, .25, .15])
    tick = highpass(r.normal(size=secs(.004)), 2500) * np.linspace(1, 0, secs(.004))
    x[:len(tick)] += tick * .3
    return fade(x, 0, .5)


def coins(r):
    n = secs(1.0)
    out = np.zeros(n)
    at = 0.0
    for i in range(13):
        x = metal(r, .3, r.uniform(2900, 4600), r.uniform(.10, .24), .85, 7, (1.2, 1.55))
        add(out, x / np.abs(x).max(), secs(at), r.uniform(.4, 1) * (1 - i / 18))
        at += r.uniform(.02, .085)
    return fade(out, 0, .2)


def sighted(r):
    """Sail ho: a horn, a short note then a long one a fourth above."""
    n = secs(1.9)
    out = np.zeros(n)
    add(out, band.horn(HORN_A, .17, .7, r), 0)
    add(out, band.horn(HORN_D, .95, .85, r), secs(.24))
    return fade(out + reverb(out, room("open water", 1.0, 2200, ((.06, .4), (.13, .3), (.21, .2)), .03)) * .3, 0, .3)


# --- Menus ----------------------------------------------------------------

def ui_move(r):
    x = wood(r, .06, 1150, .022, .7, 7)
    return fade(x, 0, .02)


def ui_choose(r):
    out = np.zeros(secs(.45))
    x = wood(r, .1, 520, .05, .7, 9)
    add(out, x / np.abs(x).max(), 0, .6)
    add(out, band.cittern(74, .3, .7, r), secs(.008), .8)
    return fade(out, 0, .12)


def ui_back(r):
    out = np.zeros(secs(.4))
    x = wood(r, .1, 380, .05, .65, 9)
    add(out, x / np.abs(x).max(), 0, .6)
    add(out, band.pluck(62, .25, .6, r), secs(.008), .9)
    return fade(out, 0, .12)


def ui_refuse(r):
    """A dull, damped thump that sags: no."""
    n = secs(.32)
    t = times(n)
    x = wood(r, .3, 150, .09, .5, 8)
    out = np.sin(TAU * np.cumsum(118 + 60 * np.exp(-t / .05)) / SR) * decay(t, .2)
    add(out, x / np.abs(x).max(), 0, .6)
    return fade(np.tanh(out * 1.6), 0, .08)


def page(r):
    n = secs(.55)
    sweep = noise(n, r, lambda f, t: around(f, 2300 + 4200 * np.clip(t / .4, 0, 1), .9)
                  * (hump(t, .13, .05, .05) + .8 * hump(t, .30, .05, .07)), lo=200)
    ticks = r.integers(secs(.05), secs(.42), 70)
    crackle = highpass(ring(impulses(n, ticks, r.exponential(.5, 70)), r.normal(size=60) * np.linspace(1, 0, 60)), 1800)
    return fade(sweep * (1 + .4 * smooth_random(n, r, 70)) + crackle * .5, .01, .1)


def stamp(r):
    n = secs(.4)
    t = times(n)
    out = np.sin(TAU * np.cumsum(82 + 90 * np.exp(-t / .015)) / SR) * decay(t, .16)
    out += noise(n, r, lambda f, t: tilt(f, 500, 4) * decay(t, .07)) * .6
    x = wood(r, .2, 240, .07, .7)
    add(out, x / np.abs(x).max(), 0, .5)
    out += noise(n, r, lambda f, t: around(f, 3500, .8) * hump(t, .17, .02, .03)) * .06   # lifted off the paper
    return fade(out, 0, .1)


def passing_shot(r):
    t = times(secs(.48))
    air = noise(len(t), r, lambda f, at: around(f, 350 + 1250 * np.exp(-at * 4), .51))
    return (air + .13 * np.sin(TAU * (850*t - 600*t*t))) * np.sin(np.pi*t/.48)**2


def foley(r, *beats):
    """Build a gesture from short physical sounds. Each beat gives onset, material, register, strength."""
    out = np.zeros(secs(1.25))
    for at, material, frequency, strength in beats:
        if material == "brass":
            x = metal(r, .7, frequency, .46, .8, 6, (1.05, 1.68))
        elif material == "cloth":
            n = secs(.48)
            x = noise(n, r, lambda f, t: around(f, frequency * (1.3 - t), .55)
                      * (hump(t, .12, .06, .05) + .55 * hump(t, .25, .04, .07)))
        elif material == "drum":
            t = times(secs(.48))
            x = np.sin(TAU * frequency * (t + .016 * (1 - np.exp(-t * 25)))) * decay(t, .23)
            x += highpass(r.normal(size=len(t)), 1200) * decay(t, .06) * .18
        else:
            x = wood(r, .24, frequency, .095, .66, 8)
        add(out, x / np.abs(x).max(), secs(at), strength)
    return fade(out, 0, .13)


# The mug, a whispered aside and a folded offer. No coin sounds until settlement.
GESTURES = {
    "tavern_keeper": ((0, "wood", 305, .75), (.08, "brass", 1560, .35), (.27, "wood", 260, 1)),
    "tavern_whisper": ((0, "cloth", 2900, .6), (.19, "cloth", 4800, 1)),
    "tavern_offer": ((0, "cloth", 1800, .68), (.29, "wood", 630, 1)),
    "tavern_decline": ((0, "wood", 160, 1), (.12, "cloth", 820, .5)),
    "audience_letter": ((0, "cloth", 3700, .72), (.31, "wood", 210, 1), (.35, "brass", 2190, .23)),
    "audience_war": ((0, "drum", 90, .9), (.1, "drum", 91, .65), (.22, "drum", 94, 1), (.24, "brass", 690, .6)),
    "audience_peace": ((0, "cloth", 1200, .41), (.16, "brass", 1340, 1)),
    "audience_rescue": ((0, "wood", 440, 1), (.14, "wood", 450, .85), (.27, "wood", 437, 1), (.36, "cloth", 3900, .4)),
    "chief_reply": ((0, "drum", 129, .72), (.23, "wood", 490, .55), (.29, "drum", 126, 1)),
    "abbot_reply": ((0, "brass", 740, 1), (.17, "cloth", 770, .3)),
    "haven_reply": ((0, "wood", 275, 1), (.14, "wood", 290, .8), (.28, "brass", 1020, .34)),
    "encounter_gain": ((0, "cloth", 2900, .47), (.17, "brass", 1670, .7), (.3, "brass", 2200, .55)),
    "encounter_loss": ((0, "wood", 155, .9), (.07, "drum", 71, 1), (.24, "cloth", 620, .4)),
    "watch_alarm": ((0, "brass", 1840, 1), (.19, "brass", 1840, .83), (.38, "brass", 1840, .9)),
    "assault_order": ((0, "drum", 120, .8), (.09, "drum", 120, .67), (.21, "drum", 120, 1), (.28, "cloth", 940, .6)),
    "shore_retreat": ((0, "cloth", 1200, .72), (.17, "drum", 119, 1), (.45, "drum", 87, .62)),
}


def ui_adjust(r):
    """A pair of quick, dry abacus clicks."""
    return foley(r, (0, "wood", 1700, .85), (.035, "wood", 960, 1))[:secs(.17)]


UI = ("ui_adjust", "ui_move", "ui_choose", "ui_back", "ui_refuse")
ONE_SHOTS = {f.__name__: f for f in (
    broadside_1, broadside_2, broadside_3, cannon_far, hit_hull_1, hit_hull_2, hit_hull_3, hit_sail_1, hit_sail_2, hit_guns,
    hit_crew, splash_1, splash_2, splash_3, guns_ready, gun_loaded, sail_set, sail_reef, wind_shift, thunder_1, thunder_2,
    grapple, clash, cheer, sink, ship_bell, coins, ui_move, ui_choose, ui_back, ui_refuse, page, stamp, sighted, passing_shot, ui_adjust)}
ONE_SHOTS.update({name: lambda r, beats=beats: foley(r, *beats) for name, beats in GESTURES.items()})
# How far the sharpest peaks are pressed down, in dB, so the body of a sound can be louder.
PRESS = {"broadside_1": 4, "broadside_2": 4, "broadside_3": 4, "guns_ready": 3, "wind_shift": 2, "sink": 3, "splash_1": 5, "splash_2": 5, "splash_3": 5, "stamp": 4,
         "coins": 2, "clash": 5, "grapple": 5, "cheer": 6, "sail_set": 6, "sail_reef": 5, "hit_guns": 7, "hit_crew": 7,
         "hit_hull_1": 6, "hit_hull_2": 6, "hit_hull_3": 6, "hit_sail_1": 4, "hit_sail_2": 5}
PEAK = {name: -14.0 for name in UI} | {"gun_loaded": -12.0} | {f"broadside_{i}": -2.0 for i in (1, 2, 3)}
PEAK.update(dict.fromkeys(GESTURES, -9.0))
