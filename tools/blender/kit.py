"""Shared carving tools: a small mesh builder, the paint box and the glTF export.

Everything here works in Blender's axes: +X is starboard, +Y is ahead, +Z is up.
The export turns that into Godot's: +X starboard, -Z ahead, +Y up.
"""
import math
import random

import bpy
import mathutils
from mathutils import Matrix, Vector

# Flat colours. The game replaces some of these by nation, looking them up by name.
PAINT = {
    # ships
    "planks": "b5692f", "band": "b5402c", "trim": "f0c268", "deck": "dcb47c", "spar": "8d5a33",
    "sail": "f6ecd4", "iron": "34343a", "glass": "ffd27a", "flag": "fbf7ea",
    # towns
    "wall": "f4ead6", "brick": "c4694a", "plaster": "f0d9a8", "roof": "cc6238", "slate": "5f7486", "thatch": "cfa657",
    "stone": "cfc3a8", "wood": "9a6a41", "timber": "6b452b", "leaf": "5f9a4c", "leafdark": "3f7a55", "sand": "ecd39b",
    "rock": "9c9484", "shutter": "3f7a55", "door": "7a3f2a", "cloth_red": "c84f37", "cloth_blue": "3f7f93",
    "cloth_yellow": "eeb74a", "foam": "f3f7ee", "gold": "f0bf57", "dark": "2f2a28", "water": "3d8f98",
    # more for towns, by craft.py
    "rubble": "d2c2a0", "shingle": "a8794c", "bark": "b79a72", "pane": "8fb0b4", "leaves": "ffffff", "ironwork": "3a3a40", "cord": "b99a68", "fin": "52758b", "feather": "fff8e4",
    # scenes only
    "sea": "4c9aa0", "earth": "c99f6a", "hill": "8aa86a", "cobble": "d9c49c", "paper": "f3e7c9", "sky": "f3e7c9", "figure": "3a312b",
    "skin": "2b2620", "lamp": "ffd98a", "blue": "3f6f8f", "cream": "f6ecd4", "ember": "f08a3c",
}
TWO_SIDED = {"sail", "flag", "cloth_red", "cloth_blue", "cloth_yellow", "leaf", "leafdark"}
GLOW = {"glass": 0.35, "lamp": 0.6, "sail": 0.1}


