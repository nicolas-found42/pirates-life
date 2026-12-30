# Isolated stock PC replay

Run `tools/compliance stock --output /tmp/ota-stock-evidence` on the private Apple silicon macOS host that has the local reference capture tooling. The optional check runs the English offline GOG executable against one pinned ordinary checkpoint. It is separate from the primary compliance gates.

## Local prerequisites

- A complete audited GOG 1.0.2.0 build 30927 installation in `resources/pirates-gog/installed`, including `Pirates!.exe` and the shipped `Assets` directory. Use `OTA_PC_STOCK_APP` to point to another local copy of the same build.
- The preserved synthetic `west-a.pirates_savegame` in `resources/pirates-gog/checkpoints`, or its path in `OTA_PC_STOCK_FIXTURE`. The fixture is Incognito, Journeyman, near Guadeloupe on 11 January 1660. The runner requires SHA-256 `5a1682a470a27f02a50036a6fdbb8772854ffa88b307f32d79b3e946ffc125e1`. Other saves, including personal careers, are rejected.
- Rosetta and the local CrossOver 24 engine with the Sikarugir template frameworks. Put them under `resources/pirates-gog/runtime/wswine.bundle` and `resources/pirates-gog/runtime/Frameworks`. Override those paths with `PIRATES_CX_BUNDLE` and `PIRATES_CX_FRAMEWORKS`.
- Compiled `libpirates_shim.dylib`, `pirates-inputd.exe`, `frame_snap` and `vision_ocr` under `resources/pirates-gog/runtime/helpers`. Set `OTA_PC_STOCK_HELPERS` to their directory if installed elsewhere. These are the existing private telemetry tools used for the reference captures.

## Replay path

Use the 1600 × 1200 guest display. On the same Guadeloupe approach, the Royal James route title extended above the visible 3024 × 1964 game frame. At 1600 × 1200 the complete title and lower prompt fit. The OpenGL viewport, IOSurface and PNG dimensions agreed in both cases. Scaling a wide screenshot afterward cannot recover text the game rendered outside the frame. The runner sets the game and Wine desktop to the same 4:3 size and checks the actual client and captured pixels.

The runner clones the installation into a uniquely named temporary directory and creates a fresh Wine prefix beside it. The approved save becomes its only populated slot. It removes host profile symlinks and maps the scratch directory as the game's additional Wine drive. The Wine window has zero opacity and no Space placement. The input queue belongs to that prefix alone and is checked against the expected Windows game client size before dispatch. No viewer opens. The original EXE and game clock run unchanged, and the disposable audio settings and output shim keep the run silent.

1. Observe the first game frame and use the stock menu to select Load and the staged slot. Confirm each choice only after two renders agree on its yellow keyboard highlight.
2. Read the sailing HUD. Open the Captain’s Log with F4 and the alphabetical Pirate-o-pedia with F8. Return to sailing after each.
3. Use Shift+S and parse the new save from the temporary profile. Require the same captain and difficulty with a later calendar value and a changed ship position.
4. Stop only this Wine prefix and discard its installation, queue and saves. Verify that the pinned source checkpoint and original executable hashes have not changed.

The output contains full game-only PNG captures, searchable OCR, Wine and shim logs, and a failure file if a state cannot be established. It does not contain original executable, asset or save bytes. The report includes the exact EXE SHA-256, helper hashes, input checkpoint hash and the parsed before-and-after state.

The parsed state separates `fleetDestination` from `silverReports`. A moving fleet need not have appeared in the log. Each active silver report retains its index, raw type, city ID, name and original tick. The parser ignores unused slots and preserves the high bit on flagged entries. This January replay checks the reader on a pre-shipment save. It does not ask for news. See the [paired tavern trials](silver-train.md) for that test.

## Observed run

With the 4:3 profile on 29 December 2026, the replay loaded tick 2,119, opened F4 and F8, returned to sea and saved at tick 2,531 near Nevis. The single active visit remained, with no fleet destination or silver report on either side.

The 29 December 2026 local replay loaded the verified Incognito checkpoint, opened the Captain’s Log with its Guadeloupe visit, and opened the Pirate-o-pedia with its alphabetical index. It returned to sea after each page. The new stock quicksave retained Incognito and Journeyman and advanced from 2,119 ticks and 11 January near Guadeloupe to 2,534 ticks and 14 January near Nevis. The same run emitted zero-amplitude audio in the shim trace. The source input hashes were unchanged and its private Wine prefix was removed. Separately, an unpinned checkpoint was rejected before creating any runtime or evidence directory.

## Evidence boundary

A successful run establishes the observed controls and checkpoint progression on one English GOG scenario. It does not establish behavior in Steam, menu reachability on every screen, long-run log retention, deterministic calendar advance, or parity with the port. The original is offline and the replay initiates no network requests. Wine prefix and drive isolation do not impose a host-level network policy.

The paused private Docker reference sessions remain untouched. Separate fresh Docker Wine tests with both a host read-only install mount and the audited cache volume produced a correctly sized but black frame at 3024 × 1964. The smaller 1024 × 768 run reproduced the black frame. The cached trial verified the game executable from inside the guest and reached WineD3D OpenGL setup. The checked-in replay uses hidden native IOSurface capture instead.
