# Interface: the hydrographer’s ledger & brass binnacle

The game’s painted scenes and wooden vessels are hand-crafted. The interface belongs to the same
captain’s cabin: archival laid cotton rag paper, iron-gall ink, Venetian sealing wax, copperplate
engravings and a turned antique-brass binnacle. This folder holds the art direction, editable
Storytold source files and live captures.

- **Field guide (PDF):** [field-guide.pdf](field-guide.pdf) — palette, typography, craft specimens and live screens
- **Mock-ups:** [mockups/title.jpg](mockups/title.jpg), [mockups/port.jpg](mockups/port.jpg), [mockups/sea_hud.jpg](mockups/sea_hud.jpg)
- **Game captures:** [screens/](screens/)
- **Before refresh:** [before/](before/)
- **Editable sources:** [sources/](sources/)

## Direction

**The ledger, not the dashboard.** Every sheet and HUD slip is a piece of laid cotton rag paper
drawn in screen space (`game/shaders/paper.gdshader`, `PaperPanel.cs`), completely eliminating
nine-patch tiling seams. Surfaces differentiate by paper stock rather than floating card chrome:

- **Four archival stocks:** `Ledger` (full-height modal folios with double inner borders and
  deckle waves), `Slip` (compact sea HUD instruments), `Dispatch` (sleek horizontal news and
  prompt banners) and `Slate` (dark maritime accent panels).
- **Unstretched brushwork & one dry-brush ribbon:** Focused and hovered rows crop 1:1 from wide
  1024 px PhotoCraft watercolour strips (`brush_focus.png`, `brush_hover.png`) with an AniCraft
  dry-brush vermilion ribbon (`ribbon_mark.png`) in the left margin.
- **Bespoke maritime instruments:** The wind dial mounts a CADCraft-drafted, MaterialCraft-textured,
  PhotoCraft-bevelled brass binnacle (`binnacle_bezel.png`) topped by an EffectCraft domed watch
  glass (`binnacle_glass.png`) over an ivory Blaeu compass card. Condition bars use hand-ruled
  copperplate `EngravedGauge` meters; Options sliders use gold-inlaid `NotchMeter` diamond pips.
- **Copperplate marks & bookplate portraits:** 17 bespoke VectorCraft maritime icons
  (`game/art/ui/icons/*.png`) replace raw Unicode fallback symbols across HUD readouts, log lines,
  gunnery selectors and port work badges. Character portraits sit inside a bevelled copperplate
  medallion (`portrait_frame.png`).
- **One crimson action:** Primary commitments (`Make sail`, `Set sail`) use an unstretched
  PhotoCraft crimson oil-bristle strip (`btn_primary_strip.png`) pinned outside scrolling content.

### Palette

| Swatch | Hex | Where |
|---|---|---|
| Laid paper | `#f4ead5` | Archival ledger and slip ground |
| Paper light | `#faf3e4` | Primary button lettering, highlights |
| Iron-gall ink | `#23170f` | Headings, rules and primary text |
| Soft ink | `#554030` | Secondary prose and descriptions |
| Faded ink | `#68533e` | Captions, hints and ticks (≥ 4.5:1 on paper) |
| Venetian wax | `#9e2e1d` | Focus ribbon, warnings, primary CTA, rubrication |
| Chart teal | `#225d63` | Speed polar envelope, chart sea marks |
| Verdigris | `#3a6442` | Healthy condition gauges, ready broadsides |
| Antique brass | `#a67827` | Binnacle highlights, course markers, notch pips |

### Type

| Face | Use |
|---|---|
| IM Fell English | Page headings, title page, ship names and 3D cartographic harbour lettering |
| IM Fell English SC | Running heads, section headings, HUD card headers and tally labels |
| EB Garamond Medium / SemiBold | Reading text, choice entries and figures |
| EB Garamond Italic | Descriptions, subtitles, hints and rubricated work badges |
| Noto Sans Symbols 2 (from `craft-fonts`) | Fallback for residual cartographic marks |

All faces are OFL 1.1; files and licences live in `game/ui/fonts/`.

## What changed in the game

- `game/shaders/paper.gdshader` & `game/scripts/ui/PaperPanel.cs` — pixel-space seamless tiling
  of laid cotton rag paper with procedural deckle edges, edge warmth and drop shadow across four
  paper stocks (`Ledger`, `Slip`, `Dispatch`, `Slate`).
- `game/scripts/ui/Ui.cs` — refined ink/paper palette, `Ui.Glyph()`, `Ui.PortraitMedallion()`,
  scroll fade overlays, calligraphic baseline-only inputs and stretch-safe StyleBox fallbacks.
- `game/scripts/ui/InkButton.cs` — 1:1 region-cropped PhotoCraft watercolour & crimson brush
  strips, transparent AniCraft vermilion ribbon, right-aligned rubricated work badges, book-index
  `SetTab(bool)` styling and compact control layout.
- `game/scripts/ui/EngravedGauge.cs` & `game/scripts/ui/NotchMeter.cs` — copperplate tally meters
  with quarter graduations and gold-inlaid diamond notch meters replacing flat progress bars and
  Unicode diamond strings.
- `game/scripts/ui/WindDial.cs` — brass binnacle bezel, domed watch glass, faint Blaeu compass
  star and collision-free storm/wind/horizon markers.
