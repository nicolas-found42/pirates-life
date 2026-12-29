"""Builds the menu pictures as small stage sets from the same parts as the game, and renders what ink.py needs to paint them.

For each scene this saves flat colour, light, and the depth, direction and paint of every point. Run through tools/blender/build.
"""
import json
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).parent))

import bpy
import numpy
from mathutils import Matrix, Vector

import kit
import scene_ships
import towns
from kit import Block, fresh, lerp, linear, pivot
from scene_ships import SIDES, barrel, lantern, slab
from towns import beam, crate, sack

WIDE, HIGH = 1920, 1080


# --- people, who are only ever outlines ------------------------------------------------------------


def person(b, at, turn=0, pose="down", hat="tricorne", size=1.15, sit=False, coat=1.0):
    p = Block(3)
    ink = "figure"
    if sit:
        for s in SIDES:
            p.stick((s * 0.13, 0, 0.55), (s * 0.17, 0.5, 0.58), 0.11, 0.09, ink, sides=5)
            p.stick((s * 0.17, 0.5, 0.6), (s * 0.18, 0.55, 0.05), 0.09, 0.07, ink, sides=5)
        drop = 0.42
    else:
        for s in SIDES:
            p.stick((s * 0.13, 0.02 * s, 0), (s * 0.11, 0, 0.95), 0.085, 0.12, ink, sides=5)
            p.box((s * 0.14, 0.07, 0.05), (0.13, 0.32, 0.1), ink)
        drop = 0
    z = lambda v: v - drop
    p.lathe((0, 0, 0), [(0.35 * coat, z(0.62)), (0.3 * coat, z(0.85)), (0.21, z(1.12)), (0.27, z(1.42)), (0.2, z(1.55)), (0.08, z(1.6))], ink, sides=8, squash=(1, 0.72))
    p.lathe((0, 0.02, z(1.58)), [(0.07, 0), (0.13, 0.1), (0.14, 0.2), (0.09, 0.32)], ink, sides=7)
    hands = {"down": ((0.36, 0.05, 0.85), (-0.36, 0.05, 0.85)), "hip": ((0.24, 0.08, 1.02), (-0.36, 0.05, 0.85)), "point": ((0.3, 0.78, 1.42), (-0.24, 0.08, 1.02)),
             "raise": ((0.42, 0.25, 1.98), (-0.36, 0.05, 0.9)), "carry": ((0.2, 0.4, 1.2), (-0.2, 0.4, 1.2)), "table": ((0.25, 0.5, 1.15), (-0.25, 0.5, 1.15))}[pose]
    for s, hand in zip(SIDES, hands):
        shoulder, hand = Vector((s * 0.25, 0, z(1.44))), Vector((hand[0], hand[1], z(hand[2])))
        elbow = (shoulder + hand) / 2 + Vector((s * (0.16 if pose == "hip" and s > 0 else 0.05), -0.05, -0.04))
        p.stick(shoulder, elbow, 0.085, 0.075, ink, sides=5)
        p.stick(elbow, hand, 0.075, 0.05, ink, sides=5)
    top = z(1.84)
    if hat == "tricorne":
        p.solid(slab([(math.sin(t) * r, 0.03 + math.cos(t) * r, top) for t, r in ((0, 0.34), (1.05, 0.2), (2.1, 0.34), (3.14, 0.2), (4.19, 0.34), (5.24, 0.2))], (0, 0, 0.1)), ink)
        p.lathe((0, 0, top), [(0.15, 0), (0.12, 0.15)], ink, sides=7)
    elif hat == "wide":
        p.lathe((0, 0, top - 0.02), [(0.38, 0), (0.36, 0.04), (0.16, 0.06), (0.13, 0.22)], ink, sides=9)
    elif hat == "wig":
        for s in SIDES:
            p.lump((s * 0.12, -0.03, z(1.64)), (0.075, 0.1, 0.17), ink, 0.1, 1)
        p.lump((0, -0.02, z(1.87)), (0.15, 0.17, 0.12), ink, 0.08, 1)
    elif hat == "scarf":
        p.lathe((0, 0, top - 0.06), [(0.155, 0), (0.11, 0.11)], ink, sides=7)
        p.stick((0, -0.12, top - 0.04), (0.06, -0.26, top - 0.2), 0.05, 0.02, ink, sides=4)
    b.add(p, at, turn, size)


# --- setting the stage ------------------------------------------------------------------------------


class Set:
    """One picture: its models, lights, sky and camera."""

    def __init__(self, name, paints=None):
        fresh()
        self.name, self.old = name, dict(kit.PAINT)
        kit.PAINT.update(paints or {})
        self.block = Block(71)
        self.root = pivot("Set")
        self.look = dict(sky=["9fc3c4", "f3dfb4"], clouds=0.5, calm=0.45, sun=[1, 0.95, 0.85], far=260, wash=1.0, exposure=1.0)
        self.ambient = 0.42

    def part(self, name, at, turn=0, size=1.0):
        holder = pivot(name, self.root, at, (0, 0, math.radians(turn)))
        holder.scale = (size,) * 3
        towns.build(name, holder)
        return holder

    def ship(self, name, at, turn=0, sails=1.0, far=False, swing=0, rig=True, size=1.0, flag=0):
        """`sails` is how far they are let down: 0.1 is furled."""
        holder = pivot(name, self.root, at, (0, 0, math.radians(turn)))
        holder.scale = (size,) * 3
        scene_ships.build(name, far, holder)
        doomed = []
        for o in descend(holder):
            kind = o.name.split(".")[0]
            if kind.startswith(("Torn_", "Wreck_")) or (not rig and (kind.startswith(("Sail", "Spar", "Cloth", "Rigging", "Guns")))):
                doomed.append(o)
            elif kind.startswith("Sail_"):
                if sails < 0.5 and o.parent.get("kind") == "fore":  # rolled up along its gaff
                    peak = max((v.co for v in o.data.vertices), key=lambda v: v.z)
                    throat = max((v.co for v in o.data.vertices if v.co.y > -1.2), key=lambda v: v.z)
                    roll = Block(9)
                    drop = Vector((0, 0, -0.45))
                    roll.stick(throat + drop, throat.lerp(peak, 0.5) + drop * 1.3, 0.3, 0.5, "sail", sides=6)
                    roll.stick(throat.lerp(peak, 0.5) + drop * 1.3, peak + drop, 0.5, 0.22, "sail", sides=6)
                    roll.build("Roll", o.parent)
                    doomed.append(o)
                    continue
                if sails == 0 or (sails < 0.5 and o.parent.get("kind") == "jib"):
                    doomed.append(o)
                o.scale = (1, max(sails, 0.35) if o.parent.get("kind") == "square" else 1, sails)
            elif kind.startswith("Yard_"):
                o.rotation_euler = (0, 0, math.radians(swing if o.get("kind") == "square" else -swing * 0.8))
            elif kind == "Flag":
                o.rotation_euler = (0, 0, math.radians(flag))
        for o in doomed:
            bpy.data.objects.remove(o)
        return holder

    def sea(self, at=(0, 0, 0), size=3000, paint="sea"):
        b = Block(2)
        x, y, z = at
        b.face([(x - size, y - size, z), (x + size, y - size, z), (x + size, y + size, z), (x - size, y + size, z)], paint, out=(0, 0, 1))
        b.build("Sea", self.root)

    def hills(self, spots, paint="hill"):
        b = Block(5)
        for x, y, w, d, h in spots:
            b.lump((x, y, -h * 0.05), (w, d, h), paint, 0.13, 2, vary=0.03)
        b.build("Hills", self.root)

    def sun(self, high, bearing, strength=1.0):
        """Light from `high` degrees up, shining towards a compass bearing (0 is into the picture)."""
        lamp = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        lamp.data.energy, lamp.data.angle = math.pi * strength, 0.02
        lamp.rotation_euler = (math.radians(90 - high), 0, math.radians(-bearing))
        bpy.context.scene.collection.objects.link(lamp)

    def glow(self, at, power, radius=0.3):
        lamp = bpy.data.objects.new("Glow", bpy.data.lights.new("Glow", "POINT"))
        lamp.data.energy, lamp.data.shadow_soft_size = power, radius
        lamp.location = at
        bpy.context.scene.collection.objects.link(lamp)

    def shoot(self, out, eye, look, fov=40):
        self.block.build("Props", self.root)
        scene = bpy.context.scene
        cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
        scene.collection.objects.link(cam)
        cam.location = eye
        cam.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.sensor_fit, cam.data.angle, cam.data.clip_end = "VERTICAL", math.radians(fov), 9000
        cam.data.sensor_fit = "VERTICAL"
        cam.data.angle = math.radians(fov)
        scene.camera = cam
        horizon = self.horizon(Vector(eye), Vector(look), fov)
        render(scene, out / self.name, self.ambient)
        (out / f"{self.name}.json").write_text(json.dumps({**self.look, "horizon": horizon}))
        kit.PAINT.clear()
        kit.PAINT.update(self.old)

    @staticmethod
    def horizon(eye, look, fov):
        d = (look - eye).normalized()
        tilt = math.asin(d.z)
        return 0.5 + math.tan(tilt) / math.tan(math.radians(fov / 2)) / 2


