#!/usr/bin/env python3
"""Lay out the two-page interface field guide as a DesignCraft script.

Needs Storytold's designcraft-cli (https://github.com/storytold/designcraft):

    python3 tools/ui/field_guide.py /tmp/field-guide.json
    designcraft-cli script /tmp/field-guide.json \\
        --save docs/design/ui/field-guide.designcraft \\
        --export docs/design/ui/field-guide.pdf
"""
import json
import sys
from pathlib import Path

REPO = str(Path(__file__).resolve().parents[2])
steps: list[dict] = []


def add(cmd: str, params: dict) -> int:
    steps.append({"command": cmd, "params": params})
    return len(steps) - 1


def swatch(name: str, color: str) -> None:
    add("swatch.create", {"name": name, "color": color})


def rect(spread: int, x0: float, y0: float, x1: float, y1: float, fill: str | None = None, stroke: str | None = None, weight: float = 0.75) -> None:
    add("frame.create", {"spread": spread, "rect": [x0, y0, x1, y1], "content": "unassigned"})
    if fill:
        add("object.fill", {"swatch": fill})
    if stroke:
        add("object.stroke", {"swatch": stroke, "weight": weight})


def txt(
    spread: int,
    x: float,
    y: float,
    w: float,
    h: float,
    text: str,
    family: str,
    style: str,
    size: float,
    color: str,
    leading: float | None = None,
    align: str | None = None,
    tracking: float | None = None,
) -> None:
    idx = add("frame.create", {"spread": spread, "rect": [x, y, x + w, y + h], "content": "text", "text": text})
    nbytes = len(text.encode("utf-8"))
    add("text.select", {"story": f"${idx}.story", "anchor": 0, "focus": nbytes})
    attrs: dict = {"fontFamily": family, "fontStyle": style, "size": size, "fill": color}
    if leading is not None:
        attrs["leading"] = {"kind": "points", "value": leading}
    if tracking is not None:
        attrs["tracking"] = tracking
    add("type.char", {"attrs": attrs})
    if align:
        add("type.para", {"attrs": {"align": align}})


def img(spread: int, path: str, x: float, y: float, w: float) -> None:
    add("file.place", {"spread": spread, "path": path, "embed": True, "x": x, "y": y, "width": w})


add("file.new", {"width": 1190.55, "height": 841.89, "pages": 2, "facingPages": False, "units": "points"})
for n, c in [
    ("Paper", "#f4ead5"),
    ("Ink", "#23170f"),
    ("Vermilion", "#9e2e1d"),
    ("Sea", "#225d63"),
    ("Gold", "#a67827"),
    ("Green", "#3a6442"),
    ("Faded", "#68533e"),
    ("Soft", "#554030"),
]:
    swatch(n, c)

# ---------------- Page 0: Direction, Craft Specimens, Palette & Type ----------------
rect(0, 0, 0, 1190.55, 841.89, "Paper")
rect(0, 64, 44, 1126.55, 45.5, "Ink")
txt(0, 64, 56, 700, 22, "ON THE ACCOUNT   ·   INTERFACE FIELD GUIDE", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=70)
txt(0, 64, 84, 700, 68, "The hydrographer’s ledger", "IM Fell English", "Regular", 54, "Ink")
txt(
    0, 64, 162, 660, 108,
    "Every surface is laid cotton rag paper shaded in screen pixels—never stretched nine-patches or digital cards. "
    "The active row carries a PhotoCraft watercolour wash and AniCraft dry-brush vermilion ribbon; at sea, a CADCraft "
    "and MaterialCraft brass binnacle anchors the helm.",
    "EB Garamond", "Regular", 19, "Ink", leading=25,
)

# Cleanly separated top-right craft specimens (zero overlap!)
img(0, REPO + "/game/art/ui/crest.png", 760, 66, 152)
img(0, REPO + "/game/art/ui/binnacle_bezel.png", 928, 72, 108)
img(0, REPO + "/game/art/ui/seal.png", 1044, 84, 82)
txt(0, 760, 206, 152, 18, "VectorCraft crest", "EB Garamond", "Italic", 12, "Faded", align="center")
txt(0, 928, 206, 108, 18, "CAD + Brass binnacle", "EB Garamond", "Italic", 12, "Faded", align="center")
txt(0, 1044, 206, 82, 18, "Wax seal", "EB Garamond", "Italic", 12, "Faded", align="center")

