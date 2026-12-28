"""Gear on deck. All these little pieces join the hull before it goes to sea."""
import numpy as np

from hull import V, BLACK, TAN
from shape import Shape


def grating(b, at, w, length):
    b.box("planks", at, (w, length, .3), "442d23")
    for i in (-1, 1):
        b.box("spar", at + V(i * w / 2, 0, .12), (.15, length + .2, .21))
        b.box("spar", at + V(0, i * length / 2, .12), (w, .15, .21))
    for axis, extent in enumerate((w, length)):
        for d in np.arange(.16 - extent / 2, extent / 2, .18):
            b.box("deck", at + (V(0, d, .17) if axis else V(d, 0, .17)),
                  (w, .076, .08) if axis else (.076, length, .08), .65, skip="-z")


def barrel(b, at):
    b.lathe("spar", at, [(.34, 0), (.405, .49), (.34, .98), None, (.02, .98)], 10)
    for r, z in ((.37, .11), (.41, .43), (.37, .81)):
        b.lathe("iron", at, [(r, z), (r, z + .08)], 10, .68)


def boat(b, at, length):
    t = np.linspace(-1, 1, 16)
    y = length / 2 * t
    w = (1 - t * t) ** .65 * length * .196 + .056
    rise = .31 * t * t
    for sign in (-1, 1):
        def edge(k, z):
            return np.stack([sign * w * k, y, rise + z], -1) + at
        b.grid("planks", [edge(.02, 0), edge(.73, .27), edge(1, .8)], "85412c", out=(sign, 0, 0))
        b.grid("deck", [edge(.02, .15), edge(.68, .31), edge(.97, .8)], .7, out=(-sign, 0, 1))
        b.tube("trim", edge(1, .8), .075, 5)
    for i in range(3, 14, 2):
        b.box("spar", at + V(0, y[i], .64 + rise[i]), (w[i] * 1.82, .24, .09))
    for x in (-.32, .32):
        b.tube("spar", [at + V(x, -.4 * length, 1), at + V(-x, .4 * length, .92)], .058, 6)
        b.box("spar", at + V(x, -.34 * length, 1), (.19, .74, .08))


def helm(b, at):
    b.box("spar", at + V(0, 0, .47), (.48, .46, .98), taper=.66)
    b.tube("iron", [at + V(0, -.38, .9), at + V(0, .42, .9)], .136, 8)
    c = at + V(0, -.31, .9)
    a = np.linspace(0, np.pi * 2, 29)
    b.tube("spar", c + np.stack([.64 * np.cos(a), 0 * a, .64 * np.sin(a)], -1), .08, 6)
    for t in a[:-1:3]:
        end = c + V(.83 * np.cos(t), 0, .83 * np.sin(t))
        b.tube("spar", [c, end], .05, 5)
        b.ball("trim", end, .08, 5)


def crew(b, at, scale):
    figure = Shape()
    figure.lathe("planks", (0, 0, 0), [(.16, .64), (.24, 1.22), (.1, 1.33)], 6, "42312b")
    figure.ball("planks", (0, 0, 1.48), .17, 6, "784533")
    figure.tube("planks", [(0, 0, 1.57), (0, 0, 1.63)], .29, 7, BLACK)
    for side in (-1, 1):
        figure.tube("planks", [(side * .09, 0, .71), (side * .17, .08 * side, 0)], [.106, .078], 5, BLACK)
        figure.tube("planks", [(side * .21, 0, 1.19), (side * .34, .04, .84), (side * .24, .27, .78)], .08, 5, "633a27")
    b.add(figure, at, scale=scale)


