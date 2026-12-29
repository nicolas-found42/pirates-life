#!/usr/bin/env python3
"""Author and render FigCraft interface mock-ups (1440 × 900).

Requires Storytold's figcraft-cli (https://github.com/storytold/figcraft):

    python3 tools/ui/mockups.py

Writes editable .figcraft files to docs/design/ui/sources/ and 1× JPEG renders
to docs/design/ui/mockups/.
"""
from __future__ import annotations

import json
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "game" / "art"
UI = ART / "ui"
SCENES = ART / "scenes"
SOURCES = ROOT / "docs" / "design" / "ui" / "sources"
MOCKUPS = ROOT / "docs" / "design" / "ui" / "mockups"

INK = "#23170F"
SOFT = "#554030"
FADED = "#68533E"
RED = "#9E2E1D"
GOLD = "#A67827"
SEA = "#225D63"
GREEN = "#3A6442"
PAPER = "#F4EAD5"
PAPER_LIGHT = "#FAF3E4"


def find_cli() -> str:
    found = shutil.which("figcraft-cli")
    if found:
        return found
    alt = Path("/tmp/storytold-cli/figcraft-cli")
    if alt.exists():
        return str(alt)
    raise SystemExit("figcraft-cli not found on PATH")


def run_figcraft(cli: str, steps: list[dict], out_fig: Path, out_jpg: Path) -> None:
    out_fig.parent.mkdir(parents=True, exist_ok=True)
    out_jpg.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump(steps, tf, indent=1)
        script = Path(tf.name)
    try:
        subprocess.run(
            [cli, "run", str(script), "--out", str(out_fig)],
            check=True,
            stdout=subprocess.DEVNULL,
        )
        subprocess.run(
            [cli, "export", "--out", str(out_jpg), "--format", "jpg", "--scale", "1", str(out_fig)],
            check=True,
            stdout=subprocess.DEVNULL,
        )
        print(f"wrote {out_fig.relative_to(ROOT)} and {out_jpg.relative_to(ROOT)}")
    finally:
        script.unlink(missing_ok=True)


def add_img(steps: list[dict], path: Path, x: float, y: float, w: float, h: float, name: str, mode: str = "fit", opacity: float = 1.0) -> None:
    steps.append({
        "command": "image.place",
        "params": {
            "path": str(path),
            "x": x, "y": y, "width": w, "height": h,
            "name": name, "mode": mode,
        },
    })
    if opacity < 1.0:
        steps.append({"command": "node.set", "params": {"opacity": opacity}})


def add_text(
    steps: list[dict],
    text: str,
    x: float,
    y: float,
    w: float,
    size: float,
    family: str,
    color: str,
    *,
    weight: int = 400,
    style: str = "Regular",
    align: str = "left",
    tracking: float = 0.0,
    name: str | None = None,
) -> None:
    props: dict = {
        "fontFamily": family,
        "fontStyle": style,
        "fontWeight": weight,
        "fontSize": size,
        "fill": color,
        "textAlign": align,
        "textAutoResize": "height",
    }
    if tracking:
        props["letterSpacing"] = tracking
    steps.append({
        "command": "text.create",
        "params": {
            "text": text,
            "x": x, "y": y, "width": w,
            "name": name or text.splitlines()[0][:28],
            "props": props,
        },
    })


def add_rect(
    steps: list[dict],
    x: float,
    y: float,
    w: float,
    h: float,
    fill: str | None,
    name: str,
    *,
    stroke: str | None = None,
    stroke_weight: float = 1.0,
    opacity: float = 1.0,
) -> None:
    props: dict = {"fill": fill if fill else "none", "opacity": opacity}
    if stroke:
        props["stroke"] = stroke
        props["strokeWeight"] = stroke_weight
    steps.append({
        "command": "shape.rectangle",
        "params": {"x": x, "y": y, "width": w, "height": h, "name": name, "props": props},
    })