rect(0, 64, 286, 1126.55, 287, "Ink")
txt(0, 64, 298, 300, 20, "PALETTE", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=80)
palette = [
    ("Laid Paper", "#f4ead5"),
    ("Iron-Gall Ink", "#23170f"),
    ("Venetian Wax", "#9e2e1d"),
    ("Chart Teal", "#225d63"),
    ("Antique Brass", "#a67827"),
    ("Verdigris", "#3a6442"),
]
for i, (name, hexv) in enumerate(palette):
    x = 64 + i * 178
    swatch_name = ["Paper", "Ink", "Vermilion", "Sea", "Gold", "Green"][i]
    rect(0, x, 326, x + 162, 386, swatch_name, "Ink" if i == 0 else None)
    txt(0, x, 394, 162, 20, name, "EB Garamond", "SemiBold", 15, "Ink")
    txt(0, x, 414, 162, 18, hexv.upper(), "EB Garamond", "Regular", 13, "Faded")

txt(0, 64, 456, 300, 20, "TYPOGRAPHY & PRINCIPLES", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=80)
txt(0, 64, 482, 530, 58, "On the Account", "IM Fell English", "Regular", 44, "Ink")
txt(0, 64, 542, 530, 22, "IM Fell English · page titles, ship names and 3D harbour lettering", "EB Garamond", "Italic", 15, "Faded")
txt(0, 64, 582, 530, 30, "ASHORE  ·  SHIP & CREW  ·  CHARTS & CHRONICLE", "IM Fell English SC", "Regular", 18, "Vermilion", tracking=20)
txt(0, 64, 612, 530, 22, "IM Fell English Small Capitals · running heads, sections and tally labels", "EB Garamond", "Italic", 15, "Faded")
img(0, REPO + "/game/art/ui/divider.png", 64, 666, 480)
txt(0, 64, 712, 530, 20, "Tapered copperplate fleuron divider drawn in VectorCraft", "EB Garamond", "Italic", 14, "Faded")

txt(0, 642, 482, 484, 28, "Buy and sell cargo, provisions and cannon.", "EB Garamond", "Regular", 21, "Ink")
txt(0, 642, 516, 484, 28, "Repairs, fittings and prizes.  Crew and officers looking for a ship.", "EB Garamond", "Italic", 19, "Soft")
txt(0, 642, 550, 484, 22, "EB Garamond · ledger entries, descriptions, readouts and figures", "EB Garamond", "Italic", 15, "Faded")
txt(
    0, 642, 594, 486, 145,
    "01   Seamless cotton rag stock. Screen-space tiling eliminates nine-patch seams.\n"
    "02   Unstretched brushwork. Wide watercolour strips crop 1:1 to every row width.\n"
    "03   Bespoke brass & copperplate. Hand-ruled gauges, notches, medallions and icons.",
    "EB Garamond", "Regular", 17.5, "Ink", leading=25,
)

rect(0, 64, 788, 1126.55, 789, "Ink")
txt(0, 64, 800, 520, 20, "ON THE ACCOUNT  ·  UI FIELD GUIDE", "IM Fell English SC", "Regular", 12, "Faded", tracking=60)
txt(0, 666, 800, 460.55, 22, "Set in IM Fell English and EB Garamond  ·  Storytold Craft Suite", "EB Garamond", "Italic", 14, "Faded", align="right")

# ---------------- Page 1: Live Game Captures & Storytold Pipeline ----------------
rect(1, 0, 0, 1190.55, 841.89, "Paper")
rect(1, 64, 44, 1126.55, 45.5, "Ink")
txt(1, 64, 56, 920, 22, "THE LEDGER IN USE", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=80)
txt(1, 64, 84, 850, 56, "Three pages from the game", "IM Fell English", "Regular", 42, "Ink")
txt(1, 64, 142, 960, 24, "Captured in Godot 4.8 (Metal) at 1440 × 900 directly from the Storytold Craft asset pipeline.", "EB Garamond", "Italic", 17.5, "Soft")

