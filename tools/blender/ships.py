"""Build the fleet in Blender. Pass the output directory, then any selection of names in fleet.py."""
import pathlib
import sys

import numpy as np

sys.path.insert(0, str(pathlib.Path(__file__).parent))
from fleet import SHIPS, WRECKS
from shape import Node, Shape, occlude, write
from hull import Hull, Span, V, BLACK, CREAM, GREEN, GILT, TAN
from fittings import fit_out
from rig import rig
from wrecks import wreck


# Beam and head length as shares of hull length, then stern breadth as a share of beam.
# The rest are metres of freeboard, rise at each end and the height of the aftercastle.
LINES = {
    "pinnace":  (.23, .10, .44, 1.48, .86, .38, .32),
    "sloop":    (.29, .06, .63, 2.35, .64, .47, .86),
    "brig":     (.26, .12, .68, 3.28, .68, .64, 1.12),
    "barque":   (.22, .20, .53, 2.48, 1.75, .40, .94),
    "fluyt":    (.30, .05, .57, 3.56, 2.58, 1.18, 1.58),
    "merchant": (.29, .13, .77, 3.65, 2.12, 1.06, 2.35),
    "frigate":  (.25, .14, .68, 4.20, .86, .65, 1.04),
    "war":      (.28, .12, .75, 4.56, 1.97, 1.30, 3.64),
    "treasure": (.29, .19, .72, 4.23, 2.48, 1.53, 4.04),
}