def build_title(cli: str) -> None:
    steps: list[dict] = [
        {"command": "frame.create", "params": {"name": "Title — The Hydrographer's Ledger", "x": 0, "y": 0, "width": 1440, "height": 900, "props": {"fill": "#221810", "clip": True}}},
    ]
    add_img(steps, SCENES / "title.jpg", 0, 0, 1440, 900, "Title Painting", mode="fill")
    add_img(steps, UI / "vignette.png", 0, 0, 1440, 900, "Edge Vignette", mode="fill", opacity=0.72)

    # Folio sheet on the left
    px, py, pw, ph = 54, 48, 524, 804
    add_img(steps, UI / "panel.png", px, py, pw, ph, "Laid Cotton Folio", mode="fill")
    add_img(steps, UI / "watermark.png", px + 112, py + 240, 300, 300, "Dutch Mill Watermark", opacity=0.07)
    add_img(steps, UI / "corner_ledger.png", px + 14, py + 14, 46, 46, "Brass Clasp TL")
    add_img(steps, UI / "crest.png", px + (pw - 246) / 2, py + 32, 246, 152, "Royal Hydrographer Crest")
    add_text(steps, "On the Account", px + 44, py + 190, pw - 88, 56, "IM Fell English", INK, align="center")
    add_text(steps, "The Caribbean · 1690 to 1722", px + 44, py + 258, pw - 88, 20, "EB Garamond", SOFT, style="Italic", align="center")
    add_img(steps, UI / "divider.png", px + 56, py + 292, pw - 112, 30, "Illuminated Fleuron Divider")

    items = ["New career", "Try a ship", "Pirate-o-pedia", "Options", "Stage 0 prototypes", "Retirement roll", "Quit"]
    y = py + 332
    for i, label in enumerate(items):
        if i == 0:
            add_img(steps, UI / "brush_focus.png", px + 44, y - 4, pw - 88, 46, "Focus Watercolor Wash", mode="fill", opacity=0.94)
            add_img(steps, UI / "ribbon_mark.png", px + 48, y + 4, 10, 30, "AniCraft Gold-Stitched Ribbon")
            add_img(steps, UI / "icons" / "manicule.png", px + 62, y + 9, 20, 20, "Printer Manicule")
            add_rect(steps, px + 84, y + 38, pw - 132, 1.5, INK, "Focus Rule", opacity=0.42)
            add_text(steps, label, px + 88, y + 5, pw - 144, 24, "EB Garamond", INK, weight=600, style="SemiBold")
        else:
            add_rect(steps, px + 84, y + 38, pw - 132, 1.0, INK, f"Rule {label}", opacity=0.16)
            add_text(steps, label, px + 88, y + 5, pw - 144, 24, "EB Garamond", INK, weight=500, style="Medium")
        y += 48

    add_text(steps, "Arrows or mouse to choose   ·   Enter to confirm", px + 44, py + ph - 74, pw - 88, 15, "EB Garamond", FADED, style="Italic", align="center")
    add_text(steps, "VERSION 0.1.0", px + 44, py + ph - 48, pw - 88, 12, "IM Fell English SC", FADED, align="center", tracking=1.4)
    add_img(steps, UI / "seal.png", px + pw - 118, py + ph - 122, 104, 104, "Venetian Wax Seal")

    run_figcraft(cli, steps, SOURCES / "title.figcraft", MOCKUPS / "title.jpg")