img(1, REPO + "/docs/design/ui/screens/title.jpg", 64, 182, 336)
img(1, REPO + "/docs/design/ui/screens/port.jpg", 428, 182, 336)
img(1, REPO + "/docs/design/ui/screens/battle.jpg", 792, 182, 336)
txt(1, 64, 398, 336, 22, "Title folio · crest, mitered clasps & wax seal", "EB Garamond", "Italic", 14.5, "Faded")
txt(1, 428, 398, 336, 22, "Port · Tortuga ledger & rubricated badges", "EB Garamond", "Italic", 14.5, "Faded")
txt(1, 792, 398, 336, 22, "Battle · brass binnacle, engraved gauges & gunnery", "EB Garamond", "Italic", 14.5, "Faded")

rect(1, 64, 430, 1126.55, 431, "Ink")
txt(1, 64, 444, 400, 20, "WHAT CHANGED", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=80)
txt(
    1, 64, 472, 534, 280,
    "•  Replaced 9-patch paper tiling with a pixel-space laid-rag shader (PaperPanel) featuring Willem Blaeu scale borders, paper-mill watermarks and PhotoCraft brass clasps.\n"
    "•  Painted 1024 px PhotoCraft watercolour washes and pebbled morocco-leather gilded banners paired with a gold-stitched AniCraft crimson ribbon and printer’s manicule.\n"
    "•  Engineered a 72-knurl 4-lug gimbaled brass binnacle combining CADCraft drafting, MaterialCraft brass, PhotoCraft bevels, EffectCraft glass and a rotating 32-pt Blaeu card.\n"
    "•  Replaced flat bars, diamond strings and Unicode fallbacks with brass-capped crosshatched EngravedGauges, 4-facet NotchMeters, rope-twist bookplate medallions and 22 woodcut icons.",
    "EB Garamond", "Regular", 16.0, "Ink", leading=22.5,
)

txt(1, 636, 444, 400, 20, "STORYTOLD CRAFT SUITE", "IM Fell English SC", "Regular", 14, "Vermilion", tracking=80)
txt(
    1, 636, 472, 492, 240,
    "MaterialCraft — laid paper, antique brass, wax, morocco leather & slate\n"
    "LightCraft — archival tone, clarity & film-grain grading on surface maps\n"
    "CADCraft — 72-knurl 4-lug gimbaled binnacle bezel drafting (.dxf/.svg)\n"
    "VectorCraft — royal crest, 32-pt Blaeu rose, watermark, frame & 22 icons\n"
    "PhotoCraft — wax seal, brass clasps & bezel, leather banners & washes\n"
    "EffectCraft — convex optical watch-glass specular & Fresnel glaze\n"
    "AniCraft — gold-stitched dry-brush vermilion focus ribbon (.anicraft)\n"
    "FigCraft — 1440 × 900 title, port & sea-HUD specification mock-ups\n"
    "DesignCraft — this field guide and its print-ready PDF (.designcraft)",
    "EB Garamond", "Regular", 15, "Ink", leading=23,
)
txt(1, 636, 706, 492, 44, "No image was generated by AI. Every mark, material and wash was engineered in software.", "EB Garamond", "Italic", 17, "Vermilion", leading=22)

rect(1, 64, 788, 1126.55, 789, "Ink")
txt(1, 64, 800, 520, 20, "ON THE ACCOUNT  ·  UI FIELD GUIDE", "IM Fell English SC", "Regular", 12, "Faded", tracking=60)
txt(1, 666, 800, 460.55, 22, "DesignCraft  ·  On the Account", "EB Garamond", "Italic", 14, "Faded", align="right")

out = Path(sys.argv[1] if len(sys.argv) > 1 else "/tmp/field-guide.json")
out.write_text(json.dumps(steps, indent=1))
print(f"wrote {out} ({len(steps)} commands)")