def descend(o):
    for c in o.children:
        yield c
        yield from descend(c)


def render(scene, path, ambient):
    """Renders the set once for each thing the painter needs to know."""
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "32"
    scene.view_settings.view_transform = "Raw"
    scene.render.film_transparent = True
    scene.eevee.shadow_pool_size = "1024"
    world = scene.world = bpy.data.worlds.new("World")
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value = (1, 1, 1, 1)
    saved = {}
    for kind, scale, samples in (("flat", 1, 16), ("light", 1, 32), ("facing", 2, 1), ("depth", 2, 1), ("mark", 2, 1)):
        for i, m in enumerate(sorted((m for m in bpy.data.materials if m.users), key=lambda m: m.name)):
            disguise(m, kind, i)
        back.inputs[1].default_value = ambient if kind == "light" else 0
        scene.render.resolution_x, scene.render.resolution_y = WIDE * scale, HIGH * scale
        scene.render.filter_size = 1.5 if samples > 1 else 0.01
        scene.eevee.taa_render_samples = samples
        file = path.with_suffix(".exr")
        scene.render.filepath = str(file)
        bpy.ops.render.render(write_still=True)
        image = bpy.data.images.load(str(file))
        image.colorspace_settings.name = "Non-Color"
        pixels = numpy.empty(WIDE * HIGH * scale * scale * 4, numpy.float32)
        image.pixels.foreach_get(pixels)
        pixels = pixels.reshape(HIGH * scale, WIDE * scale, 4)[::-1]
        saved[kind] = pixels[..., :1] if kind == "depth" else pixels[..., :3]
        if kind == "flat":
            saved["cover"] = pixels[..., 3]
        bpy.data.images.remove(image)
        file.unlink()
    numpy.savez(path.with_suffix(".npz"), **{k: v.astype(numpy.float32 if k == "depth" else numpy.float16) for k, v in saved.items()})


def disguise(m, kind, index):
    """Swaps a paint for one that shows only its flat colour, or its light, or which way it faces."""
    name = m.name.split(".")[0]
    tree = m.node_tree
    tree.nodes.clear()
    new, link = tree.nodes.new, tree.links.new
    out = new("ShaderNodeOutputMaterial")
    if kind == "light" and name not in kit.GLOW and name != "ember":
        # Corners are darkened later, in ink.py: Blender's own way of doing it varies from run to run.
        shader = new("ShaderNodeBsdfDiffuse")
        shader.inputs["Color"].default_value = (1, 1, 1, 1)
        link(shader.outputs[0], out.inputs[0])
        return
    shader = new("ShaderNodeEmission")
    link(shader.outputs[0], out.inputs[0])
    if kind == "light":
        shader.inputs[1].default_value = 0.8 if name == "sail" else 1.15
    elif kind == "flat":
        shade = new("ShaderNodeVertexColor")
        shade.layer_name = "Shade"
        mix = new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs["Factor"].default_value = 1
        a, b = [s for s in mix.inputs if s.type == "RGBA"]
        a.default_value = (*linear(kit.PAINT[name]), 1)
        link(shade.outputs["Color"], b)
        link([s for s in mix.outputs if s.type == "RGBA"][0], shader.inputs[0])
    elif kind == "facing":
        link(new("ShaderNodeNewGeometry").outputs["True Normal"], shader.inputs[0])
    elif kind == "depth":
        link(new("ShaderNodeCameraData").outputs["View Z Depth"], shader.inputs[0])
    else:
        # A different mark for each paint, with waves and cobbles sketched into the ground.
        value = (index + 1) / 64
        pattern = {"sea": ((0.10, 0.42, 1), 0.63), "water": ((0.2, 0.8, 1), 0.63), "sand": ((0.25, 0.6, 1), 0.7), "cobble": ((0.5, 0.9, 1), 0.63), "hill": ((0.03, 0.05, 0.05), 0.6),
                   "earth": ((0.3, 0.5, 1), 0.67)}.get(name)
        if pattern:
            place, stretch, noise, over, sums = (new("ShaderNodeNewGeometry"), new("ShaderNodeVectorMath"), new("ShaderNodeTexNoise"), new("ShaderNodeMath"), new("ShaderNodeMath"))
            stretch.operation, stretch.inputs[1].default_value = "MULTIPLY", pattern[0]
            noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = 1, 1
            over.operation, over.inputs[1].default_value = "GREATER_THAN", pattern[1]
            sums.operation, sums.inputs[1].default_value, sums.inputs[2].default_value = "MULTIPLY_ADD", 0.5, value
            link(place.outputs["Position"], stretch.inputs[0])
            link(stretch.outputs[0], noise.inputs["Vector"])
            link(noise.outputs[0], over.inputs[0])
            link(over.outputs[0], sums.inputs[0])
            link(sums.outputs[0], shader.inputs[0])
        else:
            shader.inputs[0].default_value = (value, value, value, 1)


# --- harbours ---------------------------------------------------------------------------------------


def quay(s, ground="cobble", edge="stone"):
    """The waterfront runs away from us on the left; the sea is on the right."""
    b = s.block
    b.box((-154, 200, -1.4), (320, 500, 5.2), ground)
    if edge:
        b.box((5.6, 200, -1.2), (1.4, 500, 5.5), edge, 0.95)
        for i in range(14):
            y = 6 + i * 11
            b.stick((5.2, y, 1.4), (5.2, y, 2.6), 0.4, 0.32, "timber", sides=6)
            b.stick((5.2, y, 2.3), (5.2, y, 2.6), 0.48, 0.48, "timber", sides=6)
    s.sea()


def street_life(s, people, goods=True):
    b = s.block
    z = 1.2
    for x, y, turn, pose, hat in people:
        person(b, (x, y, z), turn, pose, hat, 1.25)
    if goods:
        crate(b, (-3.0, 13.5, z), 1.5, 15)
        crate(b, (-1.2, 14.0, z), 1.2, -8)
        crate(b, (-2.8, 13.6, z + 1.5), 1.0, 40)
        for x, y in ((-4.8, 15.0), (-5.9, 14.4), (2.6, 30), (3.4, 31)):
            barrel(b, (x, y, z), 1.25, "wood")
        sack(b, (0.4, 14.8, z), 1.0)
        sack(b, (1.1, 14.2, z), 0.9)


def port_english(out):
    s = Set("port_english", {"band": "2f5d86", "flag": "b5402c", "glass": "f2e2b4"})
    quay(s)
    for i, (part, y, x) in enumerate((("house_english", 26, -17), ("tavern", 43, -18), ("house_english", 60, -17), ("house_english", 75, -17), ("warehouse", 94, -19), ("house_english", 114, -17), ("house_english", 130, -17))):
        s.part(part, (x, y, 1.2), -90)
    s.part("church_english", (-46, 88, 2.0), -100, 1.25)
    for x, y in ((-40, 50), (-44, 66), (-42, 120), (-38, 36)):
        s.part("house_english", (x, y, 2.4), -90)
    s.part("windmill", (-78, 170, 22), -140, 1.2)
    s.part("tree_clump", (-60, 120, 4), 0, 1.2)
    s.part("crane", (0.5, 52, 1.2), -90)
    s.part("dock", (6, 96, -0.9), -90)
    s.ship("sloop", (14, 44, 0), 4, sails=0.12, flag=120)
    s.ship("merchantman", (44, 118, 0), -6, sails=0.12, flag=-120)
    s.hills([(-120, 210, 90, 60, 34), (-40, 420, 160, 60, 40), (260, 900, 260, 60, 46)])
    street_life(s, [(-6.5, 22, 60, "hip", "tricorne"), (-5.2, 23, -110, "down", "wig"), (-1.0, 36, 10, "carry", "scarf"), (1.5, 24, 160, "down", "wide"), (-8, 40, 200, "point", "tricorne")])
    s.sun(38, 60)
    s.shoot(out, (3.6, -8, 8.2), (-5.5, 50, 9.6), 44)


