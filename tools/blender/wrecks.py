"""A brig on a reef, from a fresh wreck to the last of her bones."""
import numpy as np

from hull import Hull, Span, V, BLACK
from shape import Node, Shape, lerp, occlude, turned
from fittings import barrel, grating


def wreck(stage):
    h = Hull(False, 34, 9, 3.4, 2, 1, 3.1, 2.2,
             [(0, .69), (.27, .97), (.58, 1), (.82, .82), (1, .05)],
             [(0, 1.6), (.54, .8), (1, 1.4)], [(0, 6.3), (.3, 3.8), (.66, 3.26), (1, 4.45)],
             [(0, .09), (.45, .91), (1, .18)], [(0, .16), (.58, .09), (1, .05)], [Span(0, 1, -1, 0)])
    b = h.body
    h.keel()
    h.prow(2, .27, tint="845036")
    h.transom_face([(h.rail, "planks", "693728", 1)])
    h.stern_windows(3.87, 1.24, 4.3, 5, .22, .17, "ad8552", False)
    h.ribbon([(-2.55, 5.49), (0, 5.49), (2.55, 5.49)], [(-2.55, 6.2), (0, 6.88), (2.55, 6.2)], .26, .34, tint=.53)
    h.crest(0, 6, .73, .48, "946a3e")
    ribs = np.linspace(.01, .985, 24)
    for sign in (-1, 1):
        rng = np.random.default_rng(36 + sign)
        reflect = V(sign, 1, 1)
        for i, s in enumerate(ribs):
            # Keep the stern standing as the two sides fall away in different places.
            strength = np.clip((.22 - s) * 5, 0, 1)
            loss = (stage - 1) * .36 + rng.uniform(-.29, .29) + .29 * np.sin(i * .49 + sign)
            height = h.rail(s) * (1 - (1 - strength) * np.clip(loss, .03, .94))
            z = np.linspace(-3.2, height, 7)
            path = h.at(s, z, -.12) * reflect
            b.sweep("planks", path, [(-.14, -.14), (.14, -.14), (.14, .14), (-.14, .14)],
                    up=(0, 1, 0), tint="5a3927")
            for k in range(3):
                b.tube("planks", [path[-1] + V(0, .1 * (k - 1), -.21),
                                  path[-1] + rng.uniform((-.26, -.2, .1), (.26, .22, .94))], [.104, .009], 4, "926239")
            if i % 3 == 0:
                b.tube("iron", path[-2:], .197, 5, .42, caps=False)
        # A pair of long stringers holds the surviving frames together.
        for z, stop in ((1.78, .97), (2.28, .84)):
            s = np.linspace(.02, stop, 22)
            path = h.at(s, z, -.04) * reflect
            b.sweep("planks", path, [(-.1, -.12), (.1, -.12), (.1, .12), (-.1, .12)], tint="55392b")
        for row in range(13):
            a, c = 0, 1
            gaps = sorted(rng.uniform(.12, .99, 4))
            if row > 11 - stage * 3:
                c = min(1, gaps[2] + .27 - .16 * stage)
            spans = [(a, c)]
            if row > 9 - stage * 3:
                spans = [(0, min(c, gaps[0])), (gaps[1], c)]
            for start, end in spans:
                if end - start < .02:
                    continue
                s = np.linspace(start, end, max(3, int(23 * (end - start))))
                z = lerp(-2.3, h.rail(s), (row + .5) / 13)
                line = h.at(s, z) * reflect
                line[-1, 1] += rng.uniform(-.19, .19)
                deep = (h.rail(.5) + 2.3) / 26
                colour = rng.choice(["a55234", "81422e", "724330", "673825", BLACK])
                b.sweep("planks", line, [(-.09, -deep), (.09, -deep), (.09, deep), (-.09, deep)], tint=str(colour))
    for i, s in enumerate(ribs[1:-2]):
        z = h.rail(s) - 1.12
        w = h.half(s, z)
        if i < 3 or i % (stage + 1) == 0:
            b.box("planks", (0, h.y(s, z), z), (2 * w, .25, .28), "613622")
    for i in range(-10, 11):
        x = i * .36
        rng = np.random.default_rng(63 + i)
        end = rng.uniform(.49, .91) - .19 * (stage - 1)
        s = np.linspace(0 if abs(i) < 6 else .16, end, 12)
        s = s[h.half(s, h.rail(s) - .91) > abs(x) + .14]
        if len(s) > 1:
            z = h.rail(s) - .91
            path = np.stack([s * 0 + x, h.y(s, z), z], -1)
            b.sweep("deck", path, [(-.164, -.08), (.164, -.08), (.164, .08), (-.164, .08)], tint=rng.uniform(.14, .49))
    for i, station in enumerate((.31, .72)):
        base = V(0, h.y(station, 0), -2)
        tip = base + V((1 if i else -1) * (6.7 - stage), -2, max(3, 21 - stage * 5.5 - i * 2))
        b.tube("spar", [base, tip], [.47, .27], 9, .52)
        for q in (.68, .88):
            b.tube("iron", [lerp(base, tip, q), lerp(base, tip, q + .025)], .36, 8)
        if stage < 3:
            b.tube("rope", [tip, tip * .54, h.at(.29 + .51 * i, 1)], .065, 4, .3)
    if stage == 1:
        grating(b, (0, -1, 2.48), 2, 2.8)
        barrel(b, V(1.1, -7, 3.01))
    b.tube("spar", [(-6, -8, 1.3), (5.5, 9, .4)], [.26, .14], 7, .6)
    result = Shape().add(b, at=(0, 0, -.34 * stage), basis=turned("Y", 5 * stage) @ turned("X", -stage * 1.1))
    occlude([result], count=8)
    return Node(f"wreck_{stage}", shape=result)
