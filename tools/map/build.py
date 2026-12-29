# /// script
# requires-python = ">=3.11"
# dependencies = ["shapely==2.1.2", "numpy==2.3.4", "contourpy==1.3.3"]
# ///
"""Compile the supplied Caribbean survey for the sea, the chart and the pilots.

uv run tools/map/build.py <directory containing Assets>
Only the coastline, soundings and positions are needed at runtime.
"""
import configparser
import json
import math
import struct
import sys
from pathlib import Path

import numpy as np
from contourpy import contour_generator
from shapely.geometry import Point, Polygon, box
from shapely.ops import nearest_points, unary_union

SCALE = 12
WEST, EAST, NORTH, SOUTH = -12840, 9336, -7464, 6600
ANCHORAGE = 62

# Rows of the 44-town table, in archive order. Keys survive a change of spelling or era.
CITIES = """
antigua barbados campeche caracas cartagena coro cumana curacao eleuthera keys gibraltar granada
bahama guadeloupe havana leogane maracaibo margarita martinique montserrat nevis nassau nombre panama
petitGoave portDePaix portRoyal portobelo cabello principe hacha sanJuan catalina santoDomingo santiago
santaMarta augustine eustatius kitts martin tortuga puertoEspana veracruz villahermosa
""".split()
# Local names used in the sailing game.
NAMES = {
    "portRoyal": "Port Royal", "santiago": "Santiago de Cuba", "petitGoave": "Petit-Goâve", "leogane": "Léogâne",
    "portobelo": "Portobelo", "principe": "Puerto Príncipe", "veracruz": "Veracruz", "cumana": "Cumaná",
    "curacao": "Willemstad · Curaçao", "antigua": "St John’s · Antigua", "barbados": "Bridgetown · Barbados",
    "puertoEspana": "Trinidad", "hacha": "Rio de la Hacha",
}
EXTRA = {
    "baracoa": ("Baracoa", 1141, 603), "trinidad": ("Trinidad de Cuba", 945, 653),
    "trujillo": ("Trujillo", 611, 412), "cap": ("Cap-Français", 1276, 589),
    "grenada": ("Grenada", 1686, 239), "bonaire": ("Bonaire", 1448, 247), "saba": ("Saba", 1611, 506),
    "kalinago": ("Kalinago · Dominica", 1710, 384), "miskitu": ("Miskitu · The Cape", 708, 338),
}
# Move the anchorage to the open side of a bar, or to the landing of an inland town.
LANDINGS = {"panama": (888, 148), "granada": (768, 241), "principe": (994, 692)}
PASSAGES = {
    "atlantic": ("Europe · Atlantic", 9200, -2280), "yucatan": ("The Gulf", -8100, -4070),
    "main": ("Europe · Guianas", 9200, 4340), "florida": ("Florida Channel", -1220, -7300),
}

# Offshore soundings. These and the heights are in the same local frame as the survey.
BANKS = [
    ("Gulf of Guacanayabo", 1010, 606, 80), ("Portland Bight", 1010, 485, 65), ("Morant Cays", 1060, 472, 55),
    ("Pedro Shallows", 937, 467, 90), ("Rochelois Bank", 1175, 542, 24), ("Cape Cruz Reef", 1000, 571, 56),
    ("Navassa Shelf", 1127, 519, 60), ("Formigas Bank", 1073, 519, 68), ("Mole Reef", 1155, 571, 40),
    ("Maisi Shallows", 1148, 578, 28), ("Limonade Reef", 1304, 610, 58), ("Hogsty Reef", 1162, 666, 65),
    ("Great Bahama Bank", 959, 756, 130), ("Cay Sal Bank", 871, 766, 116), ("Dry Tortugas", 766, 784, 85),
    ("Campeche Bank", 488, 702, 146), ("Chinchorro Bank", 594, 535, 105), ("Lighthouse Reef", 603, 488, 70),
    ("Rosalind Bank", 869, 422, 148), ("Serranilla Bank", 897, 397, 116), ("Miskito Cays", 770, 355, 92),
    ("San Blas", 977, 166, 56), ("Los Roques", 1471, 238, 75), ("Aves Ridge", 1603, 391, 70),
    ("Virgin Passage", 1537, 502, 30), ("Silver Bank", 1377, 602, 118), ("Turks Bank", 1294, 670, 91),
    ("Shark Reef", 1567, 1113, 56),
]


