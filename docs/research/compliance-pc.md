# PC reachability evidence

The optional original-game revalidation checks five research findings from audit build `86862d1`. It reads the audited local GOG 1.0.2.0 (30927) executable, mapped image, decompiler listing and English archive, using the hashes in [pc.json](../../compliance/reference/pc.json). It also decodes a recorded PC tavern visit. The results describe what the evidence establishes for that build. They sit outside the On the Account behavioral parity results.

## Results

| Finding | Evidence | Remaining test |
| --- | --- | --- |
| WLD-050 · Silver Train | The journal and report readers at `0x43b8e0` and `0x43aa10` format type `0x41` using a city argument. Their corresponding English formats are at `0x700a14` and `0x701550`. The audit finds no writer of literal type `0x41` among the inspected calls to the journal appender at `0x43a970`. The tavern’s separate annual fleet call at `0x4088f4` pushes `0x40`. | Observe an unmodified save actually writing `0x41` with a city. Then trace the dated route and attempt an interaction, using a nearby fleet report as the control. The train’s producer, route and reward remain unresolved. |
| SYT-027 · Five bonus book records | The English archive contains five double-percent headings and artwork references at lines 7–24 of `opedia_enu.txt`. The usual book has the pause-menu registration at `0x4b19e0` and render entry at `0x4cb470`. The [earlier GOG clean and post-retirement runs](equipment-audit.md#original-practice-and-hidden-references) found only the ordinary index in the checked views. | Trace how double-percent headings are registered and follow any hidden link or unlock from normal input. Use Points of Sailing as the positive control and repeat after restart if an unlock succeeds. |
| SYT-030 · Pirate-speech conversion | The date hook at `0x4ce5c0` calls the executable’s Windows `GetLocalTime` import. For locale IDs 6–11 it sets `0x8cac15` on September 19. The formatter at `0x4ce3d0` reads that flag and enters its substitution and interjection path when set. Both entries are registered in the formatter table at `0x70db84` and `0x70db8c`. | Run the same save and interaction on September 18 and 19 with an eligible language. Compare dialogue, menu and journal surfaces after reopening and restart. The enable condition is established by shipping code. Transformed text in a stock playthrough remains unobserved. |
| SYT-031 · Second-controller reconnect | The only direct call candidate to the reconnect helper `0x4f0560` is at `0x4f0391`. The audited dispatcher at `0x4f0338` zeroes EAX and unconditionally takes the following zero-flag jump to `0x4f03a8`, skipping the call. The skipped helper itself checks `0x8cabac` before showing Player 2 prompts. This rules out the known reconnect path in the audited Windows GOG executable. | Check other Windows entry paths for an independent second participant. If one is found, verify simultaneous actions by two actors and reconnect the second device. Other platform builds were outside the comparison. |
| SYT-048 · Gold discovery | The same journal and report readers format type `0x0c` at `0x700aa0` and `0x7015fc`. The journal scan identifies no writer of literal type `0x0c` via the inspected appender calls. | Trace a real write of `0x0c` as the trigger. Compare the dated story, town wealth, merchant purse and prices before and after the report. Both the producer and economic effect remain unresolved. |

The journal scan finds 64 candidate direct relative call or jump offsets in the GOG text section. Its 20-byte argument windows and the independent decompiled call scan check for immediate event values. These checks leave indirect, computed and alternate writes open.

The video control is an existing PC bartender conversation at 106.562 seconds in `fast-02-governor.mkv`. The verifier checks the original recording hash, decodes the frame with FFmpeg and uses Tesseract to confirm the visible words *governor*, *Nevis* and *beauty*. The conversation shows ordinary news delivery. It provides neither a positive sighting nor an exhaustive negative for the research triggers.

## Repeat locally

Set `OTA_PC_GOG_EXE` to the exact audited installed executable if it is outside `resources/pirates-gog/installed/Pirates!.exe`. Keep the other local evidence at the paths in [pc.json](../../compliance/reference/pc.json) and the recording at `resources/captures/debian-native/fast-02-governor.mkv`. FFmpeg and Tesseract must be on PATH.

```sh
tools/compliance revalidate
```

The command saves the five evidence records and the recorded control to `pc-revalidation.json` in the chosen output directory. The control frame is in the `pc-research-*` subdirectory. The verifier reads the local original files and never runs the original game.