def build_port(cli: str) -> None:
    steps: list[dict] = [
        {"command": "frame.create", "params": {"name": "Port — Tortuga Ledger", "x": 0, "y": 0, "width": 1440, "height": 900, "props": {"fill": "#221810", "clip": True}}},
    ]
    add_img(steps, SCENES / "port_pirate.jpg", 0, 0, 1440, 900, "Tortuga Backdrop", mode="fill")
    add_img(steps, UI / "vignette.png", 0, 0, 1440, 900, "Edge Vignette", mode="fill", opacity=0.55)

    px, py, pw, ph = 640, 32, 768, 836
    add_img(steps, UI / "panel.png", px, py, pw, ph, "Ledger Folio", mode="fill")
    add_img(steps, UI / "watermark.png", px + 210, py + 240, 360, 360, "Dutch Mill Watermark", opacity=0.06)
    add_img(steps, UI / "corner_ledger.png", px + 14, py + 14, 46, 46, "Brass Clasp TL")
    add_text(steps, "ON THE ACCOUNT", px + 48, py + 24, 300, 14, "IM Fell English SC", RED, tracking=1.2)
    add_text(steps, "TORTUGA · 1 MARCH 1690", px + pw - 348, py + 24, 300, 14, "IM Fell English SC", SOFT, align="right", tracking=0.8)
    add_rect(steps, px + 48, py + 48, pw - 96, 1.0, INK, "Header Rule", opacity=0.22)

    add_text(steps, "Tortuga", px + 48, py + 62, pw - 96, 46, "IM Fell English", INK)
    add_text(steps, "A pirate haven. French in name only. Nobody here asks where anything came from.", px + 48, py + 124, pw - 96, 18, "EB Garamond", SOFT, style="Italic")
    add_img(steps, UI / "divider.png", px + 110, py + 158, pw - 220, 32, "Illuminated Fleuron Divider")

    add_text(steps, "1 March 1690.   Chest 0, your own 700 pesos.", px + 48, py + 200, pw - 96, 18, "EB Garamond", INK)
    add_text(steps, "40 men.   Hold 10 of 45 tons.   Food for 10 months.", px + 48, py + 230, pw - 96, 18, "EB Garamond", INK)

    add_img(steps, UI / "icons" / "sec_ashore.png", px + 48, py + 271, 18, 18, "Ashore Emblem")
    add_text(steps, "ASHORE", px + 72, py + 272, 220, 15, "IM Fell English SC", RED, tracking=1.2)
    add_rect(steps, px + 162, py + 281, pw - 210, 1.0, RED, "Section Rule", opacity=0.32)

    entries = [
        ("The merchant", "Buy and sell cargo, provisions and cannon", True, True),
        ("The Turned Turtle", "Crew and officers looking for a ship", False, False),
        ("The shipwright", "Repairs, fittings and prizes", False, False),
        ("Mother Gautier", "Go-between", False, False),
    ]
    y = py + 306
    for title, desc, focused, badge in entries:
        if focused:
            add_img(steps, UI / "brush_focus.png", px + 44, y - 4, pw - 88, 66, "Focused Entry Wash", mode="fill", opacity=0.94)
            add_img(steps, UI / "ribbon_mark.png", px + 48, y + 6, 10, 42, "Focused Ribbon")
            add_img(steps, UI / "icons" / "manicule.png", px + 62, y + 10, 20, 20, "Manicule")
            add_rect(steps, px + 84, y + 60, pw - 130, 1.5, INK, "Focused Rule", opacity=0.4)
        else:
            add_rect(steps, px + 84, y + 60, pw - 130, 1.0, INK, f"Rule {title}", opacity=0.14)
        add_text(steps, title, px + 88, y + 4, 420, 22, "EB Garamond", INK, weight=600, style="SemiBold")
        add_text(steps, desc, px + 88, y + 32, 520, 16, "EB Garamond", SOFT, style="Italic")
        if badge:
            add_img(steps, UI / "icons" / "star.png", px + pw - 170, y + 10, 16, 16, "Work Emblem")
            add_text(steps, "work for you", px + pw - 148, y + 8, 104, 16, "EB Garamond", RED, style="Italic")
        y += 74

    add_img(steps, UI / "icons" / "sec_ship.png", px + 48, y + 7, 18, 18, "Ship Emblem")
    add_text(steps, "SHIP & CREW", px + 72, y + 8, 220, 15, "IM Fell English SC", RED, tracking=1.2)
    add_rect(steps, px + 194, y + 17, pw - 242, 1.0, RED, "Section Rule 2", opacity=0.32)
    add_text(steps, "Divide the plunder", px + 88, y + 40, 420, 22, "EB Garamond", INK, weight=600, style="SemiBold")
    add_text(steps, "Pay the crew and start afresh", px + 88, y + 68, 420, 16, "EB Garamond", SOFT, style="Italic")

    # Pinned crimson Morocco leather gilded footer CTA
    by = py + ph - 82
    add_img(steps, UI / "btn_primary_strip.png", px + 40, by, pw - 80, 52, "Make Sail Morocco Leather Strip", mode="fill")
    add_img(steps, UI / "icons" / "sec_ship.png", px + 62, by + 15, 22, 22, "Helm Icon")
    add_text(steps, "Make sail", px + 92, by + 11, 240, 24, "EB Garamond", PAPER_LIGHT, weight=600, style="SemiBold")
    add_text(steps, "Put to sea  →", px + pw - 248, by + 15, 180, 17, "EB Garamond", PAPER_LIGHT, style="Italic", align="right")

    run_figcraft(cli, steps, SOURCES / "port.figcraft", MOCKUPS / "port.jpg")