def port_spanish(out):
    s = Set("port_spanish", {"band": "e0a92e", "flag": "f6ecd4", "cobble": "e6cf9f", "hill": "a9a866"})
    quay(s)
    for part, y, x in (("house_spanish", 25, -17), ("house_spanish", 42, -17), ("house_spanish", 82, -18), ("warehouse", 100, -19), ("house_spanish", 120, -17)):
        s.part(part, (x, y, 1.2), -90)
    s.part("church_spanish", (-40, 66, 1.6), -90, 1.08)
    for x, y in ((-38, 32), (-42, 100), (-46, 118), (-60, 84)):
        s.part("house_spanish", (x, y, 3), -90)
    s.part("fort_star", (-42, 210, 27), 215, 0.95)
    s.part("palm", (-9.5, 33, 1.2), 40, 1.0)
    s.part("palm", (-9.5, 52, 1.2), 160, 1.15)
    s.part("palm_clump", (-9, 74, 1.2), 90, 1.0)
    s.part("dock", (6, 80, -0.9), -90)
    s.ship("brigantine", (20, 106, 0), 172, sails=0.12, flag=60)
    s.part("small_boat", (13, 34, 0), 40)
    s.ship("sloop", (62, 150, 0), 40, sails=1, swing=30, flag=-60)
    s.hills([(-42, 215, 80, 60, 28), (-160, 330, 140, 80, 90), (40, 520, 200, 80, 74), (330, 900, 240, 60, 60)])
    street_life(s, [(-6, 24, 70, "down", "wide"), (-4.8, 24.6, -110, "hip", "wide"), (-2, 40, 0, "carry", "scarf"), (2.4, 26, 170, "point", "tricorne")])
    s.sun(46, 50)
    s.look.update(sky=["8fc0c8", "f6dba0"])
    s.shoot(out, (3.6, -8, 8.6), (-5.5, 50, 11), 45)


def port_french(out):
    s = Set("port_french", {"band": "e9e2cf", "flag": "fbf7ea", "cobble": "dcc79a", "hill": "7fa568"})
    quay(s)
    for part, y, x in (("house_french", 25, -17.5), ("house_french", 43, -17.5), ("tavern", 78, -18), ("house_french", 97, -17), ("house_french", 116, -17)):
        s.part(part, (x, y, 1.2), -90)
    s.part("chapel_french", (-26, 61, 1.4), -90, 1.08)
    for x, y in ((-40, 34), (-44, 82), (-48, 104)):
        s.part("house_french", (x, y, 3), -90)
    s.part("lighthouse", (30, 210, 0), 200, 1.3)
    s.part("tree_clump", (-9.5, 53, 1.2), 0, 0.75)
    s.part("tree_clump", (-34, 48, 1.2), 40, 1.3)
    s.part("tree_clump", (-10, 68, 1.2), 100, 0.7)
    s.part("dock", (6, 66, -0.9), -90)
    s.part("hut_market", (-7.5, 30, 1.2), -90, 0.8)
    s.ship("sloop", (14, 42, 0), 176, sails=0.12, flag=70)
    s.ship("brigantine", (40, 112, 0), 160, sails=0.12, flag=80)
    s.part("small_boat", (12, 18, 0), 30)
    s.hills([(-110, 170, 80, 60, 46), (-60, 330, 170, 90, 110), (110, 560, 180, 80, 80), (400, 1000, 240, 60, 60)])
    street_life(s, [(-2.8, 23, -30, "hip", "tricorne"), (-1.6, 24.5, 150, "down", "wig"), (1.8, 38, 10, "carry", "scarf")])
    s.sun(40, 58)
    s.look.update(sky=["a9c9cf", "f2dfb9"])
    s.shoot(out, (3.6, -8, 8.2), (-5.5, 50, 10.5), 45)


def port_pirate(out):
    s = Set("port_pirate", {"band": "3a3436", "flag": "2f2a28", "sand": "ecd6a0", "hill": "6f9a58"})
    b = s.block
    b.lump((-60, 90, -1.6), (68, 150, 3.4), "sand", 0.03, 2, vary=0.02)
    b.lump((-6, 8, -1.5), (22, 40, 2.9), "sand", 0.03, 2, vary=0.02)
    s.sea()
    for x, y, t, k in ((-17, 30, -75, 1.1), (-20, 47, -95, 1.2), (-34, 38, -60, 1.0), (-21, 66, -80, 1.1), (-38, 62, -100, 1.2), (-26, 84, -85, 1.1), (-42, 90, -70, 1.1)):
        s.part("shack", (x, y, 1.3), t, k)
    s.part("tavern", (-34, 76, 1.4), -80, 1.15)
    s.part("fort_round", (-34, 150, 10), 195, 1.35)
    s.part("beached_hulk", (3.5, 47, 0.7), 24, 0.95)
    for x, y, t, k in ((-10, 24, 20, 1.0), (-11, 58, 130, 1.1), (-29, 24, 200, 1.2), (-15, 100, 60, 1.2), (-52, 46, 60, 1.4)):
        s.part("palm_clump" if k > 1.05 else "palm", (x, y, 0.8), t, k)
    s.part("dock", (0, 74, -1.0), -80)
    s.ship("sloop", (26, 88, 0), 140, sails=0.12, flag=100)
    s.ship("brigantine", (64, 170, 0), 100, sails=1, swing=20, flag=-60)
    s.part("small_boat", (10, 24, 0.0), 60)
    s.hills([(-34, 156, 56, 40, 15), (-120, 230, 110, 70, 90), (-20, 420, 170, 80, 100), (330, 900, 240, 60, 60)])
    for x, y, k in ((-3.0, 17, 1.3), (-4.4, 17.6, 1.3), (-3.6, 18.7, 1.3)):
        barrel(b, (x, y, 1.2), k, "wood")
    crate(b, (-1.4, 18.5, 1.2), 1.3, 20)
    # A driftwood fire with company.
    for i in range(5):
        t = i * 1.256
        b.stick((-6.5 + math.cos(t) * 1.2, 27 + math.sin(t) * 1.2, 1.3), (-6.5, 27, 2.6), 0.13, 0.08, "timber", sides=4)
    b.lathe((-6.5, 27, 1.4), [(0.6, 0), (0.75, 0.5), (0.05, 2.3)], "ember", sides=6)
    for x, y, t, pose, hat in ((-9.2, 27.5, -100, "down", "scarf"), (-7.4, 30, 190, "raise", "tricorne"), (-4.0, 28, 100, "hip", "wide"), (-1.0, 34, 30, "carry", "scarf")):
        person(b, (x, y, 1.25), t, pose, hat, 1.25)
    s.sun(26, 66)
    s.look.update(sky=["93b9b8", "f4c98a"], sun=[1, 0.9, 0.74])
    s.shoot(out, (4.6, -8, 7.6), (-6.0, 50, 9.5), 45)


# --- indoors ----------------------------------------------------------------------------------------


def wall(b, y, x0, x1, high, paint, hole=None, thick=0.4):
    """A back wall, with an opening (x0, x1, z0, z1) if wanted."""
    if not hole:
        return b.box(((x0 + x1) / 2, y + thick / 2, high / 2), (x1 - x0, thick, high), paint)
    a, c, lo, hi = hole
    for u0, u1, v0, v1 in ((x0, a, 0, high), (c, x1, 0, high), (a, c, 0, lo), (a, c, hi, high)):
        b.box(((u0 + u1) / 2, y + thick / 2, (v0 + v1) / 2), (u1 - u0, thick, v1 - v0), paint)


