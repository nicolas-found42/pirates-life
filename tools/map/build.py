# /// script
# requires-python = ">=3.11"
# dependencies = ["shapely==2.1.2"]
# ///
"""Builds game/data/map.json, the sea between Jamaica, Cuba and Hispaniola, from Natural Earth coastlines.

    uv run tools/map/build.py [folder holding the two downloaded files]

Natural Earth is in the public domain. The shapes are then changed to suit sailing: Tortuga is widened, Gonave
is narrowed so ships can pass either side of it, and the coasts are smoothed.
"""
import json
import math
import sys
import tempfile
import urllib.request
from pathlib import Path

from shapely import affinity
from shapely.geometry import LineString, Point, Polygon, box, shape
from shapely.ops import nearest_points, unary_union

SOURCE = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/"
FILES = ["ne_10m_land.geojson", "ne_10m_minor_islands.geojson"]
SCALE = 194  # metres of real sea to one in the game
LON, LAT = -75.0, 19.1  # the middle of the map
WEST, EAST, NORTH, SOUTH = -2050, 2050, -1300, 960
ANCHORAGE = 62  # metres from the shore to where ships lie

PORTS = {
    "portRoyal": ("Port Royal", -76.84, 17.93),
    "santiago": ("Santiago de Cuba", -75.87, 19.96),
    "baracoa": ("Baracoa", -74.49, 20.36),
    "petitGoave": ("Petit-Goâve", -72.87, 18.44),
    "portDePaix": ("Port-de-Paix", -73.0, 19.95),
    "tortuga": ("Tortuga", -72.70, 20.19),
}
# Shallows away from the shore: name, longitude, latitude, radius in game metres.
BANKS = [
    ("Gulf of Guacanayabo", -77.45, 20.42, 150), ("Portland Bight", -77.12, 17.66, 85), ("Morant Cays", -75.98, 17.42, 60),
    ("Pedro Shallows", -77.9, 17.45, 90), ("Rochelois Bank", -73.22, 18.63, 24), ("Cape Cruz Reef", -77.72, 19.72, 60),
    ("Navassa Shelf", -75.02, 18.41, 58), ("Formigas Bank", -75.75, 18.55, 75), ("Mole Reef", -73.55, 19.72, 42),
    ("Maisi Shallows", -74.02, 20.22, 40), ("Limonade Reef", -72.05, 19.93, 60), ("Hogsty Reef", -73.85, 21.35, 70),
]
# Hills, only for looks: longitude, latitude, radius and height in game metres.
PEAKS = [
    (-76.58, 18.05, 170, 150), (-77.4, 18.2, 260, 85), (-76.8, 20.02, 300, 135), (-75.6, 20.15, 220, 95), (-74.9, 20.35, 230, 95),
    (-74.05, 18.36, 220, 130), (-72.3, 18.36, 260, 150), (-73.1, 19.65, 240, 90), (-72.2, 19.3, 320, 110), (-72.72, 20.29, 90, 62),
    (-73.05, 18.85, 80, 48), (-71.5, 19.1, 380, 170), (-71.4, 18.3, 300, 110),
]
# Where ships come from and leave for places off the map: name, x and z in game metres.
PASSAGES = {
    "atlantic": ("The Atlantic", 1150, -1260), "yucatan": ("The Yucatan Channel", -2020, 150), "main": ("The Spanish Main", 350, 930),
}


def place(lon, lat):
    return (lon - LON) * math.cos(math.radians(LAT)) * 111320 / SCALE, -(lat - LAT) * 110650 / SCALE


def load(folder):
    window = box(-79.4, 16.9, -70.4, 22.0)
    for name in FILES:
        path = folder / name
        if not path.exists():
            print("downloading", name)
            urllib.request.urlretrieve(SOURCE + name, path)
        for feature in json.loads(path.read_text())["features"]:
            land = shape(feature["geometry"]).buffer(0).intersection(window)
            yield from (p for p in getattr(land, "geoms", [land]) if isinstance(p, Polygon) and not p.is_empty)


def holding(lands, lon, lat):
    spot = Point(place(lon, lat))
    return min(range(len(lands)), key=lambda i: lands[i].distance(spot))


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(tempfile.mkdtemp())
    lands = [Polygon([place(*c[:2]) for c in p.exterior.coords]) for p in load(folder)]

    i = holding(lands, -72.78, 20.04)
    lands[i] = affinity.translate(affinity.scale(lands[i], 1.4, 2.2), 25, -135)
    i = holding(lands, -73.05, 18.83)
    lands[i] = affinity.scale(lands[i], 0.8, 0.7)
    lands.append(Point(place(-75.02, 18.41)).buffer(26))
    lands.append(Point(place(-75.98, 17.42)).buffer(17))

    # Widen narrow necks of land and round off slivers, then drop specks.
    merged = unary_union(lands).buffer(7).buffer(-12).buffer(5)
    # Run past the edge of the sea, so land never ends in view.
    merged = merged.intersection(box(WEST - 700, NORTH - 700, EAST + 700, SOUTH + 700)).simplify(2.2)
    coasts = sorted((p for p in getattr(merged, "geoms", [merged]) if p.area > 600), key=lambda p: -p.area)

    whole = unary_union(coasts)
    harbours = {}
    for key, (name, lon, lat) in PORTS.items():
        shore = nearest_points(whole.boundary, Point(place(lon, lat)))[0]
        # Seaward is away from the middle of the land nearby.
        near = whole.intersection(shore.buffer(70))
        away = math.atan2(shore.x - near.centroid.x, -(shore.y - near.centroid.y))
        best = max((whole.boundary.distance(Point(shore.x + math.sin(a) * ANCHORAGE, shore.y - math.cos(a) * ANCHORAGE))
                    - abs(a - away) * 6 - (1000 if whole.contains(Point(shore.x + math.sin(a) * ANCHORAGE, shore.y - math.cos(a) * ANCHORAGE)) else 0), a)
                   for a in (away + math.radians(d) for d in range(-80, 81, 5)))[1]
        harbours[key] = {
            "name": name, "x": round(shore.x + math.sin(best) * ANCHORAGE, 1), "z": round(shore.y - math.cos(best) * ANCHORAGE, 1),
            "townX": round(shore.x, 1), "townZ": round(shore.y, 1), "seaward": round(math.degrees(best) % 360, 1),
        }

    def round_all(values):
        return [round(v, 1) for v in values]

    out = {
        "west": WEST, "east": EAST, "north": NORTH, "south": SOUTH, "shoal": 34,
        "coasts": [round_all(v for c in list(p.exterior.coords)[:-1] for v in c) for p in coasts],
        "banks": [dict(zip(("name", "x", "z", "radius"), (n, *round_all(place(lon, lat)), r))) for n, lon, lat, r in BANKS],
        "peaks": [dict(zip(("x", "z", "radius", "height"), (*round_all(place(lon, lat)), r, h))) for lon, lat, r, h in PEAKS],
        "harbours": harbours,
        "passages": {key: dict(zip(("name", "x", "z"), at)) for key, at in PASSAGES.items()},
    }
    path = Path(__file__).parents[2] / "game/data/map.json"
    lines = json.dumps(out, ensure_ascii=False)
    for key in out:
        lines = lines.replace(f'"{key}": ', f'\n  "{key}": ', 1)
    path.write_text(lines.replace("], [", "],\n    [").replace("}, {", "},\n    {").replace(', \n', ',\n')[:-1] + "\n}\n")
    print(path, path.stat().st_size, "bytes,", len(coasts), "coasts")


main()
