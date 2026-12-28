"""What towns and plants are made with: walls that know how their stone runs, corners that gather shade, and leaves cut from one sheet.

A Work is a Block that also lays the pictures from ground.py over its facets, in metres, and shades itself where light is hemmed in.
"""
import math

import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import kit
from ground import LEAVES, SPANS
from kit import Block, lerp, material, pivot, place, weld

SIDES = (1, -1)
GRAINED = {"wood", "timber", "door"}
ROWS = {"roof": 14, "slate": 18, "shingle": 16, "thatch": 5}  # rows in one repeat of each picture
PLAIN = False  # for the painted menu pictures, which know only flat colours: no leaf cards, and lamps lit

kit.TWO_SIDED.add("leaves")


def tinted(hexcode, paint):
    """The shade that turns one of the paints into another colour."""
    return tuple(a / max(b, 1e-3) for a, b in zip(kit.linear(hexcode), kit.linear(kit.PAINT[paint])))


class Work(Block):
    def __init__(self, seed=1, far=False):
        super().__init__(seed, far)
        self.tints, self.normals = [], []
        self.tint, self.upright = (1, 1, 1), False
        self.shift = (self.random.random(), self.random.random())

    def face(self, points, paint, shade=1.0, out=None, uv=None, smooth=False, normals=None):
        super().face(points, paint, shade, out, uv, smooth)
        if self.uvs[-1] is None and paint in SPANS:
            self.uvs[-1] = self.lay([self.verts[i] for i in self.faces[-1]], paint)
        self.tints.append(self.tint)
        self.normals.append(normals)

    def lay(self, points, paint):
        """Lays a picture square to the ground, or along the grain of a timber."""
        normal = Vector()
        for p, q in zip(points, points[1:] + points[:1]):
            normal += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
        if normal.length < 1e-9:
            return [(0, 0)] * len(points)
        normal.normalize()
        if paint in GRAINED and not self.upright:
            u = max((q - p for p, q in zip(points, points[1:] + points[:1])), key=lambda e: e.length).normalized()
            v = normal.cross(u)
        elif abs(normal.z) > 0.96:
            u, v = Vector((1, 0, 0)), Vector((0, 1, 0))
        else:
            v = (Vector((0, 0, 1)) - normal * normal.z).normalized()
            u = v.cross(normal)
            if self.upright and paint in GRAINED:
                u, v = v, -u
        span = SPANS[paint]
        a, b = self.shift if paint not in ROWS else (0, 0)
        return [(p.dot(u) / span + a, p.dot(v) / span + b) for p in points]

    def add(self, other, at=(0, 0, 0), turn=0, scale=1.0, matrix=None):
        if matrix is None:
            matrix = Matrix.Translation(at) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Diagonal(
                (*(scale if isinstance(scale, tuple) else (scale,) * 3), 1))
        super().add(other, matrix=matrix)
        count = len(other.faces)
        self.tints += getattr(other, "tints", None) or [(1, 1, 1)] * count
        turn3, flip = matrix.to_3x3().inverted_safe().transposed(), matrix.determinant() < 0
        for given in getattr(other, "normals", None) or [None] * count:
            turned = [(turn3 @ Vector(n)).normalized() for n in given] if given else None
            self.normals.append(list(reversed(turned)) if turned and flip else turned)
        return self

    # --- finishing ----------------------------------------------------------------------------

    def split(self, biggest=2.7):
        """Cuts big walls into panels, so that shade can gather in their corners."""
        old = list(zip(self.faces, self.paints, self.shades, self.uvs, self.smooth, self.tints, self.normals))
        verts = self.verts
        self.verts = list(verts)
        self.faces, self.paints, self.shades, self.uvs, self.smooth, self.tints, self.normals = ([] for _ in range(7))

        def keep(*parts):
            for target, value in zip((self.faces, self.paints, self.shades, self.uvs, self.smooth, self.tints, self.normals), parts):
                target.append(value)
        for f, paint, shade, uv, smooth, tint, normals in old:
            if len(f) != 4 or paint == "leaves" or paint not in SPANS or normals:
                keep(f, paint, shade, uv, smooth, tint, normals)
                continue
            a, b, c, d = (verts[i] for i in f)
            nu = max(1, math.ceil(max((b - a).length, (c - d).length) / biggest))
            nv = max(1, math.ceil(max((d - a).length, (c - b).length) / biggest))
            if nu == nv == 1:
                keep(f, paint, shade, uv, smooth, tint, normals)
                continue

            def at(values, s, t):
                p, q, r, w = values
                return lerp(lerp(p, q, s), lerp(w, r, s), t) if not isinstance(p, tuple) else tuple(lerp(lerp(i, j, s), lerp(l, k, s), t) for i, j, k, l in zip(p, q, r, w))
            for i in range(nu):
                for j in range(nv):
                    corners = [(i / nu, j / nv), ((i + 1) / nu, j / nv), ((i + 1) / nu, (j + 1) / nv), (i / nu, (j + 1) / nv)]
                    start = len(self.verts)
                    self.verts += [at((a, b, c, d), *q) for q in corners]
                    keep(tuple(range(start, start + 4)), paint, [at(shade, *q) for q in corners], [at(uv, *q) for q in corners] if uv else None, smooth, tint, None)

    def hem(self, reach=3.2, rays=14, much=0.72, ground=0.0):
        """Darkens each corner by how much stands close in front of it: under eaves, behind steps, along the ground."""
        solid = [f for f, p in zip(self.faces, self.paints) if p not in ("leaves", "flag")]
        verts = list(self.verts)
        if ground is not None:
            n = len(verts)
            verts += [Vector((x, y, ground)) for x, y in ((-90, -90), (90, -90), (90, 90), (-90, 90))]
            solid = solid + [(n, n + 1, n + 2, n + 3)]
        tree = BVHTree.FromPolygons(verts, solid)
        way = []
        for i in range(rays):
            z = (i + 0.5) / rays
            a, r = i * 2.399963, math.sqrt(1 - z * z)
            way.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        known = {}
        for k, f in enumerate(self.faces):
            if self.paints[k] in ("leaves", "flag"):
                continue
            points = [self.verts[i] for i in f]
            middle = sum(points, Vector()) / len(points)
            normal = (points[1] - points[0]).cross(points[2] - points[0])
            if normal.length < 1e-9:
                continue
            normal.normalize()
            turn = normal.to_track_quat("Z", "Y").to_matrix()
            ways = [turn @ w for w in way]
            for j, p in enumerate(points):
                key = (round(p.x, 2), round(p.y, 2), round(p.z, 2), round(normal.x, 1), round(normal.y, 1), round(normal.z, 1))
                if key not in known:
                    start = p.lerp(middle, 0.06) + normal * 0.03
                    shut = 0
                    for w in ways:
                        _, _, _, away = tree.ray_cast(start, w, reach)
                        if away is not None:
                            shut += 1 - away / reach
                    known[key] = 1 - much * min(1, shut / rays * 1.25)
                self.shades[k][j] *= known[key]

    def build(self, name, parent=None, at=(0, 0, 0), turn=None, extras=None, hem=True, wobble=0.0, ground=0.0):
        """Turns the facets into a Blender object. `wobble` leans things a little, as if built by eye."""
        if wobble:
            seed = self.shift[0] * 9
            for v in self.verts:
                high = max(v.z, 0)
                v.x += wobble * (math.sin(v.y * 0.31 + seed) * min(high / 5, 1.2) + 0.4 * math.sin(v.z * 0.9 + v.y * 0.5 + seed))
                v.y += wobble * math.sin(v.x * 0.27 + seed * 2) * min(high / 5, 1.2)
                v.z += wobble * 0.8 * math.sin(v.x * 0.55 + seed * 3) * min(high / 4, 1)
        if PLAIN:
            self.repaint({"pane": "glass", "shingle": "thatch" if name == "Shack" else "slate", "rubble": "stone", "ironwork": "iron", "cord": "sand", "bark": "wood"})
        elif hem:
            self.split()
            self.hem(ground=ground)
        mesh = bpy.data.meshes.new(name)
        verts, faces = weld(self.verts, self.faces) if any(self.smooth) else (self.verts, self.faces)
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        order = sorted(set(self.paints), key=list(kit.PAINT).index)
        for paint in order:
            mesh.materials.append(material(paint))
        layer = mesh.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER")
        shades, uvs = [], []
        for polygon, paint, shade, smooth, tint, uv in zip(mesh.polygons, self.paints, self.shades, self.smooth, self.tints, self.uvs):
            polygon.material_index, polygon.use_smooth = order.index(paint), smooth
            for s in shade:
                shades += [min(s * t, 1.6) for t in tint] + [1]
            for u, v in uv or [(0, 0)] * len(shade):
                uvs += [u, v]
        layer.data.foreach_set("color", shades)
        mesh.color_attributes.active_color = layer
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", uvs)
        if any(self.normals):
            flat = []
            for polygon, given in zip(mesh.polygons, self.normals):
                flat += [tuple(n) for n in given] if given else [(0, 0, 0)] * polygon.loop_total  # nothing means: work it out
            mesh.normals_split_custom_set(flat)
        # Blender needs triangles or quads to calculate tangents.
        if any(len(f) > 4 for f in faces):
            bm = bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
            bm.to_mesh(mesh)
            bm.free()
        return place(bpy.data.objects.new(name, mesh), parent, at, turn, extras)