def side_wall(b, x, y0, y1, high, paint, hole=None, thick=0.4):
    p = Block(3)
    wall(p, 0, y0, y1, high, paint, hole, thick)
    b.add(p, matrix=Matrix.Translation((x, 0, 0)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))


def boards(b, x0, x1, y0, y1, paint, wide=0.6, z=0):
    n = round((x1 - x0) / wide)
    for i in range(n):
        a, c = lerp(x0, x1, i / n), lerp(x0, x1, (i + 1) / n)
        b.face([(a, y0, z), (c - 0.03, y0, z), (c - 0.03, y1, z), (a, y1, z)], paint, b.vary(0.09), out=(0, 0, 1))
    b.face([(x0, y0, z - 0.03), (x1, y0, z - 0.03), (x1, y1, z - 0.03), (x0, y1, z - 0.03)], "timber", 0.6, out=(0, 0, 1))


def ceiling(b, x0, x1, y0, y1, z, every=2.2):
    b.face([(x0, y0, z + 0.3), (x1, y0, z + 0.3), (x1, y1, z + 0.3), (x0, y1, z + 0.3)], "wood", 0.7, out=(0, 0, -1))
    n = int((x1 - x0) / every)
    for i in range(n + 1):
        b.box((lerp(x0, x1, i / n), (y0 + y1) / 2, z + 0.1), (0.36, y1 - y0, 0.5), "timber", b.vary(0.05))


def candle(b, at, high=0.5):
    x, y, z = at
    b.lathe(at, [(0.16, 0), (0.05, 0.05), (0.05, 0.12), (0.1, 0.15)], "gold", sides=6)
    b.stick((x, y, z + 0.14), (x, y, z + 0.14 + high * 0.6), 0.045, 0.045, "cream", sides=6)
    b.lathe((x, y, z + 0.14 + high * 0.6), [(0.02, 0), (0.06, 0.08), (0.005, 0.24)], "lamp", sides=5)


def shelf(b, x0, x1, y, z, stock, seed=0):
    b.box(((x0 + x1) / 2, y, z), (x1 - x0, 0.6, 0.1), "timber")
    n = int((x1 - x0) / 0.42)
    r = b.random
    for i in range(n):
        x = lerp(x0 + 0.25, x1 - 0.25, i / max(1, n - 1))
        kind = stock[int(r.random() * len(stock))]
        if kind == "jar":
            b.lathe((x, y, z + 0.05), [(0.1, 0), (0.15, 0.12), (0.14, 0.3), (0.07, 0.38), (0.09, 0.44)], ("stone", "roof", "cloth_blue")[int(r.random() * 3)], sides=7)
        elif kind == "box":
            b.box((x, y, z + 0.19), (0.32, 0.36, 0.28), "wood", b.vary(0.1))
        elif kind == "roll":
            b.stick((x, y - 0.24, z + 0.2), (x, y + 0.24, z + 0.2), 0.15, 0.15, ("cloth_red", "cloth_blue", "cloth_yellow", "cream")[int(r.random() * 4)], sides=8)
        elif kind == "book":
            b.box((x, y, z + 0.27), (0.3, 0.3, 0.44), ("cloth_red", "timber", "shutter", "wood")[int(r.random() * 4)], b.vary(0.08))


def table(b, at, size, high=0.95, paint="wood", turn=0):
    p = Block(4)
    p.box((0, 0, high), (size[0], size[1], 0.12), paint)
    for sx in SIDES:
        for sy in SIDES:
            p.box((sx * (size[0] / 2 - 0.12), sy * (size[1] / 2 - 0.12), high / 2), (0.14, 0.14, high), paint, 0.8)
    b.add(p, at, turn)


def mug(b, at, size=1.0):
    x, y, z = at
    b.lathe(at, [(0.09 * size, 0), (0.08 * size, 0.22 * size)], "stone", sides=7, shade=0.8)
    b.box((x + 0.11 * size, y, z + 0.11 * size), (0.06 * size, 0.03, 0.12 * size), "stone", 0.7)


def merchant(out):
    s = Set("merchant", {"wall": "ead8b0"})
    b = s.block
    boards(b, -10, 12, -8, 5, "wood")
    wall(b, 5, -10, 12, 5.2, "wall", (-2.0, 0.6, 1.5, 3.9))
    side_wall(b, -8.2, -8, 5, 5.2, "wall", (-3.2, -0.6, 1.7, 3.9))
    ceiling(b, -10, 12, -6, 5, 4.9)
    for x in (-0.7,):  # mullions
        b.box((x, 5.1, 2.7), (0.1, 0.12, 2.4), "timber")
        b.box((x, 5.1, 2.7), (2.6, 0.12, 0.1), "timber")
        b.box((x, 4.95, 1.42), (3.0, 0.5, 0.16), "timber")
        b.box((x, 4.95, 4.0), (3.0, 0.3, 0.2), "timber")
    # The counter, its ledger, scales and strongbox.
    b.box((-4.0, 1.7, 0.55), (6.4, 1.0, 1.1), "wood", 0.92)
    for i in range(6):
        b.box((-6.7 + i * 1.08, 1.18, 0.55), (0.12, 0.08, 1.0), "timber")
    b.box((-4.0, 1.65, 1.16), (6.8, 1.3, 0.14), "timber")
    b.box((-3.2, 1.4, 1.28), (0.95, 0.62, 0.1), "cream", turn=6)
    b.box((-3.2, 1.4, 1.34), (0.04, 0.62, 0.03), "timber", turn=6)
    b.stick((-2.6, 1.7, 1.24), (-2.5, 1.75, 1.75), 0.02, 0.05, "wall", sides=4)
    px = -5.6
    b.lathe((px, 1.6, 1.23), [(0.24, 0), (0.05, 0.1), (0.045, 1.15), (0.08, 1.2)], "gold", sides=7)
    beam(b, (px - 0.72, 1.6, 2.28), (px + 0.72, 1.6, 2.44), 0.06, "gold")
    for x, z in ((px - 0.7, 1.62), (px + 0.7, 1.78)):
        top = (x, 1.6, 2.29 if x < px else 2.43)
        for d in (-0.25, 0.25):
            b.stick(top, (x + d, 1.6, z), 0.012, 0.012, "gold", sides=3)
        b.lathe((x, 1.6, z - 0.12), [(0.08, 0), (0.3, 0.12)], "gold", sides=8)
    b.lump((px - 0.7, 1.6, 1.7), 0.17, "cloth_red", 0.15, 0)
    b.box((-1.5, 1.6, 1.45), (0.8, 0.5, 0.42), "timber")
    b.box((-1.5, 1.33, 1.45), (0.14, 0.06, 0.18), "gold")
    candle(b, (-4.4, 1.4, 1.23), 0.7)
    person(b, (-3.9, 2.8, 0), 170, "hip", "tricorne", 1.42, coat=1.2)
    for z in (1.5, 2.35, 3.2):
        shelf(b, -7.6, -2.6, 4.65, z, ("jar", "roll", "box", "roll"))
        shelf(b, 1.4, 9.5, 4.65, z, ("box", "roll", "jar"))
    for x, y, k in ((-7.1, -0.6, 1.0), (-6.2, -1.2, 1.0), (-7.0, -1.8, 1.0)):
        barrel(b, (x, y, 0), k * 1.2, "wood")
    for x, y, k in ((-5.0, -0.5, 1.0), (-4.3, -0.9, 0.85), (-4.8, -1.3, 0.8)):
        sack(b, (x, y, 0), k)
    crate(b, (2.6, 2.6, 0), 1.4, 10)
    crate(b, (4.3, 2.9, 0), 1.6, -6)
    crate(b, (4.2, 2.9, 1.6), 1.1, 14)
    b.stick((-6.4, 0.6, 4.8), (-6.4, 0.6, 3.6), 0.02, 0.02, "dark", sides=3)
    lantern(b, (-6.4, 0.6, 2.5), 0.6, post=False)
    s.ship("brigantine", (-6, 62, -8), 70, sails=0.12)
    s.sea((0, 0, -8))
    s.sun(40, 125, 1.1)
    s.glow((-2.5, -3.5, 4.0), 260, 1.5)
    s.ambient = 0.34
    s.look.update(calm=0.5, far=60, exposure=1.35, warm=0.3)
    s.shoot(out, (0.6, -7.6, 2.9), (-1.2, 2, 2.15), 42)