def place(u, v):
    return (u - 1070) * SCALE, (550 - v) * SCALE


def read_assets(folder):
    # Only read topography and names. No archive path is ever used as an output filename.
    files = {}
    for pack in sorted((folder / "Assets").glob("*.FPK")):
        with pack.open("rb") as fp:
            _, count = struct.unpack("<II", fp.read(8))
            for _ in range(count):
                size, = struct.unpack("<I", fp.read(4))
                raw = fp.read((size + 3) & ~3)[:size]
                key = "".join(chr(ch - 1) for ch in raw if ch > 3).lower()
                _, length, offset = struct.unpack("<QII", fp.read(16))
                if key.endswith("_h.bmp") or key in ("landscape.ini", "citynames_enu.txt", "location_names_enu.txt"):
                    resume = fp.tell()
                    fp.seek(offset)
                    files[key] = fp.read(length)
                    fp.seek(resume)
    return files


def terrain(files):
    layout = configparser.ConfigParser(interpolation=None, strict=False)
    layout.read_string(files["landscape.ini"].decode("latin1"))
    parts, peaks = {}, []
    for region in layout.values():
        if "heightmap" not in region:
            continue
        name = region["heightmap"].lower()
        buf = files[name]
        width, height = struct.unpack_from("<ii", buf, 18)
        offset, = struct.unpack_from("<I", buf, 10)
        assert struct.unpack_from("<H", buf, 28)[0] == 8
        samples = np.frombuffer(buf, dtype="uint8", offset=offset).reshape(height, -1)[::-1, :width]
        step = float(region["xyscale"]) * SCALE
        x, z = place(float(region["xpos"]), float(region["ypos"]))
        gx = x + np.arange(-1, width + 1) * step
        gz = z + np.arange(-1, height + 1) * step
        surface = contour_generator(x=gx, y=gz, z=np.pad(samples, 1))
        outlines = []
        for ring in surface.lines(float(layout["Global"]["WaterLevel"]) + .5):
            poly = Polygon(ring)
            if poly.is_valid and poly.exterior.is_ccw:
                outlines.append(poly)
        assert outlines, name
        parts[name[:-6]] = outlines
        if max(p.area for p in outlines) > 20000:
            row, col = np.unravel_index(samples.argmax(), samples.shape)
            peaks.append(dict(x=round(gx[col + 1], 1), z=round(gz[row + 1], 1),
                              radius=round(min(330, width * step * .38)), height=int(samples.max()) - 95))
    assert len(parts) == 58
    return parts, peaks


def towns(folder, files):
    # Coordinates in the live scenario table are in chart cells, four terrain units to a cell.
    # The separate cityloc overlay uses a different scale.
    image = (folder.parent / "decomp" / "img.bin").read_bytes()
    start = image.index(struct.pack("<6I", 421, 117, 6, 0x00060c01, 2, 80))
    names = files["citynames_enu.txt"].decode("utf-16").splitlines()[1:45]
    assert len(CITIES) == len(names) == 44
    for i, (key, line) in enumerate(zip(CITIES, names)):
        x, y, kind = struct.unpack_from("<3I", image, start + i * 32)
        name = line.split(",")[0]
        assert (kind == 32768) == (key in LANDINGS)
        yield key, NAMES.get(key, name), name, x * 4, y * 4
    for key, (name, x, y) in EXTRA.items():
        yield key, name, "", x, y