# --- leaves -------------------------------------------------------------------------------------------


def corner(kind, u, v):
    """A point on one leaf's part of the sheet, from its lower left corner."""
    x, y, w, h = LEAVES[kind]
    m = 0.012
    u, v = lerp(m, 1 - m, u), lerp(m * 0.5, 1 - m, v)
    return ((x + w * u) / 8, 1 - (y + h * (1 - v)) / 8)


def card(b, kind, base, up, side, shade=1.0, tint=None, heart=None):
    """One flat spray of leaves standing on `base`. Light falls on it as on a ball round `heart`."""
    base, up, side = Vector(base), Vector(up), Vector(side)
    points = [base - side / 2, base + side / 2, base + side / 2 + up, base - side / 2 + up]
    normals = [(p - Vector(heart)).normalized() for p in points] if heart is not None else None
    before, b.tint = b.tint, tint or b.tint
    b.face(points, "leaves", shade, uv=[corner(kind, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))], normals=normals)
    b.tint = before


def tuft(b, at, kind, high, wide, count=3, shade=1.0, tint=None, turn=None):
    """Cards crossed on one spot."""
    turn = b.random.random() * 3 if turn is None else turn
    for i in range(1 if b.far else count):
        a = turn + i * math.pi / count
        side = Vector((math.cos(a), math.sin(a), 0)) * wide
        lean = Vector((-math.sin(a), math.cos(a), 0)) * high * 0.12 * (b.random.random() - 0.5)
        card(b, kind, at, Vector((0, 0, high)) + lean, side, shade * b.vary(0.06), tint, Vector(at) - Vector((0, 0, high * 0.8)))