def linear(hexcode):
    def one(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(one(int(hexcode[i:i + 2], 16) / 255) for i in (0, 2, 4))


def material(name):
    """One flat paint. Vertex shades multiply it, which is how planks and stones differ a little."""
    found = bpy.data.materials.get(name)
    if found:
        return found
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    made.use_backface_culling = name not in TWO_SIDED
    nodes, links = made.node_tree.nodes, made.node_tree.links
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    colour = (*linear(PAINT[name]), 1)
    shader.inputs["Roughness"].default_value = 0.85
    shader.inputs["Metallic"].default_value = 0
    shade = nodes.new("ShaderNodeVertexColor")
    shade.layer_name = "Shade"
    mix = nodes.new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value = 1
    a, b = [s for s in mix.inputs if s.type == "RGBA"]
    a.default_value = colour
    links.new(shade.outputs["Color"], b)
    links.new([s for s in mix.outputs if s.type == "RGBA"][0], shader.inputs["Base Color"])
    if name in GLOW:
        shader.inputs["Emission Color"].default_value = colour
        shader.inputs["Emission Strength"].default_value = GLOW[name]
    made.diffuse_color = colour
    return made


def fresh():
    """An empty Blender file, so every model is built from nothing."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def lerp(a, b, t):
    return a + (b - a) * t


def curve(points, x):
    """Smooth curve through (x, y) points, flat beyond the ends. Never overshoots."""
    if x <= points[0][0]:
        return points[0][1]
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        if x <= x1:
            t = (x - x0) / (x1 - x0)
            i = points.index((x0, y0))
            before = points[i - 1] if i > 0 else (x0, y0)
            after = points[i + 2] if i + 2 < len(points) else (x1, y1)

            def slope(p, q, r):
                left = (q[1] - p[1]) / (q[0] - p[0]) if q[0] != p[0] else None
                right = (r[1] - q[1]) / (r[0] - q[0]) if r[0] != q[0] else None
                if left is None or right is None:
                    return left if right is None else right
                return 0 if left * right <= 0 else 2 * left * right / (left + right)
            m0, m1 = slope(before, (x0, y0), (x1, y1)) * (x1 - x0), slope((x0, y0), (x1, y1), after) * (x1 - x0)
            return ((2 * t**3 - 3 * t**2 + 1) * y0 + (t**3 - 2 * t**2 + t) * m0
                    + (-2 * t**3 + 3 * t**2) * y1 + (t**3 - t**2) * m1)
    return points[-1][1]


class Block:
    """A heap of flat facets, each with a paint and a shade."""

    def __init__(self, seed=1, far=False):
        self.verts, self.faces, self.paints, self.shades, self.uvs = [], [], [], [], []
        self.smooth = []
        self.random = random.Random(seed)
        self.far = far

    # --- facets -------------------------------------------------------------------------------

    def vary(self, amount=0.06):
        return 1 - self.random.random() * amount * 2

    def face(self, points, paint, shade=1.0, out=None, uv=None, smooth=False):
        """One facet. `out` is a direction it must face."""
        points = [Vector(p) for p in points]
        shades = list(shade) if isinstance(shade, (list, tuple)) else [shade] * len(points)
        if out is not None:
            normal = Vector()
            for p, q in zip(points, points[1:] + points[:1]):
                normal += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
            if normal.dot(Vector(out)) < 0:
                points.reverse()
                shades.reverse()
                uv = list(reversed(uv)) if uv else uv
        start = len(self.verts)
        self.verts += points
        self.faces.append(tuple(range(start, start + len(points))))
        self.paints.append(paint)
        self.shades.append(shades)
        self.uvs.append(uv)
        self.smooth.append(smooth)

    def solid(self, faces, paint, shade=1.0, vary=0.0):
        """A closed shape. Works out which way is out by itself."""
        volume = sum(Vector(f[0]).dot(Vector(f[i]).cross(Vector(f[i + 1]))) for f in faces for i in range(1, len(f) - 1))
        shade *= 1 - self.random.random() * vary
        for f in faces:
            self.face(f if volume > 0 else list(reversed(f)), paint, shade)

    def add(self, other, at=(0, 0, 0), turn=0, scale=1.0, matrix=None):
        """Copies another block in. `turn` is degrees about the vertical."""
        if matrix is None:
            matrix = Matrix.Translation(at) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Diagonal(
                (*(scale if isinstance(scale, tuple) else (scale,) * 3), 1))
        flip = matrix.determinant() < 0
        start = len(self.verts)
        self.verts += [matrix @ v for v in other.verts]
        for f, p, s, uv, sm in zip(other.faces, other.paints, other.shades, other.uvs, other.smooth):
            f = tuple(i + start for i in f)
            self.faces.append(tuple(reversed(f)) if flip else f)
            self.paints.append(p)
            self.shades.append(list(reversed(s)) if flip else list(s))
            self.uvs.append(list(reversed(uv)) if flip and uv else uv)
            self.smooth.append(sm)
        return self

    def repaint(self, swaps):
        self.paints = [swaps.get(p, p) for p in self.paints]
        return self

    # --- solids -------------------------------------------------------------------------------

    def loft(self, rings, paint, shade=1.0, caps=True, vary=0.0, per_side=None):
        """Joins rings of equal length. `per_side` varies the shade of each facet."""
        faces = []
        n = len(rings[0])
        for a, b in zip(rings, rings[1:]):
            faces += [[a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]] for i in range(n)]
        if caps:
            faces += [list(reversed(rings[0])), list(rings[-1])]
        if per_side is None:
            self.solid(faces, paint, shade, vary)
        else:
            closed = faces if caps else faces + [list(reversed(rings[0])), list(rings[-1])]
            volume = sum(Vector(f[0]).dot(Vector(f[i]).cross(Vector(f[i + 1]))) for f in closed for i in range(1, len(f) - 1))
            for f in faces:
                self.face(f if volume > 0 else list(reversed(f)), paint, shade * self.vary(per_side))

    def box(self, at, size, paint, shade=1.0, turn=0, bevel=0.0, taper=1.0, tilt=0.0, vary=0.0):
        """A box centred on `at`. `bevel` planes the edges off, `taper` narrows the top, `tilt` leans it about X."""
        sx, sy, sz = (s / 2 for s in size)

        def ring(z, inset, t):
            x, y = sx * t - inset, sy * t - inset
            if bevel and not self.far:
                c = bevel
                return [(x, y - c, z), (x - c, y, z), (-x + c, y, z), (-x, y - c, z), (-x, -y + c, z), (-x + c, -y, z), (x - c, -y, z), (x, -y + c, z)]
            return [(x, y, z), (-x, y, z), (-x, -y, z), (x, -y, z)]
        if bevel and not self.far:
            top = [(x * (1 - bevel / max(sx * taper, 1e-6)), y * (1 - bevel / max(sy * taper, 1e-6)), sz) for x, y, _ in ring(sz, 0, taper)]
            rings = [ring(-sz, 0, 1), ring(sz - bevel, 0, lerp(1, taper, 1 - bevel / (2 * sz))), top]
        else:
            rings = [ring(-sz, 0, 1), ring(sz, 0, taper)]
        m = Matrix.Translation(at) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "X")
        self.loft([[m @ Vector(p) for p in r] for r in rings], paint, shade, vary=vary)

    def stick(self, a, b, r0, r1, paint, sides=6, shade=1.0, caps=True, per_side=None, twist=0.5):
        """A tapered round from a to b."""
        a, b = Vector(a), Vector(b)
        along = (b - a).normalized()
        across = along.cross(Vector((0, 0, 1)) if abs(along.z) < 0.9 else Vector((0, 1, 0))).normalized()
        up = across.cross(along)

        def ring(c, r):
            return [c + (across * math.cos(t) + up * math.sin(t)) * r
                    for t in ((i + twist) * 2 * math.pi / sides for i in range(sides))]
        self.loft([ring(a, r0), ring(b, r1)], paint, shade, caps, per_side=per_side)

    def lathe(self, at, profile, paint, sides=8, shade=1.0, twist=0.5, per_side=None, squash=(1, 1)):
        """Spins (radius, height) pairs about the vertical."""
        at = Vector(at)
        rings = [[at + Vector((math.cos(t) * r * squash[0], math.sin(t) * r * squash[1], z))
                  for t in ((i + twist) * 2 * math.pi / sides for i in range(sides))] for r, z in profile]
        self.loft(rings, paint, shade, per_side=per_side)

    def sweep(self, path, wide, high, paint, shade=1.0, up=(0, 0, 1), caps=True, vary=0.0, chamfer=0.0):
        """A rail of rectangular section along a path."""
        path = [Vector(p) for p in path]
        up = Vector(up)
        rings = []
        for i, p in enumerate(path):
            ahead = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            side = ahead.cross(up).normalized()
            top = side.cross(ahead).normalized() if abs(ahead.dot(up)) > 0.7 else up
            w, h = wide / 2, high / 2
            c = 0 if self.far else chamfer
            corners = [(w, -h), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h)] if c else [(w, -h), (w, h), (-w, h), (-w, -h)]
            rings.append([p + side * x + top * y for x, y in corners])
        self.loft(rings, paint, shade, caps, vary)

    def lump(self, at, size, paint, rough=0.18, detail=1, shade=1.0, vary=0.08, flat_base=False):
        """A faceted ball knocked out of shape: rocks, bushes, sacks."""
        verts, faces = icosphere(detail)
        size = size if isinstance(size, tuple) else (size,) * 3
        moved = []
        for v in verts:
            r = 1 + (self.random.random() - 0.5) * 2 * rough
            p = Vector((v[0] * size[0] * r, v[1] * size[1] * r, v[2] * size[2] * r))
            if flat_base:
                p.z = max(p.z, 0)
            moved.append(p + Vector(at))
        for f in faces:
            self.face([moved[i] for i in f], paint, shade * self.vary(vary))

    # --- Blender ------------------------------------------------------------------------------

    def triangles(self):
        return sum(len(f) - 2 for f in self.faces)

    def build(self, name, parent=None, at=(0, 0, 0), turn=None, extras=None):
        """Turns the facets into a Blender object."""
        mesh = bpy.data.meshes.new(name)
        verts, faces = self.verts, self.faces
        if any(self.smooth):
            verts, faces = weld(verts, faces)
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        order = sorted(set(self.paints), key=list(PAINT).index)
        for paint in order:
            mesh.materials.append(material(paint))
        shades, uvs = [], []
        layer = mesh.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER")
        for polygon, paint, shade, sm in zip(mesh.polygons, self.paints, self.shades, self.smooth):
            polygon.material_index = order.index(paint)
            polygon.use_smooth = sm
            for s in shade:
                shades += [s, s, s, 1]
        layer.data.foreach_set("color", shades)
        mesh.color_attributes.active_color = layer
        if any(self.uvs):
            for uv, f in zip(self.uvs, faces):
                for u, v in uv or [(0, 0)] * len(f):
                    uvs += [u, v]
            mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", uvs)
        thing = bpy.data.objects.new(name, mesh)
        return place(thing, parent, at, turn, extras)


def weld(verts, faces):
    seen, out, index = {}, [], []
    for v in verts:
        key = (round(v.x, 4), round(v.y, 4), round(v.z, 4))
        if key not in seen:
            seen[key] = len(out)
            out.append(v)
        index.append(seen[key])
    return out, [tuple(index[i] for i in f) for f in faces]


def place(thing, parent=None, at=(0, 0, 0), turn=None, extras=None):
    bpy.context.scene.collection.objects.link(thing)
    thing.parent = parent
    thing.location = at
    if turn is not None:
        thing.rotation_euler = turn
    for key, value in (extras or {}).items():
        thing[key] = value
    return thing


def pivot(name, parent=None, at=(0, 0, 0), turn=None, extras=None):
    """An empty node to turn things about."""
    return place(bpy.data.objects.new(name, None), parent, at, turn, extras)


_balls = {}


def icosphere(detail):
    if detail not in _balls:
        g = (1 + 5 ** 0.5) / 2
        verts = [Vector(v).normalized() for v in [(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g),
                                                  (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]]
        faces = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                 (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        for _ in range(detail):
            middle, new = {}, []

            def half(a, b):
                key = (min(a, b), max(a, b))
                if key not in middle:
                    middle[key] = len(verts)
                    verts.append(((verts[a] + verts[b]) / 2).normalized())
                return middle[key]
            for a, b, c in faces:
                ab, bc, ca = half(a, b), half(b, c), half(c, a)
                new += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
            faces = new
        _balls[detail] = (verts, faces)
    return _balls[detail]


def cut(outline, holes, spacing, rng):
    """Fills a ragged outline (in 0..1 squares) with triangles, leaving the holes open."""
    points, edges = [], []
    for loop in [outline, *holes]:
        start = len(points)
        points += [Vector(p) for p in loop]
        edges += [(start + i, start + (i + 1) % len(loop)) for i in range(len(loop))]
    nu, nv = spacing
    for i in range(1, nu):
        for j in range(1, nv):
            points.append(Vector((i / nu + (rng.random() - 0.5) * 0.02, j / nv + (rng.random() - 0.5) * 0.02)))
    verts, _, faces, *_ = mathutils.geometry.delaunay_2d_cdt(points, edges, [], 0, 1e-5)

    def inside(p, loop):
        hit = False
        for (x0, y0), (x1, y1) in zip(loop, loop[1:] + loop[:1]):
            if (y0 > p[1]) != (y1 > p[1]) and p[0] < (x1 - x0) * (p[1] - y0) / (y1 - y0) + x0:
                hit = not hit
        return hit
    kept = []
    for f in faces:
        middle = sum((verts[i] for i in f), Vector((0, 0))) / len(f)
        if inside(middle, outline) and not any(inside(middle, h) for h in holes):
            kept.append([tuple(verts[i]) for i in f])
    return kept


def export(path):
    bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB", export_yup=True, export_extras=True, export_animations=False,
                              export_vertex_color="MATERIAL", export_texcoords=True, export_normals=True, export_cameras=False,
                              export_lights=False, export_skins=False, export_morph=False, export_apply=False)