# Clues on the walking map are generated, not fixed cities. Keep their variants
# and place them once per chart so saved bearings always refer to the same object.
CLUES = [
    ("Rock Arch", "rock_arch"), ("Horseshoe Rock", "horseshoe"), ("Anvil Rock", "anvil"),
    ("Knife Rock", "knife"), ("Skull Rock", "skull_rock"), ("Stone Head", "idol"),
    ("Deserted Cabin", "cabin"), ("Geyser", "geyser"), ("Waterfall", "waterfall"),
    ("Monolith", "monolith"), ("Totem", "totem"), ("Hanging Skeleton", "gibbet"),
    ("Inca Temple", "inca_temple"), ("Old Temple", "old_temple"), ("Small Temple", "small_temple"),
    ("Temple Stairs", "temple_stair"), ("Temple Wall", "temple_wall"), ("Temple Head", "idol"),
    ("Dead Tree", "bare_tree"), ("Two Dead Trees", "dead_tree"), ("Three Dead Trees", "three_snags"),
    ("Palm Tree", "palm"), ("Two Palm Trees", "two_palms"), ("Three Palm Trees", "palm_clump"),
    ("Grove of Trees", "tree_clump"), ("Marooned Beach", "beached_hulk"), ("Prison Fort", "fort_round"),
    ("Lost City", "ruins"), ("Hidden Stronghold", "fort_star"), ("Sea Stack", "stack"),
]
VILLAGES = [
    ("Spanish village", "cottage_spanish"), ("English village", "cottage_english"),
    ("French village", "cottage_french"), ("Dutch village", "windmill"),
    ("Pirate haven", "cottage_pirate"), ("Village", "hut_market"), ("Mission", "chapel_french"),
]