def crown(b, at, size, kind, count, big, shade=1.0, tint=None, heart=True, flat=0.35):
    """A round head of leaves: a dark heart with sprays standing out from it."""
    at, size = Vector(at), Vector(size)
    r = b.random
    if heart:
        verts, faces = kit.icosphere(0 if b.far else 1)
        inner = [at + Vector((v[0] * size.x * 0.72, v[1] * size.y * 0.72, v[2] * size.z * 0.70)) * (0.9 + 0.2 * r.random()) for v in verts]
        before, b.tint = b.tint, tint or b.tint
        for f in faces:
            points = [inner[i] for i in f]
            b.face(points, "leaves", [shade * lerp(0.62, 1.05, min(1, max(0, (p.z - at.z) / size.z * 0.5 + 0.5))) for p in points], out=sum(points, Vector()) / 3 - at,
                   uv=[corner("solid", 0.5 + v.x * 0.4, 0.5 + v.y * 0.4) for v in (verts[i] for i in f)], normals=[(p - at).normalized() for p in points])
        b.tint = before
    for i in range(count):
        z = 1 - (i + 0.5) / count * 1.62  # few on the underside
        a, ring = i * 2.399963 + r.random() * 0.5, math.sqrt(max(0, 1 - z * z))
        out = Vector((math.cos(a) * ring, math.sin(a) * ring, z))
        middle = at + Vector((out.x * size.x, out.y * size.y, out.z * size.z)) * (0.80 + 0.16 * r.random())
        face = (out + Vector((0, 0, flat)) + Vector((r.random() - 0.5, r.random() - 0.5, r.random() - 0.5)) * 0.7).normalized()
        side = face.cross(Vector((0, 0, 1)) if abs(face.z) < 0.95 else Vector((0, 1, 0))).normalized()
        up = side.cross(face)
        turn = Matrix.Rotation(r.random() * 6.28, 3, face)
        long = big * (0.8 + 0.4 * r.random())
        side, up = turn @ side * long, turn @ up * long
        light = shade * lerp(0.66, 1.12, z * 0.5 + 0.5) * b.vary(0.07)
        card(b, kind, middle - up / 2, up, side, light, tint, at - Vector((0, 0, size.z * 0.5)))