def tavern(out):
    s = Set("tavern", {"wall": "e2c78f", "stone": "b9ab90"})
    b = s.block
    boards(b, -11, 12, -8, 6, "wood")
    wall(b, 6, -11, 12, 5.0, "wall")
    side_wall(b, -9.0, -8, 6, 5.0, "wall", (-1.2, 1.2, 1.6, 3.4))
    ceiling(b, -11, 12, -6, 6, 4.5, 1.9)
    for x in (-9, -2.3, 2.2, 6.6, 11):
        b.box((x, 5.9, 2.5), (0.4, 0.3, 5), "timber")
    b.box((1, 5.85, 3.1), (22, 0.24, 0.3), "timber")
    # The hearth.
    hx = -5.7
    for x in (hx - 1.65, hx + 1.65):
        b.box((x, 5.2, 1.2), (0.8, 1.5, 2.4), "stone", b.vary(0.05))
    b.box((hx, 5.2, 2.7), (4.5, 1.7, 0.7), "stone")
    b.box((hx, 5.35, 4.0), (3.0, 1.2, 2.2), "stone", 0.95, taper=0.8)
    b.box((hx, 5.9, 1.2), (2.7, 0.2, 2.4), "dark")
    for i, x in enumerate((-0.7, -0.2, 0.35, 0.75)):
        b.stick((hx + x, 4.7, 0.2), (hx + x * 0.5, 5.6, 0.45), 0.14, 0.12, "timber", sides=5)
        b.lathe((hx + x * 0.8, 5.2, 0.4), [(0.26, 0), (0.3, 0.3), (0.02, 1.15 - 0.25 * (i % 2))], "ember", sides=5)
    b.lathe((hx, 5.2, 0.4), [(0.2, 0), (0.24, 0.25), (0.02, 0.8)], "lamp", sides=5)
    for x in (-1.2, -0.3, 0.7, 1.3):
        mug(b, (hx + x, 4.7, 3.05), 1.3)
    s.glow((hx, 4.0, 1.2), 420, 0.5)
    # A table of regulars, dark against the fire.
    table(b, (-3.6, 1.2, 0), (3.6, 1.5), 1.05)
    for x, y, t, pose, hat in ((-5.1, 2.3, 200, "table", "tricorne"), (-3.5, 2.5, 180, "raise", "scarf"), (-1.9, 2.1, 160, "table", "wide")):
        b.box((x, y, 0.32), (0.7, 0.6, 0.64), "timber")
        person(b, (x, y, 0.1), t, pose, hat, 1.38, sit=True)
    for x, y in ((-4.6, 1.3), (-3.1, 0.9), (-2.3, 1.4)):
        mug(b, (x, y, 1.11), 1.25)
    candle(b, (-3.7, 1.2, 1.11), 0.7)
    s.glow((-3.7, 0.9, 2.1), 50, 0.2)
    b.lathe((-2.9, 1.45, 1.11), [(0.12, 0), (0.17, 0.15), (0.15, 0.32), (0.05, 0.42), (0.05, 0.58)], "shutter", sides=7)
    # Barrels on a rack to the left, more to the right behind the bar.
    for x, y, z in ((-7.6, 3.2, 0.55), (-7.6, 4.4, 0.55), (-7.6, 3.8, 1.55)):
        b.stick((x - 0.6, y, z), (x + 0.6, y, z), 0.54, 0.54, "wood", sides=9)
        for d in (-0.4, 0.4):
            b.stick((x + d - 0.05, y, z), (x + d + 0.05, y, z), 0.57, 0.57, "iron", sides=9)
    b.box((5.2, 3.0, 0.6), (5.2, 0.9, 1.2), "wood", 0.9)
    b.box((5.2, 3.0, 1.26), (5.6, 1.2, 0.14), "timber")
    for z in (2.1, 3.0):
        shelf(b, 2.8, 8.4, 5.6, z, ("jar", "jar", "box"))
    for x in (3.4, 4.6, 6.4):
        mug(b, (x, 2.8, 1.33), 1.2)
    for x in (-0.6, 5.2):
        b.stick((x, 2.4, 4.4), (x, 2.4, 3.7), 0.02, 0.02, "dark", sides=3)
        lantern(b, (x, 2.4, 2.55), 0.65, post=False)
    b.stick((0.5, -1.8, 0.55), (0.5, -1.8, 0.62), 0.42, 0.42, "wood", sides=9)
    s.sun(35, 100, 0.8)
    s.glow((3.5, -2.5, 3.6), 150, 1.2)
    s.ambient = 0.2
    s.look.update(calm=0.45, sun=[1, 0.86, 0.62], far=60, warm=0.5)
    s.shoot(out, (0.9, -7.2, 2.7), (-1.1, 2, 2.0), 42)


def shipwright(out):
    s = Set("shipwright", {"planks": "c98a4c", "band": "c98a4c", "trim": "e2b877", "sand": "e6cd98"})
    b = s.block
    b.lump((-10, 30, -2.0), (90, 70, 3.4), "sand", 0.02, 2, vary=0.02)
    s.sea()
    s.ship("sloop", (-12, 30, 4.4), 148, rig=False, size=1.15)
    # Cradle, props and a staging of planks.
    way = Matrix.Translation((-12, 30, 0)) @ Matrix.Rotation(math.radians(148), 4, "Z")
    for y in (-9, -5, -1, 3, 7):
        b.box(way @ Vector((0, y, 1.5)), (6.8, 0.8, 1.0), "timber", b.vary(0.08), turn=148)
        for side in SIDES:
            b.stick(way @ Vector((side * 5.4, y, 0.6)), way @ Vector((side * 3.1, y * 0.93, 5.0)), 0.24, 0.2, "timber", sides=5)
    for side in (1, -1):
        for y in (-8, -3, 2, 7):
            for x in (5.2, 6.6):
                b.stick(way @ Vector((side * x, y, 0.6)), way @ Vector((side * x, y, 6.2)), 0.14, 0.12, "wood", sides=5)
            beam(b, way @ Vector((side * 5.0, y, 5.0)), way @ Vector((side * 6.8, y, 5.0)), 0.2, "wood")
        for x in (5.5, 6.2):
            b.sweep([way @ Vector((side * x, -9, 5.2)), way @ Vector((side * x, 8, 5.2))], 0.6, 0.14, "deck", b.vary(0.1))
    ladder0, ladder1 = way @ Vector((-8.6, 5.2, 0.6)), way @ Vector((-6.9, 5.2, 6.6))
    for d in (-0.35, 0.35):
        o = way.to_3x3() @ Vector((0, d, 0))
        b.stick(ladder0 + o, ladder1 + o, 0.09, 0.09, "wood", sides=4)
    for i in range(9):
        c = ladder0.lerp(ladder1, (i + 0.7) / 9.5)
        o = way.to_3x3() @ Vector((0, 0.35, 0))
        b.stick(c - o, c + o, 0.06, 0.06, "wood", sides=4)
    # Sheer-legs stepping a new mast.
    for dx, dy in ((-5.5, 0), (5.5, 0)):
        b.stick((-14 + dx, 33 + dy, 1), (-13.4, 32, 24), 0.42, 0.3, "timber", sides=6)
    b.stick((-13.4, 32, 23.6), (-13.4, 32, 19.5), 0.07, 0.07, "dark", sides=3)
    b.stick((-13.4, 32, 19.6), (-13.0, 31.4, 7.4), 0.44, 0.52, "spar", sides=7)
    s.part("warehouse", (-38, 52, 1.0), -145, 1.1)
    s.part("shack", (-30, 23, 1.2), -110, 1.1)
    # Timber, a trestle and the men.
    for j, row in enumerate((5, 4, 3)):
        for i in range(row):
            c = (-13.2 + i * 0.95 + j * 0.47, 9.5, 1.55 + j * 0.8)
            b.stick((c[0], c[1] - 3.4, c[2]), (c[0], c[1] + 3.4, c[2]), 0.46, 0.42, "wood", sides=8, shade=b.vary(0.08))
    for x in (-3.6, -0.6):
        for d in (-0.5, 0.5):
            b.stick((x, 11.5 + d, 1.0), (x, 11.5, 2.4), 0.1, 0.1, "timber", sides=4)
    b.sweep([(-5.2, 11.5, 2.5), (1.2, 11.5, 2.5)], 0.7, 0.18, "deck")
    person(b, (-2.2, 12.6, 1.15), 190, "table", "scarf", 1.3)
    person(b, (-6.4, 15, 1.2), -40, "point", "tricorne", 1.35)
    person(b, (-5.0, 15.6, 1.2), 60, "hip", "wide", 1.3)
    person(b, way @ Vector((-5.9, -2.0, 5.3)), 60, "carry", "scarf", 1.3)
    for x, y, k in ((-7.6, 8.6, 1.3), (-6.6, 7.8, 1.2)):
        barrel(b, (x, y, 1.2), k, "wood")
    s.part("palm", (-26, 40, 1), 30, 1.3)
    s.ship("merchantman", (58, 150, 0), 70, sails=0.12)
    s.hills([(-70, 240, 150, 70, 60), (240, 700, 240, 60, 70)])
    s.sun(42, 48)
    s.look.update(calm=0.5)
    s.shoot(out, (4, -10, 6.4), (-4.2, 26, 8.0), 44)


