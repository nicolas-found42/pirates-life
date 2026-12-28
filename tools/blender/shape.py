"""Carving tools for the ships: smooth shapes with proper surface maps, soft shading in the corners, and a compact file.

Axes are Blender's: +X is starboard, +Y is ahead, +Z is up. `write` turns them into Godot's: +X starboard, -Z ahead,
+Y up. Everything is held in numpy arrays and written straight to glTF, which keeps corners shared and files small.
"""
import gzip
import json
import math
import pathlib
import struct

import numpy as np

# Paint for each material: the colour its picture is multiplied by, whether both sides show, and how much it glows.
# The game recolours `band` by nation and paints the flag itself.
MATERIALS = {
    "planks": ("ffffff", False, 0), "band": ("33302f", False, 0), "trim": ("f2c063", False, 0), "deck": ("f0cf96", False, 0),
    "spar": ("cf8a4c", False, 0), "sail": ("fffaf0", True, 0.05), "iron": ("55565e", False, 0), "glass": ("ffd27a", False, 0.45),
    "flag": ("fbf7ea", True, 0), "carving": ("ffffff", False, 0), "rope": ("9c8660", False, 0), "keel": ("b59a78", False, 0),
}
# How many metres one tile of a surface covers, along the planks and across them.
TILE = {"planks": (8, 5.12), "band": (8, 5.12), "deck": (8, 4), "spar": (4, 2), "sail": (8, 8), "carving": (3.2, 3.2), "trim": (2.4, 1.2),
        "iron": (2, 2), "rope": (1.2, 0.3), "keel": (6, 5.12), "glass": (1, 1), "flag": (1, 1)}