def carve(family, tier, length, guns, far):
    beam, head, stern, rail, aft, bow, castle = LINES[family]
    canoe = family == "pinnace" and tier == 0
    plain = family in ("pinnace", "barque")
    fighting = family in ("frigate", "war") or family in ("sloop", "brig") and tier > 0
    broad = family in ("fluyt", "merchant", "treasure")
    great = family in ("war", "treasure")
    red = family in ("sloop", "brig", "war", "frigate")
    wood = {"fluyt": "ebbc87", "merchant": "ab7149", "barque": "bd8251", "treasure": "deb27a"}.get(family, "cc9058")
    if red:
        wood = ("ad4235", "cf4332", "e14930")[tier] if fighting else "ac493a"
    upper = GREEN if family == "treasure" else BLACK if not plain else "83512e"
    cap = CREAM if family == "fluyt" else GILT if fighting or tier == 2 else TAN
    if canoe:
        beam, stern, castle, rail, wood = .192, .10, 0, 1.30, "864327"
    beam *= length
    head *= length
    rail += tier * (.14 if plain else .32)
    castle += tier * (.57 if great else .32)
    step = .16 + .036 * tier if not great else .32
    paint = [(.7, "planks", upper, 2), (1, "planks", wood, 1)]
    style = dict(ground=upper, columns=cap, windows=not plain)
    spans = []
    if great:
        spans.append(Span(0, .155, castle - 1, castle, paint, front=style))
        castle *= .5
    if castle:
        spans.append(Span(spans[-1].b if spans else 0, step, castle - 1, castle, paint, front=style))
    forecastle = 1.50 + tier * .25 if great else .85 if broad or family == "frigate" else 0
    spans.append(Span(step if castle else 0, .812 if forecastle else 1, -.86 if plain else -1, 0))
    if forecastle:
        spans.append(Span(.812, 1, forecastle - 1, forecastle, paint, front=style))
    h = Hull(far, length, beam, max(1.32, beam * .39), head, 1.6 if length > 32 else .85,
             length * (.075 if broad else .115), length * .055,
             [(0, stern), (.15, .91 if broad else .82), (.45, 1), (.62, .99), (.8, .9 if broad else .82),
              (.94, .55 if broad else .40), (1, .02)],
             [(0, 1.3), (.5, rail * .21), (1, 1.12)],
             [(0, rail + aft), (.3, rail + aft * .16), (.54, rail), (.82, rail + bow * .34), (1, rail + bow)],
             [(0, .08), (.18, .89 if broad else .51), (.5, .98 if broad else .84), (.75, .8 if broad else .55), (1, .05)],
             [(0, .11), (.43, .29 if family == "fluyt" else .115), (1, .05)],
             spans, inner="9f3624" if fighting else "9d633b", cap=cap)
    h.shell([(lambda s: np.zeros_like(s) + .14, "keel", 1, 8),
             (h.line(.41), "planks", wood, 3), (h.line(.81), "planks", upper, 2), (h.rail, "band", 1, 1)])
    h.decks()
    h.mould(h.line(.41), .17, .24, "planks", BLACK)
    h.mould(h.line(.81), .12, .16, "planks", cap)
    if not far:
        h.mould(h.line(.41, .15), .16, .08)
        h.mould(h.line(.05), .12, .17, "planks", CREAM if broad else BLACK)
    if fighting or great:
        h.mould(h.line(.68), .14, .20 + tier * .073, "planks", "c52920" if not broad else "648547")
    if family == "fluyt":
        h.riders(np.linspace(.05, .94, 10 + tier * 2), h.line(.04), h.rail, CREAM)
        h.mould(h.line(.26), .15, .15, "planks", CREAM)
    if family == "treasure" or canoe:
        h.chevrons(h.line(.42), h.line(.8), .015, .97, 24 if great else 17)
    for span in spans:
        if span.top(0) > 0:
            top = lambda s: h.rail(s) + span.top(s) * .71
            h.mould(top, .15, .16, "planks", cap, span.a, span.b)
            if great:
                h.chevrons(h.rail, top, span.a, span.b, 7, CREAM if broad else "a73323")
    if family == "barque":
        # A low, open rail running back up the long quarter.
        stations = h.steps(.01, step)
        path = h.at(stations, h.rail(stations) + castle + .14)
        for sign in (-1, 1):
            h.balusters(path * V(sign, 1, 1), .58, TAN, .48)
    if family == "pinnace" and not canoe:
        path = h.at(h.steps(0, step), h.rail(h.steps(0, step)) + castle + .15)
        for sign in (-1, 1):
            h.balusters(path * V(sign, 1, 1), .43, cap, .42)
    if plain:
        h.prow(head, .86 if canoe else .16, tint=wood)
    elif great:
        h.beak(head, .48, wood, broad)
    else:
        h.knee(head, .82, wood, figure="lion" if fighting else "scroll" if broad else "angel")
    if not canoe:
        h.cathead(.885, min(1.68, beam * .2), min(1, beam / 8))
    decorate(h, tier, family, cap)
    # The upper battery stands in the open waist. Big ships carry a second, longer row below.
    count = guns // 2
    below = round(count * .59) if count >= 16 else count if not plain and length >= 32 else 0
    if below:
        h.ports(np.linspace(.12, .88, below), h.line(.29), size=1.15 if fighting else 1,
                lid=wood, frame_=1 if fighting else None)
    if count > below:
        h.ports(np.linspace(spans[-2 if forecastle else -1].a + .034, .77 if forecastle else .84, count - below),
                h.rail, aboard=True, size=min(1, beam / 8.1, length / (count - below) * .32), lid=wood)
    assert h.count == guns
    fit_out(h, family, tier)
    return h