def landmarks(files, whole, deep, harbours, banks):
    pools = files["location_names_enu.txt"].decode("utf-16").splitlines()
    names = [row.split(",")[0].strip() for row in pools if row and not row.startswith("#")]
    assert len(names) == 20 * len(VILLAGES)
    marks = [(title, model, "Landmark") for title, model in CLUES]
    for i in range(20):
        for group, (category, model) in enumerate(VILLAGES):
            marks.append((names[20 * group + i], model, category))
    # The two expedition sites have their own profiles at sea, distinct from the
    # deserted cabin and the stone head. Neither starts a quest from the chart.
    marks.extend([("Boarded Shack", "boarded_shack", "Landmark"), ("Painted Rock", "painted_rock", "Landmark")])

    # Sample on the inside of the beach. Reject inland lakes, the far side of the
    # isthmus, the artificial edge of the chart and sites without a clear approach.
    choices = []
    for part in whole.buffer(-32).geoms:
        shore = part.exterior
        for d in range(0, int(shore.length), 54):
            p = shore.interpolate(d)
            if not WEST + 110 < p.x < EAST - 110 or not NORTH + 110 < p.y < SOUTH - 110:
                continue
            if p.distance(deep) < 93:
                choices.append((round(p.x, 1), round(p.y, 1)))
    spots = np.array(sorted(choices))
    distance = np.full(len(spots), np.inf)

    def reserve(x, z):
        np.minimum(distance, np.hypot(spots[:, 0] - x, spots[:, 1] - z), out=distance)

    for h in harbours.values():
        reserve(h["townX"], h["townZ"])
        if "inland" in h:
            reserve(**h["inland"])
    for title, model, category in marks:
        # Spread even the rare shapes over the whole chart, keeping villages
        # apart from the quay and from the next settlement.
        ix = distance.argmax()
        assert distance[ix] > 200
        x, z = spots[ix]
        yield dict(name=title, model=model, kind=category, x=x, z=z)
        reserve(x, z)
    for i, b in enumerate(banks):
        spot = Point(b["x"], b["z"])
        assert whole.distance(spot) >= 28 and b["radius"] >= 22, b["name"]
        if i % 3 == 0 and b["name"] != "Shark Reef":
            model, category = "wreck_" + str(1 + (i // 3) % 3), "Shipwreck"
        else:
            model, category = "reef", "Reef"
        yield dict(name=b["name"], model=model, kind=category, x=b["x"], z=b["z"])


def main():
    folder = Path(sys.argv[1])
    files = read_assets(folder)
    parts, peaks = terrain(files)
    raw = [p for polygons in parts.values() for p in polygons]
    # Keep even the smallest cays visible on the eight-metre mesh. Join overlapping tiles,
    # and retain the channel to Lake Maracaibo.
    lands = [p.simplify(2) for p in raw]
    lands.append(Point(place(*EXTRA["bonaire"][1:])).buffer(43))
    # The last mainland tile ends just north of the chart border. Carry the cut edge
    # of South America to the frame so no pilot can round it into the Pacific.
    lands.append(box(-590, 6160, 8780, SOUTH + 160))
    merged = unary_union(lands).buffer(12).buffer(-7).simplify(2.1)
    coasts = sorted(merged.geoms, key=lambda p: -p.area)
    whole = unary_union([Polygon(p.exterior) for p in coasts])
    # A cay smaller than a grid cell can disappear between four soundings.
    # Keep a dry sample within half a diagonal of every source outline's interior.
    centres = [p.representative_point() for p in raw]
    samples = [Point(8 * round(p.x / 8), 8 * round(p.y / 8)) for p in centres]
    dry = whole.buffer(-2)
    whole = unary_union([whole, *(p.buffer(9) for p, q in zip(centres, samples) if not dry.contains(q))])
    coasts = sorted(whole.geoms, key=lambda p: -p.area)
    dry = whole.buffer(-1.9)
    assert all(dry.contains(q) for q in samples)
    for key, polygons in parts.items():
        assert all(whole.covers(poly) for poly in polygons), key

    harbours = {}
    ocean = box(WEST, NORTH, EAST, SOUTH).difference(whole.buffer(49))
    deep = max(ocean.geoms, key=lambda p: p.area)
    for key, name, original, u, v in towns(folder, files):
        target = Point(place(*LANDINGS.get(key, (u, v))))
        # Find the nearest deep-water berth with enough room for a turn. Cast back to dry land.
        best = math.inf
        for dist in range(0, 800, 10):
            if dist > best + 85:
                break
            for angle in range(0, 360, 8):
                spot = Point(target.x + dist * math.sin(math.radians(angle)), target.y - dist * math.cos(math.radians(angle)))
                if not deep.contains(spot):
                    continue
                shore = nearest_points(whole.boundary, spot)[0]
                if not 50 <= shore.distance(spot) <= 71:
                    continue
                away = math.atan2(spot.x - shore.x, shore.y - spot.y)
                at = Point(shore.x + ANCHORAGE * math.sin(away), shore.y - ANCHORAGE * math.cos(away))
                if not deep.contains(at) or any(math.dist((at.x, at.y), (h["x"], h["z"])) < 162 or
                        math.dist((shore.x, shore.y), (h["townX"], h["townZ"])) < 121 for h in harbours.values()):
                    continue
                score = target.distance(shore) + .1 * target.distance(at) + .4 * (ANCHORAGE - whole.distance(at))
                if score < best:
                    best = score
                    data = dict(name=name, x=round(at.x, 1), z=round(at.y, 1), townX=round(shore.x, 1), townZ=round(shore.y, 1),
                                seaward=round(math.degrees(away) % 360, 1))
        assert math.isfinite(best), key
        if original:
            data["chartName"] = original
        if key in LANDINGS:
            data["inland"] = dict(zip(("x", "z"), place(u, v)))
        harbours[key] = data
        print(key, round(best), round(data['townX']/12+1070), round(550-data['townZ']/12))

    banks = []
    for name, u, v, radius in BANKS:
        x, z = place(u, v)
        radius = min(radius, int(min(math.dist((x, z), (h["x"], h["z"])) for h in harbours.values()) - 22))
        banks.append(dict(name=name, x=x, z=z, radius=radius))
    marks = list(landmarks(files, whole, deep, harbours, banks))
    out = {
        "west": WEST, "east": EAST, "north": NORTH, "south": SOUTH, "shoal": 34,
        "coasts": [[round(v, 1) for c in list(p.exterior.coords)[:-1] for v in c] for p in coasts],
        "banks": banks, "peaks": peaks, "landmarks": marks,
        "regions": {k: len(v) for k, v in parts.items()},
        "harbours": harbours,
        "waypoints": {
            "mosquito": {"x": -2600, "z": 4600}, "darien": {"x": -600, "z": 4820},
            "floridaStraits": {"x": -1900, "z": -4800}, "cubaNorth": {"x": -1000, "z": -2150},
            "antilles": {"x": 4300, "z": 2360}, "windward": {"x": 3300, "z": -1750},
        },
        "passages": {key: dict(zip(("name", "x", "z"), at)) for key, at in PASSAGES.items()},
    }
    path = Path(__file__).parents[2] / "game/data/map.json"
    lines = json.dumps(out, ensure_ascii=False)
    for key in out:
        lines = lines.replace(f'"{key}": ', f'\n  "{key}": ', 1)
    path.write_text(lines.replace("], [", "],\n    [").replace("}, {", "},\n    {").replace(', \n', ',\n')[:-1] + "\n}\n")
    print(path, len(parts), "fields,", len(raw), "outlines,", len(coasts), "coasts,", len(harbours), "towns,", len(marks), "marks")


main()