def governor(out):
    s = Set("governor", {"wall": "e9ddbd", "band": "2f5d86", "stone": "d8ccb0"})
    b = s.block
    n = 22
    for i in range(n):  # a chequered floor
        for j in range(12):
            x0, y0 = -11 + i * 1.1, -8 + j * 1.1
            b.face([(x0, y0, 0), (x0 + 1.1, y0, 0), (x0 + 1.1, y0 + 1.1, 0), (x0, y0 + 1.1, 0)], "cream" if (i + j) % 2 else "slate", b.vary(0.03), out=(0, 0, 1))
    wall(b, 5, -11, 13, 6.4, "wall", (-5.4, -2.6, 0.9, 5.0))
    side_wall(b, -8.4, -8, 5, 6.4, "wall", (-3.0, 0.4, 0.9, 5.0))
    b.face([(-11, -8, 6.38), (13, -8, 6.38), (13, 5, 6.38), (-11, 5, 6.38)], "cream", 0.96, out=(0, 0, -1))
    for x0, x1 in ((-11, -5.8), (-2.2, 13)):  # panelling
        b.box(((x0 + x1) / 2, 4.94, 0.55), (x1 - x0, 0.14, 1.1), "wood", 0.95)
        b.box(((x0 + x1) / 2, 4.9, 1.15), (x1 - x0, 0.24, 0.14), "timber")
    b.box((1, 4.85, 6.1), (24, 0.4, 0.4), "gold", 0.95)
    # The tall window and its curtains.
    for z in (0.9, 5.0):
        b.box((-4.0, 4.95, z), (3.4, 0.5, 0.22), "timber")
    for x in (-5.4, -4.0, -2.6):
        b.box((x, 5.1, 2.95), (0.14, 0.2, 4.1), "timber")
    for z in (2.2, 3.6):
        b.box((-4.0, 5.1, z), (2.8, 0.12, 0.1), "timber")
    for side in SIDES:
        for i in range(4):
            x = -4.0 + side * (1.55 + i * 0.26)
            b.stick((x, 4.7, 5.35), (x + side * 0.12, 4.66, 0.4), 0.13, 0.2, "cloth_red", sides=6, shade=b.vary(0.1))
    b.box((-4.0, 4.65, 5.45), (5.2, 0.34, 0.5), "cloth_red", 0.9)
    # Desk, papers, globe and high-backed chair.
    b.box((-2.9, 0.9, 0.55), (3.8, 1.5, 1.0), "timber", 1.0)
    for x in (-4.2, -1.6):
        b.box((x, 0.12, 0.55), (0.9, 0.08, 0.76), "wood")
        b.box((x, 0.06, 0.6), (0.18, 0.06, 0.08), "gold")
    b.box((-2.9, 0.9, 1.1), (4.2, 1.8, 0.14), "wood")
    for x, y, t in ((-2.7, 0.7, 8), (-2.0, 0.9, -14), (-3.4, 1.1, 24)):
        b.box((x, y, 1.185), (0.55, 0.75, 0.02), "cream", b.vary(0.03), turn=t)
    b.stick((-1.55, 0.8, 1.22), (-1.05, 1.0, 1.22), 0.06, 0.06, "cream", sides=7)
    b.lathe((-3.95, 0.7, 1.17), [(0.13, 0), (0.09, 0.15)], "dark", sides=7)
    b.stick((-3.95, 0.7, 1.3), (-3.7, 0.75, 1.85), 0.015, 0.06, "wall", sides=4)
    candle(b, (-1.3, 1.4, 1.17), 0.75)
    gx, gy = -6.6, 1.6
    b.lathe((gx, gy, 0), [(0.5, 0), (0.12, 0.2), (0.1, 0.8), (0.3, 0.9)], "timber", sides=8)
    b.lump((gx, gy, 1.55), 0.66, "cloth_blue", 0.0, 2, vary=0.03)
    for t in (0.5, 2.0, 3.9, 5.2):
        d = Vector((math.cos(t) * 0.5, math.sin(t) * 0.5, 0.25))
        b.lump(Vector((gx, gy, 1.55)) + d, (0.28, 0.28, 0.34), "leaf", 0.25, 1)
    ring = [(gx + math.cos(t) * 0.78, gy, 1.55 + math.sin(t) * 0.78) for t in (i * math.pi / 9 for i in range(19))]
    b.sweep(ring, 0.1, 0.06, "gold", up=(0, 1, 0), caps=False)
    b.box((-0.4, 2.8, 1.5), (1.1, 0.18, 2.3), "cloth_red", 0.9, turn=-16)
    b.box((-0.4, 2.8, 2.7), (1.3, 0.26, 0.24), "gold", turn=-16)
    person(b, (-3.75, 3.0, 0), 165, "hip", "wig", 1.55, coat=1.15)
    b.stick((-4.35, 2.7, 0), (-4.27, 2.85, 1.42), 0.04, 0.05, "figure", sides=5)
    # Pictures without subjects, and a side table, for the quiet side.
    for x, w, h in ((1.3, 1.9, 2.4), (4.4, 2.8, 2.0), (8.2, 1.9, 2.4)):
        b.box((x, 4.9, 3.3), (w + 0.4, 0.16, h + 0.4), "gold", 0.95)
        b.box((x, 4.82, 3.3), (w, 0.1, h), "sand" if 4 < x < 5 else "timber")
    b.box((4.4, 4.76, 2.75), (2.8, 0.06, 0.9), "cloth_blue")
    b.lump((4.9, 4.74, 3.18), (0.8, 0.03, 0.3), "leafdark", 0.1, 1, flat_base=True)
    table(b, (5.0, 3.9, 0), (3.0, 0.9), 1.1, "timber")
    b.lathe((5.0, 3.9, 1.16), [(0.16, 0), (0.28, 0.25), (0.12, 0.55), (0.18, 0.65)], "cloth_blue", sides=8)
    s.part("palm", (-9, 26, -5), 40, 1.1)
    s.part("house_english", (-14, 60, -6), 160)
    s.ship("merchantman", (-26, 130, -8), 70, sails=0.12)
    s.sea((0, 0, -8))
    s.sun(34, 118, 1.15)
    s.glow((2.0, -4.0, 5.0), 420, 1.5)
    s.ambient = 0.36
    s.look.update(calm=0.5, far=60, exposure=1.3, warm=0.2)
    s.shoot(out, (0.8, -7.8, 3.0), (-1.2, 2, 2.4), 43)