def build_sea_hud(cli: str) -> None:
    """Instrument specification sheet showing the brass binnacle, voyage slip, gunnery bar & gauges."""
    steps: list[dict] = [
        {"command": "frame.create", "params": {"name": "Sea HUD — Brass Binnacle & Instrument Slips", "x": 0, "y": 0, "width": 1440, "height": 900, "props": {"fill": "#1F5568", "clip": True}}},
    ]
    # Sea background from final capture so instrument proportions read in real context
    sea_bg = ROOT / "docs" / "design" / "ui" / "screens" / "sea.jpg"
    if sea_bg.exists():
        add_img(steps, sea_bg, 0, 0, 1440, 900, "Caribbean Sea Reference", mode="fill", opacity=0.35)

    # Center specification sheet presenting isolated Storytold instruments
    add_img(steps, UI / "panel.png", 120, 72, 1200, 756, "Instrument Sheet", mode="fill")
    add_text(steps, "ON THE ACCOUNT  ·  SEA HUD INSTRUMENTS", 168, 102, 700, 14, "IM Fell English SC", RED, tracking=1.4)
    add_text(steps, "The Brass Binnacle & Hydrographer's Slips", 168, 128, 920, 44, "IM Fell English", INK)
    add_rect(steps, 168, 188, 1104, 1.0, INK, "Header Rule", opacity=0.25)

    # Left: Brass binnacle breakdown (rotating Blaeu card + 72-knurl bezel + optical glass)
    add_img(steps, UI / "compass_card.png", 232, 260, 168, 168, "Rotating Blaeu Compass Card")
    add_img(steps, UI / "binnacle_glass.png", 196, 224, 240, 240, "EffectCraft Domed Watch Glass")
    add_img(steps, UI / "binnacle_bezel.png", 196, 224, 240, 240, "CADCraft + MaterialCraft + PhotoCraft Bezel")
    add_text(steps, "NAVIGATOR'S BINNACLE", 196, 482, 260, 14, "IM Fell English SC", RED, tracking=1.1)
    add_text(steps, "CADCraft 72-knurl 4-lug bezel\nMaterialCraft antique brass PBR\nPhotoCraft bevels & slotted screws\nEffectCraft convex watch glass", 196, 508, 280, 16, "EB Garamond", SOFT)

    # Middle: Compass rose + 18 woodcut icons specimen
    add_img(steps, UI / "compass_rose.png", 522, 224, 214, 214, "VectorCraft 32-Point Blaeu Rose")
    add_text(steps, "WOODCUT MARITIME MARKS", 522, 456, 280, 14, "IM Fell English SC", RED, tracking=1.1)
    icon_names = [
        "hull", "sails", "guns", "hands", "shot_round", "shot_chain",
        "shot_grape", "star", "battle", "port", "nation", "trade",
        "skull", "note", "manicule", "sec_ashore", "sec_ship", "sec_charts",
    ]
    for i, name in enumerate(icon_names):
        ix = 522 + (i % 6) * 44
        iy = 486 + (i // 6) * 42
        add_img(steps, UI / "icons" / f"{name}.png", ix, iy, 28, 28, f"Icon {name}")

    # Right: Portrait medallion, wax seal, brass hardware & leather banners
    add_img(steps, ART / "portraits" / "career_man_0.png", 884, 240, 92, 92, "Captain Portrait")
    add_img(steps, UI / "portrait_frame.png", 870, 224, 120, 124, "Rope-Twist Bookplate Frame")
    add_img(steps, UI / "seal.png", 1020, 226, 122, 122, "Venetian Wax Seal")
    add_img(steps, UI / "corner_ledger.png", 1166, 232, 64, 64, "Brass Folio Clasp")
    add_img(steps, UI / "corner_slip.png", 1172, 304, 42, 42, "Brass HUD Bracket")
    add_img(steps, UI / "dispatch_finial.png", 1220, 288, 28, 56, "Brass Dispatch Finial")
    add_text(steps, "BOOKPLATE, HARDWARE & RUBRICATION", 870, 368, 370, 14, "IM Fell English SC", RED, tracking=1.1)
    add_img(steps, UI / "brush_focus.png", 870, 398, 360, 46, "PhotoCraft Watercolor Focus Wash", mode="fill")
    add_img(steps, UI / "ribbon_mark.png", 876, 404, 10, 34, "AniCraft Gold-Stitched Ribbon")
    add_img(steps, UI / "icons" / "manicule.png", 890, 410, 20, 20, "Printer Manicule")
    add_text(steps, "Focused ledger entry", 916, 408, 280, 20, "EB Garamond", INK, weight=600, style="SemiBold")
    add_img(steps, UI / "btn_primary_strip.png", 870, 462, 360, 46, "PhotoCraft Morocco Leather Banner", mode="fill")
    add_img(steps, UI / "icons" / "sec_ship.png", 888, 474, 20, 20, "Ship Wheel Emblem")
    add_text(steps, "Make sail", 916, 472, 160, 20, "EB Garamond", PAPER_LIGHT, weight=600, style="SemiBold")
    add_text(steps, "Put to sea →", 1080, 475, 124, 15, "EB Garamond", PAPER_LIGHT, style="Italic", align="right")

    # Engraved gauge specimen bar at bottom
    add_text(steps, "ENGRAVED TALLY GAUGES & LAID RAG STOCK", 196, 650, 500, 14, "IM Fell English SC", RED, tracking=1.1)
    add_rect(steps, 196, 682, 320, 14, "#E9DCB8", "Gauge Trough", stroke=INK, stroke_weight=1.2)
    add_rect(steps, 197, 683, 240, 12, GREEN, "Gauge Fill 75%")
    add_rect(steps, 560, 682, 320, 14, "#E9DCB8", "Crew Trough", stroke=INK, stroke_weight=1.2)
    add_rect(steps, 561, 683, 168, 12, GOLD, "Crew Fill 52%")
    add_rect(steps, 924, 682, 306, 14, "#E9DCB8", "Reload Trough", stroke=INK, stroke_weight=1.2)
    add_rect(steps, 925, 683, 98, 12, RED, "Reload Fill 32%")

    add_text(steps, "No AI image generation · 100% authored in Storytold Craft suite (MaterialCraft, LightCraft, CADCraft, VectorCraft, PhotoCraft, EffectCraft, AniCraft, FigCraft, DesignCraft)", 168, 766, 1104, 15, "EB Garamond", FADED, style="Italic", align="center")

    run_figcraft(cli, steps, SOURCES / "sea_hud.figcraft", MOCKUPS / "sea_hud.jpg")


def main() -> None:
    cli = find_cli()
    build_title(cli)
    build_port(cli)
    build_sea_hud(cli)


if __name__ == "__main__":
    main()