- `game/scripts/ui/ConditionPanel.cs` & `game/scripts/career/CareerHud.cs` — engraved condition,
  reload and suspicion gauges, bespoke VectorCraft icons for hull/sails/guns/crew/shot/log lines,
  horizontal gunnery selector and clean 150% text-scale layout.
- `game/scripts/ui/Sheets.cs`, `Main.cs`, `PortSheets.cs`, `NewCareerSheet.cs`, `MenuSheets.cs`,
  `FleetSheet.cs`, `PapersSheet.cs`, `EncyclopediaSheet.cs`, `CareerRollSheet.cs`, `ChartSheet.cs`,
  `EventSheets.cs` — compact sheet fitting, mitered folio corner clasps, bookplate portraits,
  book-index tabs, hairline separators and pinned primary CTAs.
- `game/scripts/sea/Town.cs`, `ShipView.cs`, `FortView.cs`, `Land.cs` — cartographic serif 3D
  sea labels using `IM Fell English` with warm sepia outlines.

## Tools used

No image was generated by AI. Every material, vector, brushstroke, glass reflection, mock-up and
document was engineered in software using Storytold’s Craft suite:

| Tool | Repository | What it made |
|---|---|---|
| **MaterialCraft** | [storytold/materialcraft](https://github.com/storytold/materialcraft) | `sources/materials/{laid_paper,antique_brass,sealing_wax,ink_slate}.{sbs,mcmat}`: procedural PBR graphs for laid cotton paper (horizontal laid wires + vertical chain lines), antique brushed brass, sealing wax and ink slate |
| **LightCraft** | [storytold/lightcraft](https://github.com/storytold/lightcraft) | Archival tone, clarity, highlights/shadows and organic film grain grading on all 4 material maps (`game/art/ui/laid_paper.png` and `sources/materials/*-graded.png`) |
| **CADCraft** | [storytold/cadcraft](https://github.com/storytold/cadcraft) | `sources/cad/binnacle_bezel.{dxf,svg}`: precision 360° compass binnacle ring, degree ticks, cardinal notches and rivet layout |
| **VectorCraft** | [storytold/vectorcraft](https://github.com/storytold/vectorcraft) | `sources/vectors/*.vectorcraft` and crisp 2× transparent PNGs: centered hourglass crest, Blaeu 16-point compass rose, calligraphic fleuron divider, mitered corner clasp, bookplate portrait medallion frame, wax seal die and 17 maritime icons (`game/art/ui/icons/`) |
| **PhotoCraft** | [storytold/photocraft](https://github.com/storytold/photocraft) | `sources/{seal,binnacle_bezel,brush_focus,brush_hover,btn_primary_strip,btn_primary_focus_strip}.pcraft`: wet-media watercolour washes, crimson oil-bristle banners, bevel-and-emboss Venetian wax seal and riveted antique-brass binnacle bezel |
| **EffectCraft** | [storytold/effectcraft](https://github.com/storytold/effectcraft) | `sources/binnacle_glass.ecproj` → `game/art/ui/binnacle_glass.png`: domed watch-glass specular sweep and Fresnel rim glaze |
| **AniCraft** | [storytold/anicraft](https://github.com/storytold/anicraft) | `sources/ribbon_mark.anicraft` → `game/art/ui/ribbon_mark.png`: dry-brush calligraphic vermilion margin ribbon |
| **FigCraft** | [storytold/figcraft](https://github.com/storytold/figcraft) | `sources/{title,port,sea_hud}.figcraft` and 1440 × 900 `mockups/*.jpg` |
| **DesignCraft** | [storytold/designcraft](https://github.com/storytold/designcraft) | `field-guide.designcraft` and `field-guide.pdf` |
| **craft-fonts** | [storytold/craft-fonts](https://github.com/storytold/craft-fonts) | Noto Sans Symbols 2 fallback font |

### Rebuilding

With the Storytold Craft CLIs on `PATH`:

```sh
python3 tools/ui/build.py
```

Or run individual stages in `tools/ui/`:

1. `python3 tools/ui/materials.py` — MaterialCraft + LightCraft seamless surface maps
2. `python3 tools/ui/binnacle_cad.py` — CADCraft 360° brass binnacle drafting
3. `python3 tools/ui/vectors.py` — VectorCraft ornaments, frames, seal die and 17 maritime icons
4. `python3 tools/ui/raster_craft.py` — PhotoCraft, EffectCraft and AniCraft raster assets
5. `python3 tools/ui/mockups.py` — FigCraft `.figcraft` sources and 1× JPEG mock-ups
6. `python3 tools/ui/field_guide.py /tmp/field-guide.json && designcraft-cli script /tmp/field-guide.json --save docs/design/ui/field-guide.designcraft --export docs/design/ui/field-guide.pdf`

## Verification

Captures use `tools/capture` (1440 × 900, Godot 4.8 Metal). Verified screens include title, new
career, options, retirement roll, Pirate-o-pedia, sea trials, port (Tortuga), merchant, tavern,
fleet, papers, prize, chart, sailing HUD, battle HUD and on-screen command keypad, including 150%
accessibility text scale on title, port, chart and sailing HUD.