def jail(out):
    s = Set("jail", {"stone": "a9a797", "wall": "97978c"})
    b = s.block
    r = b.random

    def masonry(place, wide, high, skip=None):
        row = 0
        z = 0
        while z < high - 0.05:
            h = 0.72
            x = -0.6 * (row % 2)
            while x < wide:
                w = 1.0 + r.random() * 0.5
                x0, x1 = max(0, x), min(wide, x + w)
                if x1 > x0 and not (skip and x1 > skip[0] and x0 < skip[1] and z + h > skip[2] and z < skip[3]):
                    place(x0, x1, z, min(high, z + h), 0.09 * r.random())
                x += w
            z += h
            row += 1
    back = lambda x0, x1, z0, z1, d: b.box((-9 + (x0 + x1) / 2, 5.2 - d, (z0 + z1) / 2), (x1 - x0 - 0.05, 0.5, z1 - z0 - 0.05), "stone", b.vary(0.09))
    left = lambda x0, x1, z0, z1, d: b.box((-7.4 + d, 5.2 - (x0 + x1) / 2, (z0 + z1) / 2), (0.5, x1 - x0 - 0.05, z1 - z0 - 0.05), "stone", b.vary(0.09) * 0.95)
    masonry(back, 22, 5.6, (4.4, 6.9, 2.9, 4.9))
    masonry(left, 13, 5.6)
    b.box((2, 5.7, 1.45), (22, 0.3, 2.9), "wall", 0.7)
    b.box((-7.9, -1, 2.8), (0.3, 13, 5.6), "wall", 0.7)
    for x0, x1 in ((-9, -4.6), (-2.1, 13)):
        b.box(((x0 + x1) / 2, 5.7, 4.0), (x1 - x0, 0.3, 3.4), "wall", 0.7)
    b.box((-3.35, 5.7, 5.4), (2.6, 0.3, 0.9), "wall", 0.7)
    for i in range(4):
        x = -4.2 + i * 0.58
        b.stick((x, 5.2, 2.7), (x, 5.2, 5.1), 0.07, 0.07, "iron", sides=5)
    b.box((2, -1, 5.75), (24, 13, 0.3), "wall", 0.6)
    b.box((2, -1, -0.35), (24, 14, 0.3), "wall", 0.5)
    for i in range(16):
        for j in range(9):
            b.box((-7 + i * 1.3 + 0.6 * (j % 2), -6 + j * 1.3, -0.1), (1.24, 1.24, 0.2 + r.random() * 0.05), "stone", b.vary(0.1) * 0.85)
    # The cell bars, with the door standing where the menu will be.
    y = -0.4
    for i in range(33):
        x = -0.6 + i * 0.42
        b.stick((x, y, 0), (x, y, 5.6), 0.065, 0.065, "iron", sides=5)
    for z in (0.4, 2.7, 5.0):
        b.box((6.0, y, z), (13.4, 0.16, 0.16), "iron")
    b.box((2.0, y - 0.1, 2.3), (0.5, 0.2, 0.7), "iron")
    # Bench, prisoner, chains, bucket and straw.
    b.box((-4.7, 4.2, 0.62), (4.0, 1.1, 0.16), "wood", 0.9)
    for x in (-6.4, -3.0):
        b.box((x, 4.2, 0.3), (0.2, 1.0, 0.6), "timber")
    person(b, (-4.2, 4.0, 0.12), 170, "table", "none", 1.42, sit=True)
    for x in (-6.4, -5.6):
        for i in range(7):
            b.stick((x + 0.05 * (i % 2), 4.86, 3.3 - i * 0.17), (x + 0.05 * ((i + 1) % 2), 4.86, 3.15 - i * 0.17), 0.05, 0.05, "iron", sides=4)
        ring = [(x + math.cos(t) * 0.17, 4.84, 1.95 + math.sin(t) * 0.17) for t in (i * math.pi / 4 for i in range(9))]
        b.sweep(ring, 0.08, 0.06, "iron", up=(0, 1, 0), caps=False)
    for i in range(90):
        t, d = r.random() * 6.3, r.random()
        c = Vector((-5.4 + math.cos(t) * d * 1.9, 1.9 + math.sin(t) * d * 1.1, 0.08 + 0.3 * (1 - d)))
        w = Vector((math.cos(t * 3), math.sin(t * 5), r.random() * 0.4)) * 0.5
        b.stick(c - w, c + w, 0.03, 0.03, "sand", sides=3, shade=b.vary(0.1))
    b.lump((-5.4, 1.9, -0.1), (1.9, 1.1, 0.45), "sand", 0.12, 1, 0.9)
    b.lathe((-2.4, 2.4, 0), [(0.34, 0), (0.44, 0.7)], "wood", sides=9)
    b.lathe((-2.4, 2.4, 0.2), [(0.42, 0), (0.42, 0.08)], "iron", sides=9)
    mug(b, (-3.2, 2.0, 0), 1.6)
    s.sun(38, 172, 1.6)
    s.glow((3.0, -4.6, 3.2), 260, 0.6)
    s.glow((-3.4, 3.6, 4.2), 60, 0.8)
    s.ambient = 0.22
    s.look.update(calm=0.4, sun=[0.98, 0.95, 0.85], far=60, exposure=1.35, warm=0.12)
    s.shoot(out, (0.8, -7.4, 2.8), (-1.1, 2, 2.2), 43)


# --- out of doors -----------------------------------------------------------------------------------


def chest(b, at, turn, size=1.0, open_lid=True):
    p = Block(6)
    p.box((0, 0, 0.4), (1.5, 0.95, 0.8), "wood")
    for x in (-0.6, 0, 0.6):
        p.box((x, 0, 0.4), (0.14, 1.02, 0.84), "iron")
    if open_lid:
        p.lump((0, 0, 0.75), (0.68, 0.4, 0.3), "gold", 0.12, 1)
        lid = Block(7)
        lid.stick((-0.75, 0, 0), (0.75, 0, 0), 0.48, 0.48, "wood", sides=8)
        for x in (-0.6, 0, 0.6):
            lid.stick((x - 0.07, 0, 0), (x + 0.07, 0, 0), 0.52, 0.52, "iron", sides=8)
        p.add(lid, matrix=Matrix.Translation((0, 0.72, 0.95)))
    b.add(p, at, turn, size)


def coins(b, at, n, spread):
    r = b.random
    for _ in range(n):
        t, d = r.random() * 6.3, r.random() ** 0.7 * spread
        x, y = at[0] + math.cos(t) * d, at[1] + math.sin(t) * d
        h = 0.06 * (1 + int(r.random() * 5 * (1 - d / spread)))
        b.stick((x, y, at[2]), (x, y, at[2] + h), 0.13, 0.13, "gold", sides=7, shade=b.vary(0.08))


def divide(out):
    s = Set("divide", {"flag": "2f2a28", "band": "b5402c", "sand": "efd9a4", "hill": "7fa568"})
    b = s.block
    b.lump((-16, 14, -2.6), (52, 34, 4.0), "sand", 0.02, 2, vary=0.015)
    s.sea()
    z = 1.32
    # A sailcloth on the sand holds the plunder.
    b.box((-5.0, 13.5, z), (6.4, 4.6, 0.06), "cream", turn=8)
    chest(b, (-6.2, 14.4, z), 14, 1.3)
    chest(b, (-3.6, 14.8, z), -16, 1.05)
    coins(b, (-5.0, 12.7, z), 60, 1.7)
    for x, y, p in ((-3.0, 13.0, "cloth_blue"), (-2.6, 13.5, "cloth_red"), (-2.5, 12.8, "cloth_yellow")):
        b.stick((x - 0.6, y, z + 0.22), (x + 0.6, y + 0.2, z + 0.22), 0.2, 0.2, p, sides=8)
    b.lathe((-7.6, 12.6, z), [(0.2, 0), (0.34, 0.3), (0.14, 0.62), (0.22, 0.75)], "gold", sides=8)
    for x, y, k in ((-9.6, 17.4, 1.3), (-10.8, 17.0, 1.3), (-10.2, 18.3, 1.3)):
        barrel(b, (x, y, z - 0.05), k, "wood")
    crate(b, (0.0, 17.5, z - 0.1), 1.4, 20)
    for x, y, t, pose, hat, sit in ((-5.2, 17.4, 180, "point", "tricorne", False), (-8.4, 15.6, -120, "hip", "scarf", False), (-9.5, 13.2, -90, "down", "wide", False), (-1.0, 15.4, 120, "down", "scarf", False),
                                    (-0.6, 12.6, 80, "hip", "tricorne", False), (-3.0, 17.9, 170, "raise", "wide", False), (-7.0, 18.2, 190, "down", "scarf", False)):
        person(b, (x, y, z - 0.05), t, pose, hat, 1.35, sit)
    s.part("palm_clump", (-19, 24, 0.9), 30, 1.35)
    s.part("palm", (-14.5, 9, 0.9), 40, 1.15)
    s.part("rocks", (5, 31, -0.6), 30, 0.55)
    s.part("small_boat", (12.5, 27, 0.4), -60, 1.0)
    s.ship("sloop", (3, 74, 0), 80, sails=0.12, flag=110)
    s.hills([(-90, 260, 120, 60, 44), (260, 800, 240, 60, 60)])
    s.sun(24, -48)
    s.look.update(sky=["8fb5b8", "f7c98a"], sun=[1, 0.88, 0.7], calm=0.4)
    s.shoot(out, (0.8, -3.6, 5.2), (-2.6, 20, 3.6), 44)