def limb(b, points, radii, paint="timber", sides=7, shade=1.0, twist=0.0):
    """A round trunk or bough through many points, smooth, with its bark running along it."""
    points = [Vector(p) for p in points]
    rings, along = [], [0]
    for p, q in zip(points, points[1:]):
        along.append(along[-1] + (q - p).length)
    for i, (p, r) in enumerate(zip(points, radii)):
        way = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        across = way.cross(Vector((0, 1, 0)) if abs(way.y) < 0.9 else Vector((1, 0, 0))).normalized()
        up = across.cross(way)
        rings.append([p + (across * math.cos(t) + up * math.sin(t)) * r for t in (twist + k * 2 * math.pi / sides for k in range(sides))])
    span = SPANS.get(paint, 3)
    swap = paint in GRAINED
    for i in range(len(rings) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            quad = [rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]]
            uv = [(k / sides, along[i] / span), ((k + 1) / sides, along[i] / span), ((k + 1) / sides, along[i + 1] / span), (k / sides, along[i + 1] / span)]
            b.face(quad, paint, shade, out=(quad[0] + quad[2]) / 2 - (points[i] + points[i + 1]) / 2, uv=[(v, u) for u, v in uv] if swap else uv, smooth=True)


# --- pieces that ships have too, kept here so that towns don't change when ships do -------------------


def slab(corners, thick, middle=False):
    """Faces of a flat plate cut to any outline."""
    corners, thick = [Vector(c) for c in corners], Vector(thick)
    if middle:
        corners = [c - thick / 2 for c in corners]
    back = [c + thick for c in corners]
    n = len(corners)
    return [list(reversed(corners)), back] + [[corners[i], corners[(i + 1) % n], back[(i + 1) % n], back[i]] for i in range(n)]


def rail(b, path, high, posts, paint="wood"):
    path = [Vector(p) for p in path]
    lengths = [0]
    for p, q in zip(path, path[1:]):
        lengths.append(lengths[-1] + (q - p).length)

    def along(t):
        d = t * lengths[-1]
        for i in range(len(path) - 1):
            if d <= lengths[i + 1] + 1e-6:
                return path[i].lerp(path[i + 1], (d - lengths[i]) / (lengths[i + 1] - lengths[i]))
        return path[-1]
    for i in range(posts):
        p = along(i / (posts - 1))
        b.stick(p, p + Vector((0, 0, high)), 0.09, 0.09, paint, sides=4, caps=False)
    b.sweep([p + Vector((0, 0, high)) for p in path], 0.26, 0.16, paint, 1.08)


def barrel(b, at, size=1.0, paint="wood", turn=0):
    """Staves bulging between iron hoops."""
    shape = [(0.40, 0), (0.48, 0.25), (0.52, 0.55), (0.48, 0.85), (0.40, 1.1)]
    tones = [b.vary(0.1) for _ in range(10)]
    rings = [[Vector(at) + Vector((math.cos(t) * r * size, math.sin(t) * r * size, z * size)) for t in (turn + k * 2 * math.pi / 10 for k in range(10))] for r, z in shape]
    was, b.upright = b.upright, True
    for lo, hi in zip(rings, rings[1:]):
        for k in range(10):
            b.face([lo[k], lo[(k + 1) % 10], hi[(k + 1) % 10], hi[k]], paint, tones[k])
    b.upright = was
    b.face([p - Vector((0, 0, 0.06 * size)) for p in rings[-1]], paint, 0.8, out=(0, 0, 1))
    for z, r in ((0.10, 0.45), (0.36, 0.515), (0.74, 0.515), (0.98, 0.45)):
        b.lathe((at[0], at[1], at[2] + z * size), [(r * size, 0), (r * size, 0.08 * size)], "ironwork", sides=10, twist=0)


