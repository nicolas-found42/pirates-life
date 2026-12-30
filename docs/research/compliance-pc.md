# PC reachability evidence

The optional original-game revalidation checks five research findings from audit build `86862d1`. It reads the audited local GOG 1.0.2.0 (30927) executable, mapped image, decompiler listing and English archive, using the hashes in [pc.json](../../compliance/reference/pc.json). It also decodes a recorded PC tavern visit. The results describe what the evidence establishes for that build. They sit outside the On the Account behavioral parity results.

## Results

| Finding | Evidence | Remaining test |
| --- | --- | --- |
| [WLD-050 · Silver Train](silver-train.md) | Both formatters read a saved city. The 64 reviewed calls to the journal appender include no `0x41` or `0xc1` argument. The tavern's annual fleet call at `0x4088f4` pushes `0x40`. | Trace fresh writes over a shipment cycle. Follow any new train report to a dated, independently moving target and attempt contact. |
| [SYT-027 · Five bonus book records](book-links.md) | All five illustrated articles opened through port links in a fresh English career, after relaunch and in a separate profile after retirement. The A–Z filter excludes the headings. Private revalidation checks the six source routes including Barque, the filter and the lookup instructions. | The English keyboard routes are established. Other editions and direct mouse selection of the period links remain untested. |
| [SYT-030 · Pirate-speech conversion](pirate-speech.md) | With the same Guadeloupe save, the English GOG menu, tavern question and selected journal rows changed on September 19. Wording followed the launch date across reloads. Private revalidation checks the local date and locale gate, formatter, 32 pairs of table initializers, three observed substitutions and four prefix sites. | Repeat outside effective locale IDs 6–11 with matching language resources. The US English trial used a process-local date and left the host clock unchanged. |
| SYT-031 · [Second-controller reconnect](second-controller.md) | The English GOG dispatcher skips removal and arrival, starts with one active record and supplies only ID 0 to the three WinMM calls. Independent virtual controllers delivered distinct inputs under Wine. Title, sailing and battle showed no join or reconnect through removal and return. Keyboard actions and a cold reload worked. The evidence supports a platform remnant in this release. | Repeat with physical WinMM devices on native Windows. Verify physical disconnect separately in Godot. Other releases need their own trials. |
| [SYT-048 · Gold discovery](gold-reports.md) | Both city formats consume type `0x0c`. No reviewed writer supplies `0x0c` or `0x8c`. A governor loss affected prosperity without a report. Immigration reached both the log and tavern across reload. No active gold row appeared in 52 distinct save states. | Trace a natural write. Compare the named market with a second town before and after the write, reading and reload. The gold trigger and payoff remain unresolved. |

The journal scan finds 64 direct calls in the GOG text section. Alongside the 20-byte argument windows and decompiled call scan, the Silver Train and gold checks read the type at each reviewed argument site, including both outcomes of the register calculation and the shared diplomacy call. The report groups call addresses by raw type. This evidence is specific to the pinned build. It cannot rule out writes through other paths.

The video control is an existing PC bartender conversation at 106.562 seconds in `fast-02-governor.mkv`. The verifier checks the original recording hash, decodes the frame with FFmpeg and uses Tesseract to confirm the visible words *governor*, *Nevis* and *beauty*. The conversation shows ordinary news delivery. It provides neither a positive sighting nor an exhaustive negative for the research triggers.

## Repeat locally

Set `OTA_PC_GOG_EXE` to the exact audited installed executable if it is outside `resources/pirates-gog/installed/Pirates!.exe`. Keep the other local evidence at the paths in [pc.json](../../compliance/reference/pc.json) and the recording at `resources/captures/debian-native/fast-02-governor.mkv`. FFmpeg and Tesseract must be on PATH.

```sh
tools/compliance revalidate
```

The command saves the five evidence records and the recorded control to `pc-revalidation.json` in the chosen output directory. The control frame is in the `pc-research-*` subdirectory. The verifier reads the local original files and never runs the original game.