def prize(out):
    s = Set("prize", {"band": "e0a92e", "flag": "f6ecd4"})
    b = s.block
    s.sea()
    holder = s.ship("merchantman", (0, 0, 0), 180, sails=1, swing=0)
    for o in descend(holder):  # clear the sails that hang before the camera
        if o.name.startswith(("Sail_1", "Sail_3", "Sail_8", "Sail_6", "Spar_6", "Spar_1", "Sail_0", "Spar_0")):
            o.hide_render = True
    # We stand by the foremast looking aft: port and starboard are swapped, and aft is ahead.
    z = 3.25
    for x, y, k, t in ((-4.7, -6.4, 1.6, 12), (-3.0, -6.0, 1.2, -10), (-4.6, -6.3, 1.1, 30)):
        crate(b, (x, y, z + (1.6 if k == 1.1 else 0)), k, t, "wood")
    chest(b, (-1.6, -4.3, z), -14, 1.2)
    coins(b, (-1.4, -5.3, z), 18, 0.8)
    for x, y in ((-5.2, -8.4), (-5.6, -7.6)):
        barrel(b, (x, y, z), 1.2, "wood")
    for x, y, k in ((-3.4, -7.4, 1.0), (-2.7, -7.2, 0.9)):
        sack(b, (x, y, z), k)
    for x, y, t, pose, hat in ((-0.3, -3.5, 150, "point", "tricorne"), (2.3, -3.4, 100, "hip", "scarf"), (3.4, 1.0, 175, "down", "wide"), (-1.8, 1.9, 200, "carry", "scarf")):
        person(b, (x, y, z), t, pose, hat, 1.32)
    for x, t in ((-3.4, 170), (0.8, 190)):
        person(b, (x, 6.6, 5.6), t, "down" if x > 0 else "hip", "tricorne", 1.3)
    s.ship("sloop", (-25, 22, 0), 165, sails=1, swing=30, flag=150)
    s.hills([(200, 800, 240, 60, 60)])
    s.sun(38, 48)
    s.look.update(calm=0.45, sky=["93bcc2", "f4dba8"])
    s.shoot(out, (2.2, -11.4, 8.6), (0.2, 2, 5.0), 58)


def marooned(out):
    s = Set("marooned", {"flag": "2f2a28", "sand": "f1dca8"})
    b = s.block
    b.lump((-10, 34, -2.2), (17, 11, 4.0), "sand", 0.04, 2, vary=0.015)
    b.lump((-14, 37, -1.0), (8, 6, 3.6), "sand", 0.05, 2, vary=0.015)
    s.sea()
    s.part("palm", (-14.5, 37, 2.2), -40, 1.12)
    s.part("rocks", (-22, 32, -0.4), 60, 0.5)
    s.part("rocks", (4.5, 36, -0.6), 160, 0.4)
    person(b, (-8.2, 31.5, 1.55), -28, "table", "tricorne", 1.7, sit=True)
    barrel(b, (-11.4, 31.0, 1.4), 1.2, "wood")
    crate(b, (-5.4, 32.2, 1.2), 1.2, 25)
    b.lathe((-6.7, 30.4, 1.25), [(0.16, 0), (0.22, 0.2), (0.19, 0.44), (0.07, 0.58), (0.07, 0.8)], "shutter", sides=7)
    b.sweep([(-12.6, 29.6, 1.0), (-9.4, 28.7, 1.15)], 0.4, 0.14, "wood")
    s.ship("brigantine", (20, 190, 0), -30, sails=1, swing=18, flag=30)
    s.sun(30, -30)
    s.look.update(sky=["86b3ba", "f6d59c"], calm=0.3, sun=[1, 0.92, 0.78])
    s.shoot(out, (0, -4, 6.2), (-0.6, 36, 5.8), 38)


def expedition(out):
    """From the landing place, two explorers catch sight of the old terraces."""
    s = Set("expedition", {"stone": "c3ae80", "earth": "ba8954", "hill": "659064", "sea": "418d8c"})
    b = s.block
    s.sea()
    s.hills([(-82, 153, 86, 55, 48), (71, 201, 121, 75, 54)])
    b.lump((-20, 68, -4), (76, 39, 8), "hill", 0.06, 3)
    b.lump((-13, 8, -2.7), (21, 10, 4), "sand", 0.035, 3)
    for x, y, z, scale in ((-16, 58, 2.5, 1), (5, 81, 3, 0.65)):
        for step in range(8):
            width = (26 - 2.5 * step) * scale
            b.box((x, y, z + (step * 1.7 + 0.8) * scale), (width, width, 1.8 * scale), "stone",
                  bevel=0.12, taper=0.94, vary=0.05)
        for i in range(32):
            b.box((x, y - (14 - i * 0.34) * scale, z + (i + 0.5) * 0.425 * scale),
                  (3.8 * scale, 0.75 * scale, 0.5 * scale), "plaster")
        for dx in (-2.1, 2.1):
            b.box((x + dx * scale, y, z + 15.4 * scale), (2.6 * scale, 6 * scale, 3.6 * scale), "stone")
        b.box((x, y, z + 17.6 * scale), (7.8 * scale, 7 * scale, 1.1 * scale), "brick")
    for i in range(17):
        s.part("tree_clump", (-43 + 5 * i, 39 + 3 * (i % 3), 1.6), i * 37, 0.32 if i in (5, 6) else 0.78)
    for x, y, size in ((-9, 12, 0.87), (-11, 15, 1.16), (8, 22, 1.25), (11, 27, 1.4)):
        s.part("palm", (x, y, 0.4), 24 + 8 * x, size)
    s.part("rocks", (-1, 14, -0.44), 13, 0.42)
    s.part("small_boat", (3.6, 17, 0), 50)
    person(b, (-4.2, 7.7, 0.92), 20, "point", "tricorne", 1.15)
    person(b, (-5.4, 7, 1), 12, "hip", "wide", 1.1)
    crate(b, (-3.6, 6.7, 0.9), 0.75, -18)
    s.sun(24, 56)
    s.look.update(sky=["659fa6", "ffe2a4"], sun=[1, 0.88, 0.69], calm=0.2, far=170)
    s.shoot(out, (0, -9, 3.25), (0, 46, 8.6), 53)


def title(out):
    s = Set("title", {"band": "b5402c", "flag": "2f2a28", "sea": "5d9a98", "sail": "fbf0d6"})
    s.sea()
    s.ship("brigantine", (25, 82, 0), 52, sails=1, swing=16, flag=40, size=1.25)
    s.ship("sloop", (-16, 330, 0), 60, sails=1, swing=24, size=1.2)
    s.hills([(-240, 900, 210, 60, 62), (-90, 1000, 160, 60, 40), (420, 1000, 200, 60, 50)])
    s.sun(16, 100)
    s.look.update(sky=["e8a578", "fbe0a6"], sun=[1, 0.86, 0.66], calm=0.0, disc=[0.47, 0.52, 0.10], far=700, side="left")
    s.shoot(out, (0, -10, 7.5), (0, 100, 21), 38)


SCENES = [port_english, port_spanish, port_french, port_pirate, merchant, tavern, shipwright, governor, divide, prize, jail, marooned, expedition, title]


def main(args):
    out = pathlib.Path(args[0])
    out.mkdir(parents=True, exist_ok=True)
    for scene in SCENES:
        if not args[1:] or scene.__name__ in args[1:]:
            scene(out)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
