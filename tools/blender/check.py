"""Reads every finished art file back and checks it against the contract in docs/art.md.

    python3 tools/blender/check.py [game/art] [ships|towns|scenes ...]

Prints a table and exits with an error if anything is wrong.
"""
import gzip
import json
import pathlib
import re
import struct
import sys

import numpy as np

from fleet import SHIPS, WRECKS

TEXTURES = set("planks band trim deck spar sail iron carving rope keel".split())
SHIP_PAINTS = {"planks", "band", "trim", "deck", "spar", "sail", "iron", "glass", "flag"}
TOWNS = """house_english house_spanish house_french shack tavern warehouse church_english church_spanish chapel_french fort_star
fort_round governor_house dock crane palm palm_clump tree_clump windmill lighthouse hut_market rocks beached_hulk small_boat buoy
cart well garden cottage_english cottage_spanish cottage_french cottage_pirate grove_far banana mangrove bush cactus grass sea_grape
stack driftwood rock_arch skull_rock waterfall idol cabin dead_tree gull dolphin
horseshoe anvil knife monolith geyser totem gibbet inca_temple old_temple small_temple temple_stair temple_wall bare_tree
boarded_shack painted_rock""".split()
SCENES = """port_english port_spanish port_french port_pirate merchant tavern shipwright governor divide prize jail marooned
chart_paper expedition title""".split()
PORTRAITS = """governor_english governor_spanish governor_french governor_pirate merchant tavern_contact shipwright captain_proud
captain_cautious captain_ruthless captain_wily captain_steady quartermaster jailer""".split()
SIZES = {"I": 1, "f": 4}

problems = []


def expect(good, message):
    if not good:
        problems.append(message)


class Model:
    """Just enough glTF to measure a file: nodes, places, materials and triangles."""

    def __init__(self, path):
        data = path.read_bytes()
        if path.suffix == ".gz":
            expect(data[4:8] == bytes(4), f"{path.name} has a gzip timestamp")
            data = gzip.decompress(data)
        magic, _, length = struct.unpack_from("<4sII", data)
        assert magic == b"glTF" and length == len(data), f"{path} is not a whole GLB file"
        size, _ = struct.unpack_from("<I4s", data, 12)
        self.tree = json.loads(data[20:20 + size])
        self.binary = data[28 + size:]
        self.nodes = self.tree.get("nodes", [])
        self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get("children", [])}
        self.names = {}
        for i, n in enumerate(self.nodes):
            expect(n["name"] not in self.names, f"{path.name}: two nodes called {n['name']}")
            self.names[n["name"]] = i
        self.materials = [m["name"] for m in self.tree.get("materials", [])]

    def children(self, name):
        return [self.nodes[c]["name"] for c in self.nodes[self.names[name]].get("children", [])]

    def under(self, i):
        yield i
        for c in self.nodes[i].get("children", []):
            yield from self.under(c)

    def move(self, i, p):
        """From a node's own space to its parent's."""
        n = self.nodes[i]
        x, y, z = (a * b for a, b in zip(p, n.get("scale", (1, 1, 1))))
        qx, qy, qz, qw = n.get("rotation", (0, 0, 0, 1))
        tx, ty, tz = 2 * (qy * z - qz * y), 2 * (qz * x - qx * z), 2 * (qx * y - qy * x)
        x, y, z = x + qw * tx + qy * tz - qz * ty, y + qw * ty + qz * tx - qx * tz, z + qw * tz + qx * ty - qy * tx
        return tuple(a + b for a, b in zip((x, y, z), n.get("translation", (0, 0, 0))))

    def accessor(self, index):
        a = self.tree["accessors"][index]
        view = self.tree["bufferViews"][a["bufferView"]]
        width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        kind = {5126: "f", 5125: "I", 5123: "H"}[a["componentType"]]
        start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        flat = struct.unpack_from(f"<{a['count'] * width}{kind}", self.binary, start)
        return [flat[i:i + width] for i in range(0, len(flat), width)]

    def primitives(self, i):
        n = self.nodes[i]
        return self.tree["meshes"][n["mesh"]]["primitives"] if "mesh" in n else []

    def points(self, name, upto=None):
        """Corners of everything under a node, in the space of the ancestor `upto` (or the world)."""
        out = []
        for i in self.under(self.names[name]):
            at, transforms = i, []
            while at is not None and self.nodes[at]["name"] != upto:
                if any(key in self.nodes[at] for key in ("translation", "rotation", "scale")):
                    transforms.append(at)
                at = self.parent.get(at)
            for primitive in self.primitives(i):
                for p in self.accessor(primitive["attributes"]["POSITION"]):
                    for at in transforms:
                        p = self.move(at, p)
                    out.append(p)
        return out

    def triangles(self, skip=()):
        return sum(self.tree["accessors"][p["indices"]]["count"] // 3 for i, n in enumerate(self.nodes)
                   if not n["name"].startswith(tuple(skip) or ("\0",)) for p in self.primitives(i))

    def surfaces(self, skip=()):
        return sum(len(self.primitives(i)) for i, n in enumerate(self.nodes) if not n["name"].startswith(tuple(skip) or ("\0",)))


