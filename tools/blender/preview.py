"""Renders contact sheets of the finished models, so the art can be judged without starting the game.

    blender --background --factory-startup --python tools/blender/preview.py -- <game/art> <output folder> [sheet ...]

Sheets: outlines, travel, battle, close, damaged, hurt, far, towns.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).parent))

import bpy
from mathutils import Vector

from kit import fresh, linear

SHIPS = ["sloop", "brigantine", "merchantman"]


def paint(name, hexcode, emit=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*((0, 0, 0) if emit else linear(hexcode)), 1)
    b.inputs["Roughness"].default_value = 0.7
    b.inputs["Specular IOR Level"].default_value = 0
    if emit:
        b.inputs["Emission Color"].default_value = (*linear(hexcode), 1)
        b.inputs["Emission Strength"].default_value = 1
    return m


def stage(wide, high, sea=True, sun=(48, -35)):
    fresh()
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = wide, high
    scene.view_settings.view_transform = "Standard"
    scene.eevee.taa_render_samples = 16
    world = scene.world = bpy.data.worlds.new("World")
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value = (*linear("cfe6ee"), 1)
    back.inputs[1].default_value = 0.6
    lamp = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    lamp.data.energy, lamp.data.color, lamp.data.angle = 3.4, linear("fff0d2"), 0.01
    lamp.rotation_euler = (math.radians(90 - sun[0]), 0, math.radians(sun[1]))
    scene.collection.objects.link(lamp)
    if sea:
        bpy.ops.mesh.primitive_plane_add(size=8000, location=(0, 0, 0))
        bpy.context.object.data.materials.append(paint("Water", "3f949c"))
    return scene


def load(path, at=(0, 0, 0), turn=0, torn=0, lost=0, wreck=0, nation=None, swing=0):
    """Brings in a model. `torn` and `lost` count sails from the highest number down."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    names = {o.name.split(".")[0]: o for o in new}
    holder = bpy.data.objects.new("Holder", None)
    bpy.context.scene.collection.objects.link(holder)
    for o in new:
        if o.parent is None:
            o.parent = holder
    holder.location, holder.rotation_euler = at, (0, 0, math.radians(turn))
    sails = sorted(int(n[5:]) for n in names if n.startswith("Sail_"))
    for n in sails:
        gone, ripped = n >= len(sails) - lost, n >= len(sails) - lost - torn
        names[f"Sail_{n}"].hide_render = ripped or gone
        names[f"Torn_{n}"].hide_render = gone or not ripped
        if swing:
            yard = names[f"Yard_{n}"]
            yard.rotation_mode = "XYZ"
            yard.rotation_euler = (0, 0, math.radians(swing if yard.get("kind") == "square" else -swing * 0.7))
    for i in range(3):
        if f"Wreck_{i}" in names:
            names[f"Wreck_{i}"].hide_render = i >= wreck
    if nation:
        for o in new:
            for slot in o.material_slots:
                key = slot.material.name.split(".")[0]
                if key in nation:
                    slot.material = paint(key, nation[key])
    return holder


def camera(scene, target, distance, tilt, yaw=0, fov=42, ortho=None):
    """The game's camera: `tilt` degrees down, looking along a heading of `yaw`."""
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(cam)
    t, y = math.radians(tilt), math.radians(yaw)
    back = Vector((-math.sin(y) * math.cos(t), -math.cos(y) * math.cos(t), math.sin(t)))
    cam.location = Vector(target) + back * distance
    cam.rotation_euler = (math.radians(90 - tilt), 0, -y)
    cam.data.clip_end = 9000
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    if ortho:
        cam.data.type, cam.data.ortho_scale, cam.data.sensor_fit = "ORTHO", ortho, "HORIZONTAL"
    scene.camera = cam


def shoot(scene, path):
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


ENGLISH = {"planks": "9a5a30", "band": "2f5d86"}
SPANISH = {"planks": "b87a35", "band": "e0a92e"}
FRENCH = {"planks": "8a5534", "band": "e9e2cf"}


def outlines(art, out):
    scene = stage(1800, 620, sea=False)
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 1
    x = -56
    for name, gap in zip(SHIPS, (42, 60, 0)):
        load(art / "ships" / f"{name}.glb", (x, 0, 0), -90, swing=0)
        x += gap
    ink = paint("Ink", "000000", emit=True)
    for o in bpy.data.objects:
        for slot in o.material_slots:
            slot.material = ink
    camera(scene, (0, 0, 21), 300, 0, ortho=152)
    shoot(scene, out / "outlines.png")


def spread(art, scene, far=False, step=70):
    for row, (nation, turn) in enumerate(((ENGLISH, -65), (SPANISH, 20), (FRENCH, 140))):
        for i, name in enumerate(SHIPS):
            load(art / "ships" / f"{name}{'_far' if far else ''}.glb", ((i - 1) * step, (1 - row) * step * 1.05, 0), turn + i * 14, nation=nation, swing=18)


def travel(art, out):
    scene = stage(1440, 900)
    spread(art, scene, step=95)
    camera(scene, (0, 0, 0), 520, 56)
    shoot(scene, out / "travel.png")


def far(art, out):
    scene = stage(1440, 900)
    spread(art, scene, far=True, step=95)
    camera(scene, (0, 0, 0), 520, 56)
    shoot(scene, out / "far.png")