def lantern(b, at, size=1.0, post=True):
    at = Vector(at)
    if post:
        b.stick(at, at + Vector((0, 0, 0.6 * size)), 0.08, 0.08, "ironwork", sides=4)
    b.lathe(at + Vector((0, 0, 0.55 * size)), [(0.26 * size, 0), (0.42 * size, 0.85 * size)], "glass", sides=6)
    b.lathe(at + Vector((0, 0, 1.38 * size)), [(0.56 * size, 0), (0.1 * size, 0.45 * size)], "ironwork", sides=6)


def hull(b, at, long, wide, deep=0.95, paint="wood", stain=None, gunwale="wood", turn=0, benches=3):
    """An open boat with strakes, ribs and benches, floating with `at` on her waterline."""
    p = Work(3)
    p.random = b.random
    n, m = 9, 4
    grid = []
    for i in range(n + 1):
        t = i / n
        w = wide / 2 * (0.62 if t == 0 else max(0.03, math.sin(math.pi * (0.22 + 0.76 * t)) ** 0.8))
        y, lift = lerp(-long / 2, long / 2, t), 0.42 * (2 * t - 0.8) ** 2 * deep
        grid.append([Vector((w * math.sin(k / m * math.pi / 2) ** 0.75, y + (t > 0.9) * 0.12 * k, lift - deep * 0.45 + deep * (1 - math.cos(k / m * math.pi / 2)) ** 0.9)) for k in range(m + 1)])
    for s in SIDES:
        for i in range(n):
            for k in range(m):
                quad = [Vector((s * q.x, q.y, q.z)) for q in (grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1])]
                p.tint = tinted(stain, paint) if stain and k >= 2 else (1, 1, 1)
                out = Vector((s, 0, -0.6))
                p.face(quad, paint, p.vary(0.05), out=out)
                p.tint = (1, 1, 1)
                p.face([q + Vector((-s * 0.07, 0, 0.06)) for q in quad], "wood", 0.78, out=-out)
        p.sweep([Vector((s * g[-1].x, g[-1].y, g[-1].z)) for g in grid], 0.16, 0.14, gunwale, 1.1)
    p.solid(slab([Vector((s * g.x, g.y, g.z)) for s, row in ((1, grid[0]), (-1, list(reversed(grid[0])))) for g in row], (0, -0.1, 0)), paint, 0.92)
    for i in range(benches):
        g = grid[2 + i * 2][-1]
        p.box((0, g.y, g.z - 0.22 * deep), (g.x * 1.95, 0.34, 0.08), "wood", 1.06)
    b.add(p, at, turn)


def flagstaff(root, at, high, wide=5.0, tall=3.0):
    """A pole with the same Flag and Cloth nodes the ships have."""
    x, y, z = at
    pole = Work(8)
    pole.stick((x, y, z), (x, y, z + high), 0.26, 0.15, "wood", sides=8)
    pole.lathe((x, y, z + high), [(0.3, -0.1), (0.34, 0.15), (0.1, 0.4)], "gold", sides=8)
    pole.stick((x + 0.2, y, z + 1), (x + 0.16, y, z + high - 0.4), 0.03, 0.03, "cord", sides=3)
    pole.build("Flagpole", root, hem=False)
    mast = pivot("Flag", root, (x, y, z + high))
    cloth, n, m = Block(5), 8, 3
    for i in range(n):
        for j in range(m):
            c = [(i / n, j / m), ((i + 1) / n, j / m), ((i + 1) / n, (j + 1) / m), (i / n, (j + 1) / m)]
            cloth.face([(0, 0.15 + u * wide, -v * tall) for u, v in c], "flag", out=(1, 0, 0), uv=[(u, 1 - v) for u, v in c], smooth=True)
    cloth.build("Cloth", mast)


def export_part(path):
    """Saves a part with everything the surfaces need, tangents included, packed small."""
    import gzip
    import pathlib
    path = pathlib.Path(path)
    plain = path.with_suffix(".glb")
    bpy.ops.export_scene.gltf(filepath=str(plain), export_format="GLB", export_yup=True, export_extras=True, export_animations=False, export_vertex_color="MATERIAL",
                              export_texcoords=True, export_normals=True, export_tangents=True, export_cameras=False, export_lights=False, export_skins=False,
                              export_morph=False, export_apply=False)
    path.with_suffix(".glb.gz").write_bytes(gzip.compress(plain.read_bytes(), 9, mtime=0))
    plain.unlink()
