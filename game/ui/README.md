# Interface fonts

These fonts are read straight from disk by `Ui.cs` with `FontFile.LoadDynamicFont`, so the
folder is hidden from Godot's importer with `.gdignore` (like `game/art`). Keep the `.ttf`
files loose when the game is exported; export presets must include `*.ttf` from this folder.

| File | Use | Source | Licence |
|---|---|---|---|
| `IMFeENrm28P.ttf` | Titles, page headings | [IM Fell English](https://github.com/google/fonts/tree/main/ofl/imfellenglish) | OFL 1.1 (`IMFeENrm28P.OFL.txt`) |
| `IMFeENit28P.ttf` | Italic page headings | IM Fell English Italic | OFL 1.1 |
| `IMFeENsc28P.ttf` | Running heads, sections, small labels | IM Fell English SC | OFL 1.1 |
| `EBGaramond-Regular.ttf`, `-Medium.ttf`, `-SemiBold.ttf`, `-Bold.ttf` | Reading text, buttons, figures | [EB Garamond](https://github.com/google/fonts/tree/main/ofl/ebgaramond), static instances cut with fontTools | OFL 1.1 (`EBGaramond.OFL.txt`) |
| `EBGaramond-Italic.ttf`, `EBGaramond-MediumItalic.ttf` | Button descriptions, captions, hints | EB Garamond Italic | OFL 1.1 |
| `NotoSansSymbols2-Regular.ttf` | Fallback for stars, circles and other markers the old faces lack | [storytold/craft-fonts](https://github.com/storytold/craft-fonts), `fonts/noto-sans-symbols-2` | OFL 1.1 (`NotoSansSymbols2.OFL.txt`) |

`Ui` wires the fallbacks at load: Garamond falls back to Noto Sans Symbols 2 for marks such as
`★` and `☠`; IM Fell falls back to Garamond (then symbols) for arrows and other characters it
never carried.

The art pipeline in `tools/blender` still uses no outside fonts; the interface is the only
place these faces are used.