def oars(h):
    bank = Shape()
    for y in np.linspace(-5.52, 5.35, 10):
        z = h.top_z(y)
        pivot = V(h.half(h.s_at(y, z), z), y, z + .2)
        vec = V(2.55, -1.1, -z - .21)
        bank.tube("spar", [pivot - vec * .42, pivot + vec], [.065, .098], 5 if h.far else 9)
        bank.tube("planks", [pivot + vec * .71, pivot + vec * .81, pivot + vec * 1.12],
                  [.1, .26, .22], 4 if h.far else 8, TAN, squash=.33)
        h.body.box("planks", (0, y, h.deck_z(y) + .43), (pivot[0] * 1.92, .34, .14), "a56640")
        if not h.far:
            bank.tube("rope", [pivot - V(0, 0, .15), pivot + V(0, 0, .14)], .12, 7)
            bank.box("spar", pivot - V(.39, 0, .43), (.14, .31, .7))
            crew(bank, V(.67, y + .07, h.deck_z(y) + .33), .64)
    h.body.add(bank.mirror())


def fit_out(h, family, tier):
    b, length = h.body, h.length
    small = family == "pinnace"
    canoe = small and tier == 0
    if canoe:
        oars(h)
    def spot(x, station):
        y = station * length
        return V(x, y, h.deck_z(y) + .076)
    if not canoe:
        y = .066 if family not in ("sloop", "pinnace") else -.123
        if length >= 32:
            boat(b, spot(0, y), length * .139)
        else:
            grating(b, spot(0, y), h.beam * .31, length * .102)
    if small and not h.far:
        # Close-set frames and thwarts inside the little open hulls.
        for s in np.linspace(.27, .83, 16):
            z = h.rail(s)
            for sign in (-1, 1):
                p = h.at(s, z) * V(sign, 1, 1)
                b.box("spar", p - V(sign * .26, 0, .38), (.125, .13, .8))
                b.tube("rope", [p - V(sign * .37, 0, .22), p + V(0, 0, .21), p + V(sign * .24, 0, -.26)],
                       .039, 5, .72)
        if not canoe:
            barrel(b, spot(-.79, -.26))
            barrel(b, spot(.79, -.26))
    if h.far:
        return
    if not canoe:
        helm(b, spot(0, -.38 if family not in ("barque", "war", "treasure") else -.28))
        grating(b, spot(0, .164 if small else -.205), h.beam * .29, length * .07)
        if length >= 34:
            barrel(b, spot(-1.88, .04))
            barrel(b, spot(-1.89, .065))
            # A slatted hen coop with a pitched lid.
            at = spot(1.86, .05)
            b.box("planks", at + V(0, 0, .42), (.8, 1.49, .83), BLACK)
            for i in (-1, 1):
                for y in np.linspace(-.7, .7, 9):
                    b.box("spar", at + V(i * .42, y, .43), (.08, .07, .86))
                b.box("spar", at + V(i * .24, 0, .93), (.56, 1.66, .1), lean=i * 21)
        for x, y in ((.7, -.427), (-.67, .334), (h.beam * .25, -.043)):
            crew(b, spot(x, y), .81 if small else .95)
    p = spot(0, .20 if family == "sloop" else .31)
    if not canoe:
        b.lathe("planks", p, [(.55, 0), (.48, .25), (.34, .71), (.53, 1.05), (.51, 1.24), (.02, 1.24)], 12, "914632")
        for t in (0, 60, 120):
            b.box("spar", p + V(0, 0, 1.08), (min(h.beam * .48, 3.1), .13, .13), turn=t)
        b.lathe("trim", p, [(.54, 1.14), (.54, 1.24)], 12)
    # Bitts, pin rails and rope coils.
    for sign in (-1, 1):
        p = spot(sign * h.beam * .142, .32 if family == "sloop" else .18)
        for d in (-.53, .53):
            b.box("spar", p + V(0, d, .57), (.19, .21, 1.12))
        b.box("spar", p + V(0, 0, .9), (.23, 1.64, .12))
        for d in np.linspace(-.36, .36, 5):
            b.lathe("spar", p + V(0, d, .91), [(.034, -.21), (.046, .11), (.062, .19), (.02, .25)], 5, .74)
        a = np.linspace(0, 9 * np.pi, 76)
        r = .21 + a * .007
        b.tube("rope", p + np.stack([r * np.cos(a), r * np.sin(a), .04 + a * .002], -1), .04, 4)