def linear(hexcode):
    c = np.array([int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def paint(tint):
    """A tint as linear light: a hex colour, one number for a grey, or an array that is linear already."""
    if isinstance(tint, str):
        return linear(tint)
    tint = np.asarray(tint, float)
    return np.repeat(tint[..., None], 3, -1) if tint.ndim == 0 else tint


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def lerp(a, b, t):
    return a + (b - a) * t


class Curve:
    """A smooth line through (x, y) points, flat beyond the ends. It never overshoots."""

    def __init__(self, *points):
        self.x, self.y = np.array(points, float).T
        h, d = np.diff(self.x), np.diff(self.y) / np.diff(self.x)
        m = np.zeros(len(self.x))
        if len(d):
            m[0], m[-1] = d[0], d[-1]
            for i in range(1, len(d)):
                if d[i - 1] * d[i] > 0:
                    a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                    m[i] = (a + b) / (a / d[i - 1] + b / d[i])
        self.m = m

    def __call__(self, x):
        x = np.clip(np.asarray(x, float), self.x[0], self.x[-1])
        i = np.clip(np.searchsorted(self.x, x, "right") - 1, 0, max(len(self.x) - 2, 0))
        if len(self.x) == 1:
            return np.full(x.shape, self.y[0])
        h = self.x[i + 1] - self.x[i]
        t = (x - self.x[i]) / h
        return ((2 * t**3 - 3 * t**2 + 1) * self.y[i] + (t**3 - 2 * t**2 + t) * h * self.m[i]
                + (3 * t**2 - 2 * t**3) * self.y[i + 1] + (t**3 - t**2) * h * self.m[i + 1])


def turned(axis, degrees):
    """A 3 x 3 turn about X, Y or Z."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return np.array({"X": [[1, 0, 0], [0, c, -s], [0, s, c]], "Y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "Z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])


def frame(along, up=(0, 0, 1)):
    """A turn that points X along a direction and keeps Z near `up`."""
    x = unit(along)
    y = np.cross(up, x)
    y = unit(y) if np.linalg.norm(y) > 1e-6 else unit(np.cross((0, 1, 0), x))
    return np.array([x, y, np.cross(x, y)]).T


class Shape:
    """A heap of surfaces, kept apart by material."""

    def __init__(self, far=False, seed=1):
        self.far, self.random = far, np.random.default_rng(seed)
        self.parts = {}

    def put(self, material, points, faces, uv, tint=1.0, normal=None):
        """The one way in. `uv` is in metres; `tint` is one colour or one for each corner."""
        points, faces = np.asarray(points, float).reshape(-1, 3), np.asarray(faces, int).reshape(-1, 3)
        if normal is None:
            normal = np.zeros_like(points)
            a, b, c = (points[faces[:, i]] for i in range(3))
            n = np.cross(b - a, c - a)
            for i in range(3):
                np.add.at(normal, faces[:, i], n)
            normal = unit(normal)
        colour = np.broadcast_to(paint(tint), points.shape)
        self.parts.setdefault(material, []).append((points, normal, np.asarray(uv, float).reshape(-1, 2), np.array(colour), faces))

    def grid(self, material, p, tint=1.0, uv=None, out=None, smooth=True, wrap=False):
        """A sheet of points (rows, columns, 3), smooth all over. `out` is a direction it should face."""
        p = np.asarray(p, float)
        m, n = p.shape[:2]
        if uv is None:
            du = np.linalg.norm(np.diff(p, axis=0), axis=2).mean(1)
            dv = np.linalg.norm(np.diff(p, axis=1), axis=2).mean(0)
            u, v = np.r_[0, np.cumsum(du)], np.r_[0, np.cumsum(dv)]
            uv = np.dstack(np.meshgrid(u, v, indexing="ij"))
        uv = np.asarray(uv, float)
        colour = np.broadcast_to(paint(tint), (m, n, 3))
        i = np.arange((m - 1) * n).reshape(m - 1, n)[:, :-1].ravel()
        quads = np.stack([i, i + n, i + n + 1, i + 1], 1)
        flat = p.reshape(-1, 3)
        if out is not None:
            a, b, c, d = (flat[quads[:, k]] for k in range(4))
            if (np.cross(c - a, d - b) * np.asarray(out, float)).sum() < 0:
                quads = quads[:, ::-1]
        if not smooth:
            uv, colour = uv.reshape(-1, 2)[quads].reshape(-1, 2), colour.reshape(-1, 3)[quads].reshape(-1, 3)
            flat, quads = flat[quads].reshape(-1, 3), np.arange(len(quads) * 4).reshape(-1, 4)
        faces = np.r_[quads[:, [0, 1, 2]], quads[:, [0, 2, 3]]]
        a, b, c = (flat[faces[:, k]] for k in range(3))
        n_face = np.cross(b - a, c - a)
        good = np.linalg.norm(n_face, axis=1) > 1e-9
        faces, n_face = faces[good], n_face[good]
        normal = np.zeros_like(flat)
        for k in range(3):
            np.add.at(normal, faces[:, k], n_face)
        if wrap and smooth:  # the first and last columns are the same line
            sheet = normal.reshape(m, n, 3)
            sheet[:, 0] = sheet[:, -1] = sheet[:, 0] + sheet[:, -1]
        self.put(material, flat, faces, uv.reshape(-1, 2), colour.reshape(-1, 3), unit(normal))

    def quad(self, material, corners, tint=1.0, out=None, uv=None):
        a, b, c, d = np.asarray(corners, float)
        self.grid(material, [[a, d], [b, c]], tint, uv, out)

    def tube(self, material, path, radius, sides=8, tint=1.0, caps=True, squash=1.0):
        """A round of changing thickness along a path."""
        path = np.asarray(path, float)
        k = len(path)
        radius = np.broadcast_to(np.asarray(radius, float), k)
        ahead = unit(np.gradient(path, axis=0))
        side = np.cross(ahead[0], (0, 0, 1) if abs(ahead[0][2]) < 0.9 else (0, 1, 0))
        rings, around = [], np.linspace(0, 2 * np.pi, sides + 1) + np.pi / sides
        for i in range(k):
            side = unit(side - ahead[i] * np.dot(side, ahead[i]))
            top = np.cross(side, ahead[i])
            rings.append(path[i] + (np.outer(np.cos(around), side) + np.outer(np.sin(around), top) * squash) * radius[i])
        rings = np.array(rings)
        u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        size = max(radius.mean() * 2 * np.pi, 0.05)
        uv = np.dstack(np.meshgrid(u, np.linspace(0, size, sides + 1), indexing="ij"))
        t = paint(tint)
        self.grid(material, rings, t if t.ndim < 2 else np.repeat(t[:, None], sides + 1, 1), uv, wrap=True)
        if caps:
            for end, way in ((0, -ahead[0]), (-1, ahead[-1])):
                self.fan(material, rings[end, :-1], t if t.ndim < 2 else t[end], way)

    def fan(self, material, ring, tint=1.0, out=(0, 0, 1)):
        """A flat, bulging outline filled in."""
        ring = np.asarray(ring, float)
        n = len(ring)
        faces = np.array([(0, i, i + 1) for i in range(1, n - 1)])
        normal = np.cross(ring[1:-1] - ring[0], ring[2:] - ring[0]).sum(0)
        if np.dot(normal, out) < 0:
            faces, normal = faces[:, ::-1], -normal
        turn = frame(np.cross((0, 0, 1), normal) if abs(unit(normal)[2]) < 0.95 else (0, 1, 0), normal)
        flat = ring @ turn
        self.put(material, ring, faces, flat[:, :2], tint, np.broadcast_to(unit(normal), ring.shape))

    def slab(self, material, outline, thick, tint=1.0, edge=None, both=True):
        """A flat board cut to any outline, centred on it. `edge` is (material, tint) for its rim."""
        from mathutils.geometry import tessellate_polygon
        outline, thick = np.asarray(outline, float), np.asarray(thick, float)
        n = len(outline)
        normal = unit(thick)
        turn = frame(np.cross((0, 0, 1), normal) if abs(normal[2]) < 0.95 else (0, 1, 0), normal)
        flat = (outline @ turn)[:, :2]
        faces = np.array(tessellate_polygon([[tuple(p) + (0,) for p in flat]]))
        a, b, c = (flat[faces[:, k]] for k in range(3))
        area = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
        faces[area < 0] = faces[area < 0][:, ::-1]
        self.put(material, outline + thick / 2, faces, flat, tint, np.broadcast_to(normal, outline.shape))
        if both:
            self.put(material, outline - thick / 2, faces[:, ::-1], flat, tint, np.broadcast_to(-normal, outline.shape))
        loop = np.r_[outline, outline[:1]]
        area = np.sum(flat[:, 0] * np.roll(flat[:, 1], -1) - flat[:, 1] * np.roll(flat[:, 0], -1))
        rim = np.stack([loop - thick / 2, loop + thick / 2], 1)
        material, tint = edge or (material, tint)
        self.grid(material, rim if area > 0 else rim[::-1], tint, smooth=False)

    def sweep(self, material, path, profile, up=(0, 0, 1), tint=1.0, caps=True, open_side=None, side=None):
        """A moulding: a flat profile of (across, up) corners drawn along a path. Smooth along, crisp across."""
        path = np.asarray(path, float)
        ahead = unit(np.gradient(path, axis=0))
        across = unit(np.cross(ahead, np.asarray(up, float))) if side is None else np.broadcast_to(np.asarray(side, float), path.shape)
        top = unit(np.cross(across, ahead)) if side is None else np.broadcast_to(np.asarray(up, float), path.shape)
        profile = np.asarray(profile, float)
        if np.sum(profile[:, 0] * np.roll(profile[:, 1], -1) - profile[:, 1] * np.roll(profile[:, 0], -1)) < 0:
            profile = profile[::-1]
        rings = path[:, None] + across[:, None] * profile[None, :, :1] + top[:, None] * profile[None, :, 1:]
        u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        v, t, n = 0.0, paint(tint), len(profile)
        middle = profile.mean(0)
        for i in range(n):
            j = (i + 1) % n
            wide = float(np.linalg.norm(profile[j] - profile[i]))
            if i != open_side and wide > 1e-6:
                uv = np.stack([np.stack([u, np.full_like(u, v)], 1), np.stack([u, np.full_like(u, v + wide)], 1)], 1)
                edge = (profile[i] + profile[j]) / 2 - middle
                a, b = profile[i], profile[j]
                face = np.array([b[1] - a[1], a[0] - b[0]])
                face = face if face @ edge > 0 else -face
                self.grid(material, np.stack([rings[:, i], rings[:, j]], 1), t if t.ndim < 2 else np.repeat(t[:, None], 2, 1), uv,
                          out=across[len(path) // 2] * face[0] + top[len(path) // 2] * face[1])
            v += wide
        if caps:
            self.fan(material, rings[0], t if t.ndim < 2 else t[0], -ahead[0])
            self.fan(material, rings[-1], t if t.ndim < 2 else t[-1], ahead[-1])

    def box(self, material, at, size, tint=1.0, turn=0.0, tilt=0.0, lean=0.0, taper=1.0, basis=None, skip=""):
        """A block centred on `at`, its grain along its longest side. `skip` leaves out hidden sides, such as "-z"."""
        half = np.asarray(size, float) / 2
        basis = turned("Z", turn) @ turned("X", tilt) @ turned("Y", lean) if basis is None else basis
        at = np.asarray(at, float)
        for axis in range(3):
            for sign in (1, -1):
                name = "xyz"[axis]
                if ("+" if sign > 0 else "-") + name in skip:
                    continue
                a, b = (axis + 1) % 3, (axis + 2) % 3
                if half[b] > half[a]:
                    a, b = b, a
                corners = np.zeros((2, 2, 3))
                corners[..., axis] = sign * half[axis]
                corners[..., a] = np.array([[-1, -1], [1, 1]]) * half[a]
                corners[..., b] = np.array([[-1, 1], [-1, 1]]) * half[b]
                if taper != 1:
                    corners[..., :2] *= np.where(corners[..., 2:] > 0, taper, 1)
                out = np.zeros(3)
                out[axis] = sign
                uv = np.stack([corners[..., a] + at[a], corners[..., b] + at[b]], -1)
                self.grid(material, corners @ basis.T + at, tint, uv, out=basis @ out)

    def lathe(self, material, at, profile, sides=10, tint=1.0, basis=None, squash=(1, 1)):
        """Spins (radius, height) pairs about the vertical, or about Z of `basis`. None in the list makes a crisp edge."""
        at, basis = np.asarray(at, float), np.eye(3) if basis is None else basis
        around = np.linspace(0, 2 * np.pi, sides + 1) + np.pi / sides
        runs, run = [], []
        for p in profile:
            if p is None:
                runs.append(run)
                run = [run[-1]]
            else:
                run.append(p)
        runs.append(run)
        v = 0.0
        for run in runs:
            r, z = np.array(run, float).T
            rings = np.stack([np.outer(r, np.cos(around)) * squash[0], np.outer(r, np.sin(around)) * squash[1], np.repeat(z[:, None], sides + 1, 1)], -1)
            down = v + np.r_[0, np.cumsum(np.hypot(np.diff(r), np.diff(z)))]
            v = down[-1]
            uv = np.dstack(np.meshgrid(np.linspace(0, 2 * np.pi * max(r.max(), 0.05), sides + 1), down, indexing="ij")).transpose(1, 0, 2)
            self.grid(material, (rings @ basis.T + at)[:, ::-1], tint, uv[:, ::-1], wrap=True)

    def ball(self, material, at, size, sides=8, tint=1.0, basis=None):
        size = np.broadcast_to(np.asarray(size, float), 3)
        a = np.linspace(-np.pi / 2, np.pi / 2, max(4, sides // 2 + 1))
        basis = (np.eye(3) if basis is None else basis) @ np.diag(size / size[2])
        self.lathe(material, at, np.stack([np.cos(a) * size[2], np.sin(a) * size[2]], 1), sides, tint, basis)

    def add(self, other, at=(0, 0, 0), turn=0.0, scale=1.0, basis=None, tint=None):
        """Copies another shape in, once or, if `at` has many rows, many times."""
        basis = turned("Z", turn) if basis is None else np.asarray(basis, float)
        scale = np.broadcast_to(np.asarray(scale, float), 3)
        full = basis * scale
        flip = np.linalg.det(full) < 0
        back = np.linalg.inv(full).T
        for material, chunks in other.parts.items():
            for p, n, uv, c, f in chunks:
                p2, n2 = p @ full.T, unit(n @ back.T)
                for spot in np.asarray(at, float).reshape(-1, 3):
                    self.parts.setdefault(material, []).append((p2 + spot, n2, uv, c if tint is None else c * paint(tint), f[:, ::-1] if flip else f))
        return self

    def mirror(self):
        """The same shape on the other side of the ship as well."""
        self.add(Shape(self.far).add(self), scale=(-1, 1, 1))
        return self

    # --- finishing ----------------------------------------------------------------------------

    def triangles(self):
        return sum(len(chunk[4]) for chunks in self.parts.values() for chunk in chunks)

    def joined(self):
        """One set of arrays for each material."""
        out = {}
        for material in sorted(self.parts, key=list(MATERIALS).index):
            chunks, start = self.parts[material], 0
            faces = []
            for chunk in chunks:
                faces.append(chunk[4] + start)
                start += len(chunk[0])
            out[material] = [np.concatenate([chunk[i] for chunk in chunks]) for i in range(4)] + [np.concatenate(faces)]
        return out

    def points(self):
        return np.concatenate([chunk[0] for chunks in self.parts.values() for chunk in chunks])

    def stretch(self, grow, shift):
        """Moves everything along the ship: y becomes y * grow + shift."""
        for chunks in self.parts.values():
            for i, chunk in enumerate(chunks):
                p = chunk[0].copy()
                p[:, 1] = p[:, 1] * grow + shift
                normal = unit(chunk[1] / (1, grow, 1))
                chunks[i] = (p, normal, *chunk[2:])


def rays(n):
    """Evenly spread directions over a dome about +Z, thicker towards the top."""
    i = np.arange(n) + 0.5
    r, a = np.sqrt(i / n), i * np.pi * (3 - 5 ** 0.5)
    return np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / n)], 1)


def occlude(shapes, reach=3.2, count=16, depth=0.72):
    """Darkens corners and covered places in the vertex colours: under boats, behind bulwarks, below galleries."""
    from mathutils.bvhtree import BVHTree
    solid = [chunk for shape in shapes for m, chunks in shape.parts.items() if m not in ("rope", "sail") for chunk in chunks]
    points, faces, start = [], [], 0
    for p, _, _, _, f in solid:
        points.append(p)
        faces.append(f + start)
        start += len(p)
    tree = BVHTree.FromPolygons(np.concatenate(points).tolist(), np.concatenate(faces).tolist(), all_triangles=True)
    dome, cast = rays(count), tree.ray_cast
    for shape in shapes:
        for name, (p, n, uv, c, f) in shape.joined().items():
            if name in ("rope", "glass"):
                continue
            pole = np.where(abs(n[:, 2:]) < 0.9, (0, 0, 1), (1, 0, 0))
            x = unit(np.cross(n, pole))
            axes = np.stack([x, np.cross(n, x), n], 1)
            shade = np.ones(len(p))
            for i, (origin, directions) in enumerate(zip((p + n * 0.025).tolist(), dome @ axes)):
                distances = (cast(origin, way, reach)[3] for way in directions.tolist())
                shade[i] -= depth * sum(1 - (d / reach) ** 1.5 for d in distances if d is not None) / count
            shape.parts[name] = [(p, n, uv, c * shade[:, None], f)]


# --- the file -------------------------------------------------------------------------------------


class Node:
    """A named place in the model, perhaps with a shape, turned about X by `lean` radians."""

    def __init__(self, name, parent=None, at=(0, 0, 0), lean=0.0, shape=None, extras=None):
        self.name, self.at, self.lean, self.shape, self.extras, self.children = name, np.asarray(at, float), lean, shape, extras, []
        if parent:
            parent.children.append(self)

    def every(self):
        yield self
        for child in self.children:
            yield from child.every()


def godot(v):
    return np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1)


def tangents(p, n, uv, f):
    """The direction each surface's planks run in, which the game needs to light its bumps."""
    e1, e2 = p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]
    d1, d2 = uv[f[:, 1]] - uv[f[:, 0]], uv[f[:, 2]] - uv[f[:, 0]]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    k = np.where(np.abs(det) > 1e-12, 1 / np.where(det == 0, 1, det), 0)[:, None]
    along, down = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * k, (e2 * d1[:, :1] - e1 * d2[:, :1]) * k
    t, b = np.zeros_like(p), np.zeros_like(p)
    for i in range(3):
        np.add.at(t, f[:, i], along)
        np.add.at(b, f[:, i], down)
    t -= n * (t * n).sum(1, keepdims=True)
    weak = np.linalg.norm(t, axis=1) < 1e-9
    t[weak] = np.cross(n[weak], (0.31, 0.95, 0.05))
    side = np.where((np.cross(n, unit(t)) * -b).sum(1) < 0, -1.0, 1.0)  # pictures count downwards, bumps upwards
    return np.c_[unit(t), side]


def rounded(a, step):
    """Fewer digits squeeze much smaller, and the nearest millimetre is plenty here."""
    return (np.round(a * step) / step).astype("<f4")


def write(root, path):
    """Saves a tree of nodes as glTF, squeezed if the name ends in .gz. The same tree always gives the same bytes."""
    tree = {"asset": {"version": "2.0", "generator": "On the Account shipyard"}, "scene": 0, "scenes": [{"nodes": [0]}],
            "nodes": [], "meshes": [], "materials": [], "accessors": [], "bufferViews": []}
    blob, places = bytearray(), {}

    def view(a, target):
        while len(blob) % 4:
            blob.append(0)
        tree["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes, "target": target})
        if target == 34962:
            tree["bufferViews"][-1]["byteStride"] = a.nbytes // len(a)
        blob.extend(a.tobytes())
        return len(tree["bufferViews"]) - 1

    def accessor(a, kind, code, target=34962, **more):
        tree["accessors"].append({"bufferView": view(a, target), "componentType": code, "count": len(a), "type": kind, **more})
        return len(tree["accessors"]) - 1

    def material(name):
        if name not in places:
            colour, both, glow = MATERIALS[name]
            made = {"name": name, "pbrMetallicRoughness": {"baseColorFactor": [*(round(float(x), 5) for x in linear(colour)), 1], "metallicFactor": 0, "roughnessFactor": 0.85}}
            if both:
                made["doubleSided"] = True
            if glow:
                made["emissiveFactor"] = [round(float(x) * glow, 5) for x in linear(colour)]
            places[name] = len(tree["materials"])
            tree["materials"].append(made)
        return places[name]

    def lay(node):
        here = len(tree["nodes"])
        entry = {"name": node.name}
        tree["nodes"].append(entry)
        if node.at.any():
            entry["translation"] = [round(float(x), 4) for x in godot(node.at)]
        if node.lean:
            entry["rotation"] = [round(math.sin(node.lean / 2), 6), 0, 0, round(math.cos(node.lean / 2), 6)]
        if node.extras:
            entry["extras"] = node.extras
        if node.shape and node.shape.parts:
            surfaces = []
            for name, (p, n, uv, c, f) in node.shape.joined().items():
                # At a pole or the clew of a sail the last two corners can meet.
                used, indices = np.unique(f.ravel(), return_inverse=True)
                f = indices.reshape(-1, 3)
                p, n, uv, c = p[used], n[used], uv[used], c[used]
                tile = np.array(TILE[name])
                p, n, uv = godot(p), godot(n), uv / tile
                spots = rounded(p, 1024)
                box = {"min": [float(x) for x in spots.min(0)], "max": [float(x) for x in spots.max(0)]}
                byte = np.c_[np.clip(np.round(c * 255), 0, 255), np.full(len(c), 255)].astype("u1")
                attributes = {"POSITION": accessor(spots, "VEC3", 5126, **box), "NORMAL": accessor(n.astype("<f4"), "VEC3", 5126)}
                if name not in ("glass", "flag"):
                    attributes["TANGENT"] = accessor(tangents(p, n, uv, f).astype("<f4"), "VEC4", 5126)
                attributes["TEXCOORD_0"] = accessor(rounded(uv, 2048), "VEC2", 5126)
                attributes["COLOR_0"] = accessor(byte, "VEC4", 5121, normalized=True)
                small = len(p) < 65536
                index = accessor(f.ravel().astype("<u2" if small else "<u4"), "SCALAR", 5123 if small else 5125, 34963)
                surfaces.append({"attributes": attributes, "indices": index, "material": material(name)})
            entry["mesh"] = len(tree["meshes"])
            tree["meshes"].append({"name": node.name, "primitives": surfaces})
        kids = [lay(child) for child in node.children]
        if kids:
            entry["children"] = kids
        return here

    lay(root)
    while len(blob) % 4:
        blob.append(0)
    tree["buffers"] = [{"byteLength": len(blob)}]
    text = json.dumps(tree, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    whole = (struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)) + struct.pack("<I4s", len(text), b"JSON") + text
             + struct.pack("<I4s", len(blob), b"BIN\0") + bytes(blob))
    path = pathlib.Path(path)
    path.write_bytes(gzip.compress(whole, 6, mtime=0) if path.suffix == ".gz" else whole)