def battle(art, out):
    scene = stage(1440, 900)
    load(art / "ships/merchantman.glb", (12, 38, 0), -75, nation=SPANISH, swing=20)
    load(art / "ships/brigantine.glb", (-48, 0, 0), -50, nation=FRENCH, swing=20)
    load(art / "ships/sloop.glb", (30, -25, 0), 60, nation=ENGLISH, swing=-20)
    camera(scene, (0, 0, 8), 200, 42)
    shoot(scene, out / "battle.png")


def damaged(art, out):
    scene = stage(1800, 1000)
    for row, state in enumerate((dict(torn=2, wreck=1), dict(torn=9, lost=1, wreck=3))):
        for i, name in enumerate(SHIPS):
            load(art / "ships" / f"{name}.glb", ((i - 1) * 58 + 4, (0.5 - row) * 62 - 8, 0), -68, swing=16, **state)
    camera(scene, (0, 0, 8), 190, 40)
    shoot(scene, out / "damaged.png")


def close(art, out):
    for name, back in zip(SHIPS, (44, 62, 80)):
        for view, yaw in (("bow", 145), ("stern", 38)):
            scene = stage(1400, 1000)
            load(art / "ships" / f"{name}.glb", swing=0)
            camera(scene, (0, 0, back * 0.24), back, 24, yaw)
            shoot(scene, out / f"close_{name}_{view}.png")


def hurt(art, out):
    """Wreckage close up, one side of each ship."""
    scene = stage(1800, 900)
    for i, name in enumerate(SHIPS):
        load(art / "ships" / f"{name}.glb", ((i - 1) * 34, -i * 4, 0), -90, lost=9, wreck=3)
    camera(scene, (0, 0, 4), 70, 35)
    shoot(scene, out / "hurt.png")


TOWNS = {
    "houses": ("house_english house_spanish house_french shack tavern warehouse governor_house hut_market", 4, 27),
    "landmarks": ("church_english church_spanish chapel_french fort_round lighthouse windmill", 3, 46),
    "waterfront": ("dock crane small_boat buoy beached_hulk rocks palm palm_clump tree_clump", 5, 25),
    "fort": ("fort_star", 1, 90),
    "coast": ("skull_rock waterfall idol stack rock_arch cabin", 3, 51),
    "street": ("cottage_english cottage_spanish cottage_french cottage_pirate cart well garden hut_market", 4, 20),
    "plants": ("palm palm_clump tree_clump banana mangrove bush sea_grape cactus grass driftwood dead_tree grove_far", 4, 22),
    "wildlife": ("dolphin gull", 2, 4),
}


def town_part(art, name, at):
    """Read the packed model and multiply its paint by the same pictures as the game."""
    import gzip
    import tempfile
    with tempfile.TemporaryDirectory() as directory:
        path = pathlib.Path(directory) / (name + ".glb")
        path.write_bytes(gzip.decompress((art / "towns" / (name + ".glb.gz")).read_bytes()))
        holder = load(path, at, 202)
    for obj in holder.children_recursive:
        for slot in obj.material_slots:
            material = slot.material
            key = material.name.split(".")[0]
            path = art / "textures" / ("leaves.png" if key == "leaves" else key + "_colour.jpg")
            if not path.exists() or material.get("painted"):
                continue
            material["painted"] = True
            nodes, links = material.node_tree.nodes, material.node_tree.links
            shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
            base = shader.inputs["Base Color"]
            image = nodes.new("ShaderNodeTexImage")
            image.image = bpy.data.images.load(str(path.resolve()), check_existing=True)
            mix = nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs[0].default_value = 1
            mix.inputs[1].default_value = base.default_value
            if base.links:
                links.new(base.links[0].from_socket, mix.inputs[1])
            links.new(image.outputs[0], mix.inputs[2])
            links.new(mix.outputs[0], base)
            if key == "leaves":
                links.new(image.outputs[1], shader.inputs["Alpha"])


def towns(art, out):
    for sheet, (names, per, gap) in TOWNS.items():
        scene = stage(4320, 2700, sea=False)
        bpy.ops.mesh.primitive_plane_add(size=4000, location=(0, 0, -0.05))
        bpy.context.object.data.materials.append(paint("Ground", "b9b27a"))
        names = names.split()
        rows = math.ceil(len(names) / per)
        for i, name in enumerate(names):
            x = (i % per - (per - 1) / 2) * gap
            y = ((rows - 1) / 2 - i // per) * gap * 1.15
            town_part(art, name, (x - (8 if name == "dock" else 0), y + (18 if name == "dock" else 0), 0))
        camera(scene, (0, 0, gap * (0.065 if sheet == "fort" else 0.15)), gap * 4, 36, ortho=gap * max(per, rows * 1.56))
        shoot(scene, out / f"{sheet}.png")


def main(args):
    art, out = pathlib.Path(args[0]), pathlib.Path(args[1])
    out.mkdir(parents=True, exist_ok=True)
    sheets = {f.__name__: f for f in (outlines, travel, battle, close, damaged, hurt, far, towns)}
    for name in args[2:] or sheets:
        sheets[name](art, out)


main(sys.argv[sys.argv.index("--") + 1:])