def decorate(h, tier, family, cap):
    top = float(h.rail(0) + h.spans[0].top(0))
    width = float(h.half(0, top)) * 2
    rich = family in ("frigate", "merchant", "war", "treasure")
    rows = 2 if family in ("war", "treasure") and tier or rich and tier == 2 else 1
    if family != "pinnace":
        for row in range(rows):
            h.stern_windows(top - 2.22 - row * 1.68, 1.15, width * .93, max(3, int(width) | 1),
                            .18, .28 if rich else 0, cap, rich)
        if rich or family == "brig" and tier:
            h.quarter(.012, .126, top - 2.5 - (rows - 1) * 1.68, top - .92, rows=rows, tint=cap)
        if rich and not h.far:
            h.corbels(top - 2.6, width, 5, .39, .72, cap)
        if rich:
            h.balcony(top - 2.5, width + 1.42, 1.28, .115, cap)
        x = np.linspace(-.55, .55, 5 if h.far else 17)
        upper = top + (.4 + .27 * tier) * np.cos(x * np.pi)
        h.ribbon(np.c_[x * width, 0 * x + top - .84], np.c_[x * width, upper], .26, .35)
        h.bead(np.c_[x * width, upper], .28, .12, cap)
        if rich or tier:
            h.crest(0, top - .12, .84 + .24 * tier, .45, cap)
    posts = [0] if tier == 0 else [-.44, .44] if tier == 1 else [-.48, 0, .48]
    for x in posts:
        foot = h.back(x * width, top - .36, .12)
        h.lantern(foot + V(0, -.24, 1.54 if not x and rich else .74), .57 + .12 * tier + .25 * rich, foot, cap)


def damage(h, level):
    """Blackened breaches with splintered edges, shown one group at a time."""
    b = Shape(h.far, level + 30)
    for s in (.37, .72, .20)[:1 + level]:
        s += level * .057
        z = h.line(.52)(s)
        angle = np.linspace(0, 2 * np.pi, 8 if h.far else 18)
        r = (.42 + h.length * .01) * b.random.uniform(.64, 1.2, len(angle))
        r[-1] = r[0]
        def edge(k, out):
            u = s + k * r * np.cos(angle) / h.length
            return h.at(u, z + k * r * np.sin(angle), out)
        b.fan("planks", edge(1, .24)[:-1], "1b1311", (1, 0, 0))
        b.grid("planks", np.stack([edge(1, .25), edge(1.29, .18)], 1), "63321e", out=(1, 0, 0))
        if not h.far:
            for p in edge(1.1, .2)[::4]:
                b.tube("planks", [p, p + V(.58, .44, .39)], [.12, .015], 4, TAN)
    return b.mirror()


def build(name, far):
    family, tier, length, guns = SHIPS[name]
    h = carve(family, tier, length, guns, far)
    root = Node(name)
    hull = Node("Hull", root)
    Node("Body", hull, shape=h.body)
    battery = Node("Guns", root, shape=h.guns, extras={"count": guns})
    broken = Node("Wreck", root)
    for i in range(3):
        Node(f"Wreck_{i}", broken, shape=damage(h, i))
    rig(root, hull, h, family, tier)
    # The length includes the figurehead and stern gallery, but leaves out the bowsprit.
    y = h.body.points()[:, 1]
    scale = length / np.ptp(y)
    shift = -(y.min() + y.max()) * scale / 2
    for node in (hull, broken, battery):
        for part in node.every():
            if part.shape:
                part.shape.stretch(scale, shift)
    for node in root.children:
        if node.name.startswith(("Yard_", "Stay_", "Flag")):
            node.at[1] = node.at[1] * scale + shift
            if node.name.startswith("Stay_"):
                # The foot of a jib follows the bowsprit when fitting the hull to length.
                node.lean = np.arctan(np.tan(node.lean) * scale)
    if not far:
        occlude([h.body, h.guns], count=8)
    return root


def main(out, *names):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    for name in names or [*SHIPS, *WRECKS]:
        for far in ([False] if name in WRECKS else [False, True]):
            root = wreck(WRECKS.index(name) + 1) if name in WRECKS else build(name, far)
            path = out / (name + ("_far" if far else "") + ".glb.gz")
            write(root, path)
            print(path.name, sum(n.shape.triangles() for n in root.every() if n.shape), path.stat().st_size, flush=True)


if __name__ == "__main__":
    main(*sys.argv[sys.argv.index("--") + 1:])