def bounds(points):
    return [(min(p[k] for p in points), max(p[k] for p in points)) for k in range(3)]


def ship(path):
    key = path.name.removesuffix(".glb.gz")
    name, far = key.removesuffix("_far"), key.endswith("_far")
    m = Model(path)

    def want(good, message):
        expect(good, f"{path.name}: {message}")
    accessors = m.tree["accessors"]
    for mesh in m.tree["meshes"]:
        for part in mesh["primitives"]:
            attrs = part["attributes"]
            want("indices" in part and {"NORMAL", "POSITION", "TEXCOORD_0", "COLOR_0"} <= attrs.keys(), "missing mesh data")
            colour = accessors[attrs["COLOR_0"]]
            index = accessors[part["indices"]]
            view = m.tree["bufferViews"][index["bufferView"]]
            indices = np.frombuffer(m.binary, {5123: "<u2", 5125: "<u4"}[index["componentType"]],
                                    index["count"], view["byteOffset"])
            want(len(indices) % 3 == 0 and indices.max() < colour["count"], "invalid triangle indices")
            want(colour["componentType"] == 5121 and colour["normalized"], "colours must be normalized bytes")
            for attr, index in attrs.items():
                entry = accessors[index]
                want(entry["count"] == colour["count"], f"{attr} count is wrong")
                view = m.tree["bufferViews"][entry["bufferView"]]
                want(view.get("byteStride", 0) * entry["count"] == view["byteLength"], f"bad stride on {attr}")
                if entry["componentType"] == 5126:
                    data = np.frombuffer(m.binary, "<f4", view["byteLength"] // 4, view["byteOffset"])
                    want(np.isfinite(data).all(), f"invalid {attr}")
    if name in WRECKS:
        _, y, z = bounds(m.points(name))
        want(y[0] < 0 < y[1] and 32 < z[1] - z[0] < 36, "wreck is misplaced")
        want(0 < m.triangles() <= 15000, "wreck over budget")
        print(f"  {key:24} {m.triangles():6} triangles")
        return
    family, _, length, guns = SHIPS[name]
    needed = ["Hull", "Body", "Rigging", "Guns", "Flag", "Cloth", "Wreck", "Wreck_0", "Wreck_1", "Wreck_2"]
    missing = [n for n in needed if n not in m.names]
    want(not missing, f"missing nodes {missing}")
    if missing:
        return
    want(set(m.children("Hull")) == {"Body", "Rigging"}, "wrong hull children")
    want(set(m.children("Wreck")) == {f"Wreck_{i}" for i in range(3)}, "wrong damage children")
    want(m.nodes[m.names["Guns"]]["extras"]["count"] == guns, "wrong battery")
    body = m.points("Body")
    x, y, z = bounds(body)
    want(abs(z[0] + length / 2) < 0.02 and abs(z[1] - length / 2) < 0.02, f"hull runs {z}, not {length} m about the middle")
    want(abs(x[0] + x[1]) < 0.05, "hull is not centred")
    want(y[0] < -1 < 1 < y[1], "the waterline is not at 0")
    bow = [p for p in body if p[2] < -length / 2 + 1]
    want(max(abs(p[0]) for p in bow) < 1.8, "the bow does not point along -Z")
    want(SHIP_PAINTS <= set(m.materials) <= TEXTURES | {"flag", "glass"}, f"materials are {sorted(m.materials)}")
    count = sum(bool(re.fullmatch(r"Yard_\d+", n)) for n in m.names)
    want(count >= (2 if family == "pinnace" else 3), "missing sails")
    kinds = []
    for i in range(count):
        want({f"Yard_{i}", f"Sail_{i}", f"Torn_{i}"} <= set(m.names), f"sail {i} is not complete")
        kind = m.nodes[m.names[f"Yard_{i}"]].get("extras", {}).get("kind")
        want(kind in ("square", "fore", "jib"), f"Yard_{i} has kind {kind}")
        want({f"Sail_{i}", f"Torn_{i}"} <= set(m.children(f"Yard_{i}")), f"Sail_{i} and Torn_{i} are not children of Yard_{i}")
        kinds.append(kind)
        if kind == "jib":
            want(m.children(f"Stay_{i}") == [f"Yard_{i}"], "jib must swing on a stay")
        else:
            want(f"Spar_{i}" in m.children(f"Yard_{i}"), "missing yard timber")
        own = lambda n: bounds(m.points(n, upto=f"Yard_{i}"))
        (x0, x1), (y0, y1), (z0, z1) = own(f"Sail_{i}")
        want(y0 < -1.5 and (kind == "fore" or y1 < .4), f"Sail_{i} does not hang from its pivot")
        if kind == "square":
            want(z0 < -.4 and z1 < .1 and abs(x0 + x1) < .2, f"Sail_{i} does not belly forward")
        else:
            # A lateen is slung across the mast and its forward corner reaches past the pivot.
            want((kind == "fore" or z0 > -.1) and z1 > 1 and x1 > .3 and x0 > -.1, f"Sail_{i} has the wrong belly")
        for a, b in zip(own(f"Sail_{i}"), own(f"Torn_{i}")):
            want(abs(a[0] - b[0]) < 2.6 and abs(a[1] - b[1]) < 2.6, f"Torn_{i} has another outline than Sail_{i}")
    want(m.children("Flag") == ["Cloth"], "Flag must hold Cloth and nothing else")
    (_, _), (y0, y1), (z0, z1) = bounds(m.points("Cloth", upto="Flag"))
    want(z1 <= 0.01 and 4.5 < z1 - z0 < 5.6 and 2.7 < y1 - y0 < 3.3, "Cloth is not 5 x 3 m along -Z")
    uv = m.accessor(m.primitives(m.names["Cloth"])[0]["attributes"]["TEXCOORD_0"])
    want({(round(u), round(v)) for u, v in uv if u in (0, 1) and v in (0, 1)} == {(0, 0), (0, 1), (1, 0), (1, 1)}, "Cloth's UVs do not cover 0..1")
    x, _, _ = bounds(m.points("Guns"))
    want(x[0] < -length * .08 and x[1] > length * .08 and abs(x[0] + x[1]) < .01, "guns do not show on both sides")
    for material in m.tree["materials"]:
        if material["name"] in ("sail", "flag"):
            want(material.get("doubleSided"), f"{material['name']} is not two-sided")
    triangles = m.triangles()
    low, high = (3000, 6000) if far else (25000, 70000)
    want(low <= triangles <= high, f"{triangles} triangles outside {low} to {high}")
    if family in ("pinnace", "barque"):
        want(kinds[0] == "fore", "lateen must swing fore and aft")
    hidden = ("Torn_", "Wreck_")
    top = max(p[1] for p in m.points("Rigging"))
    print(f"  {key:24} {triangles:6} triangles, {m.triangles(hidden):6} when whole, {m.surfaces(hidden):3} surfaces, {count} sails, mast {top:.1f} m")
    return kinds


def town(path):
    m = Model(path)
    points = [p for i, n in enumerate(m.nodes) if i not in m.parent for p in m.points(n["name"])]
    x, y, z = bounds(points)
    name = path.name.split(".")[0]
    if name in ("fort_star", "fort_round", "governor_house"):
        expect("Flag" in m.names and "Cloth" in m.children("Flag"), f"{name}: flag missing")
    if name == "windmill":
        expect("Arms" in m.names, "windmill: Arms missing")
    for i in range(len(m.nodes)):
        for part in m.primitives(i):
            expect("TEXCOORD_0" in part["attributes"], f"{name}: missing UVs")
    limit = 14000 if name == "fort_star" else 10500 if name.startswith(("church", "governor")) else 6500
    expect(m.triangles() <= limit, f"{path.name}: {m.triangles()} triangles is over budget")
    expect(y[1] > 0.5, f"{path.name}: nothing above the ground")
    expect(y[0] > -8, f"{path.name}: base is far below the ground")
    if name == "dock":
        expect(abs(z[0] + 45) < 0.6 and z[1] < 1, f"dock: runs {z}, not 45 m along -Z")
    elif name in ("palm", "banana"):
        expect(any(abs(a) < 1 and abs(c) < 1 and b <= 0 for a, b, c in points), f"{name}: trunk misses the origin")
    else:
        expect(abs(x[0] + x[1]) < (x[1] - x[0]) * 0.4 and abs(z[0] + z[1]) < (z[1] - z[0]) * 0.5, f"{path.name}: origin is not at the middle of the base")
    print(f"  {path.stem:20} {m.triangles():6} triangles, {x[1] - x[0]:5.1f} wide, {y[1]:5.1f} high, {z[1] - z[0]:5.1f} deep   {' '.join(sorted(m.materials))}")


def picture(path, size, limit, clear=False):
    from PIL import Image
    if not path.exists():
        return expect(False, f"{path.name} is missing")
    image = Image.open(path)
    expect(image.size == size, f"{path.name} is {image.size}, not {size}")
    if clear:
        expect(image.mode in ("RGBA", "LA", "PA"), f"{path.name} has no transparency")
        alpha = image.convert("RGBA").getchannel("A")
        expect(alpha.getpixel((4, 4)) == 0 and alpha.getextrema()[1] > 250, f"{path.name} is not cut out")
    kb = path.stat().st_size / 1000
    expect(kb < limit, f"{path.name} is {kb:.0f} KB, over {limit}")
    print(f"  {path.stem:20} {image.size[0]} x {image.size[1]}, {kb:.0f} KB")


def main(args):
    art = pathlib.Path(args[0]) if args else pathlib.Path(__file__).parents[2] / "game/art"
    parts = args[1:] or ["ships", "towns", "scenes"]
    if "ships" in parts:
        print("Ships")
        from PIL import Image
        expect(len(SHIPS) == 27 and len(WRECKS) == 3, "incomplete order book")
        for name in (*SHIPS, *WRECKS):
            kinds = []
            for suffix in ([""] if name in WRECKS else ["", "_far"]):
                path = art / f"ships/{name}{suffix}.glb.gz"
                if path.exists():
                    kinds.append(ship(path))
                else:
                    expect(False, f"{path.name} is missing")
            if len(kinds) == 2:
                expect(kinds[0] == kinds[1], f"{name} changes rig in the distance")
        for name in sorted(TEXTURES):
            for kind in ("colour", "normal", "rough"):
                path = art / f"textures/{name}_{kind}.jpg"
                if not path.exists():
                    expect(False, f"{path.name} is missing")
                    continue
                with Image.open(path) as im:
                    expect(max(im.size) <= 2048 and im.format == "JPEG", f"wrong picture size or type for {path}")
                    im.verify()
    if "towns" in parts:
        print("Town parts")
        for name in TOWNS:
            path = art / f"towns/{name}.glb.gz"
            town(path) if path.exists() else expect(False, f"{path.name} is missing")
        from ground import CHANNELS, SURFACES
        pictures = art / "textures"
        for key, n in SURFACES.items():
            for layer in ("colour", "normal", "rough"):
                side = min(n, 512) if layer == "rough" else n
                picture(pictures / f"{key}_{layer}.jpg", (side, side), 1800)
        for key, n in CHANNELS.items():
            picture(pictures / f"{key}.jpg", (n, n), 1200)
        picture(pictures / "leaves.png", (2048, 2048), 5500, clear=True)
        expect(sum(p.stat().st_size for p in (art / "towns").glob("*")) < 40e6, "Town models exceed 40 MB")
        surfaces = set(SURFACES) | set(CHANNELS) | {"leaves"}
        expect(sum(p.stat().st_size for p in pictures.glob("*") if p.stem.split("_")[0] in surfaces) < 25e6, "World textures exceed 25 MB")
    if "scenes" in parts:
        print("Scenes and portraits")
        for name in SCENES:
            picture(art / f"scenes/{name}.jpg", (2048, 1280) if name == "chart_paper" else (1920, 1080), 600)
        for name in PORTRAITS:
            picture(art / f"portraits/{name}.png", (512, 640), 400, clear=True)
    expect((art / ".gdignore").exists(), "game/art/.gdignore is missing, so the editor would import these files")
    total = sum(p.stat().st_size for p in art.rglob("*") if p.is_file()) / 1e6
    ship_bytes = sum(p.stat().st_size for p in (art / "ships").glob("*"))
    paint_bytes = sum(p.stat().st_size for p in (art / "textures").glob("*") if p.stem.split("_")[0] in TEXTURES)
    expect(ship_bytes < 70e6, "Ship models exceed 70 MB")
    expect(paint_bytes < 25e6, "Ship textures exceed 25 MB")
    expect(total < 90, f"game/art is {total:.1f} MB, over 90")
    print(f"game/art is {total:.1f} MB")
    for problem in problems:
        print("WRONG:", problem, file=sys.stderr)
    sys.exit(bool(problems))


main(sys.argv[1:])
