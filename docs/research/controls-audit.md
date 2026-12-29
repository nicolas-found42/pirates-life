# Sailing, menus and recovery

The comparison uses build `6235bed` as the baseline. Captures use an embedded Godot 4.8 .NET Metal viewport on Apple silicon with the dummy audio driver. In a checkout run `tools/capture` with a fresh output prefix. Movie times are simulation times. They do not measure rendering throughput.

## #57, #59, #137 and #151 · Orders under sail

The flagship and wind instruments formerly covered the command pad at the largest text setting. The order rows now share a central column with the gunnery slip. There are separate buttons for Target, Pursue, Fire, Fleet and Menu. Selection cycles through eligible ships. Pursue commits without the opening broadside. A change of encounter or a covered pad invalidates an order held across the transition. Fire and Pursue also require the original target. An out-of-range selection cannot substitute a different neutral ship. Unavailable ammunition identifies the fitting a shipwright must install.

Keep orders specific to each activity. At sea the helm has continuous port and starboard controls. A landing, boarding, chart or conversation replaces the sea pad with the decisions for that screen. A numbered grid would obscure the distinction between holding a turn and committing the crew to a choice.

- **RUN-04**. At 1440 × 900 the three rows cleared both instruments at 100%, 115%, 130% and 150%, before and during engagement. At 1280 × 720 with 150% type, calmer motion and numerical figures, both cameras showed the instruments and gunnery text. Quests opened at (719, 836), then F11 reopened the same page after Escape. Clicking the neighbouring ship panel after closing did not issue an order.
- **RUN-05**. Right-stick click toggles figures. Right shoulder switches the chase camera. The same shoulder still turns a page inside a book. Verified using scripted pad events, a held stick, V and I with the keypad off and a separate pad sequence in combat. A physical controller remains to be checked.
- **ART-02, ART-03**. The left side carries the date, purse, chest, food, crew, morale, fame and compass. Figures add speed in m/s and a numerical morale target. The selected ship, own ship, gun load, arc, distance and obstruction or hazard cues share the current target. The pad-off captures retained the keyboard routes. Estate and rank breakdowns stay in the papers so they do not obscure the sea.
- **SYS-04, SYS-05**. With four other ships off Tortuga, two pointer selections picked different ships. Pursue prompted the Barley Sheaf to run with all twelve guns loaded. Fire then emptied the broadside. Fleet opened and closed in battle. Menu disabled manual saving and returned to the same encounter. The fight itself can still make the opponent fire.
- **SYS-06**. In Options → Controls, preview a full or compact layout. Compact puts Quests on Shift+J, landing on B and the three loads on R, C and G. A custom binding takes precedence. The preview and conflict list use the same bindings as the hints. A restart in an isolated settings copy preserved the compact layout and a custom U binding for figures. That example deliberately shares the harbour survey key. Reset to clear custom bindings.

```sh
out=$(mktemp -d)
tools/capture "$out/fight" --movie --scene=career --call=tortuga --sail=1 --ships=4 --near=170 \
  --keys=pad.RightStick@1.2,Tab@2.4,F@2.8,pad.RightShoulder@3.8 --shots=1,2,3.6,4.6 \
  '--options={"commandKeypad":true,"textSize":1.5,"calmCamera":true,"teaching":false}'
tools/capture "$out/orders" --movie --scene=career --call=tortuga --sail=1 --ships=4 --near=170 \
  --keys=click.770.780@1.2,click.770.780@2,click.875.780@3,click.965.780@4,click.820.837@5,Escape@6,click.922.837@7,Escape@8 \
  --shots=1.8,2.5,3.7,4.7,5.8,7.7,8.6 '--options={"commandKeypad":true,"textSize":1.5,"calmCamera":true,"teaching":false}'
```

## #144, #146 and #147 · What changes in the mix

- **SND-01, SND-02, SND-06**. Five synchronized 48-second harbour arrangements keep the same pulse and bar position. Nested quote sheets inherit the service below them. The governor loses the percussion, the tavern foregrounds fiddles, the merchant plucked strings and the shipwright reeds, footfalls and low drums. Quiet paper or canvas accompanies idle activity. A dry pair of clicks marks adjustment. Focus, acceptance, refusal and Back have separate effects. Test a purchase against a refused one and a canceled repair. The yard rehearsal returned to the unchanged purse and hull after an itemized 350-peso, 14-day quote.
- **SND-08, SND-11**. Departure uses canvas and bell. Sighting and engagement select a horn variant and an additional response for hunters, rivals or galleons. A change of target invalidates delayed responses to the previous ship. A closing ball gets one pass through the audio logic. There are eight spatial voices, with at least 240 ms between passing whistles. Iron, chain and grape use different flight pitches and impact materials. The four-ship pointer trace included sighting, pursuit, a clash, broadsides and a positioned pass at frame 130. Proximity and volley limits protect the reload signal.
- **SND-09, SND-10**. The nearest coast anchors daylight birds and surf. Each nearby town fades independently with distance and daylight. Both bow sources track the moving hull with slightly different pitch. Ship speed and weather affect wash. Wind and hull strain retain their own loops. Music, Effects and Surroundings mute independently below master mute. The encounter and activity cases are in [the separate cue report](activity-sound-audit.md).

Run `uv run --frozen --project tools/audio python tools/audio/check.py` to measure the delivered tracks. Add `--trace-sound=1` to a capture for resolved, time-stamped effects. The trace records dispatch, not what a listener hears. Remaining listening work includes identification without labels, opposing ports on a reversed course, storm transitions, direction in both cameras, reload audibility in a full volley and rapid service changes at different mixer levels.

## #149 and #152 · Pause, files and checkpoints

**SYS-01, SYS-02, ART-01**. Continue and Saved careers appear when files exist. The title separates ship trial, prototypes, help, roll, credits and exit. [Embarkation papers](career-audit.md) are optional. Pause gives direct access to chart, treasure, personal records, rivals, log, quests, fleet, encyclopedia, settings and available files. Closing the top sheet restores focus beneath it. The single-save menu omits manual slots and quick actions are refused.

**SYS-09**. Two manual saves in the same session produced separate 4 March 1690 entries. A further save takes the next unused suffix. The list reads each record's own captain, date and last log line without loading or registering the career. A standard captain keeps one pre-attack slot when the player deliberately starts a fight from a saveable state. An enemy ambush uses the last ordinary recovery point. There is no manual slot during a fight, prize settlement or unresolved scene. At the first safe return to play after battle the rolling latest slot is refreshed. Single-save mode updates only its automatic slot. An interrupted write cannot replace the intact record, and the previous file is offered when the current file cannot be read. The recovery tests cover a partial write, corrupted latest file, a second captain, the previous valid state and three same-day entries.

## #153 and #154 · Appearance and graphics

**SYS-12**. The fitting room stages flag and sail on a separate model of the chosen hull. Applying validates both files again. The reset is a preview until applied. The sample pair, switching from a sloop to a sloop of war, and PNG, DDS, TGA, JPG and WebP files named with spaces and accented characters were rendered. The DDS path uses the buffer decoder. A missing sail produced a replacement prompt without committing the flag. Restart, reset, cancel and reopen preserved the original pair. The test copy redirected only the options filename to temporary storage, since ordinary captures discard preferences.

**SYS-13, SYS-14, SYS-15**. The low-cost switch overrides the three quality controls while enabled. It leaves the chosen values intact. The isolated restart check retained medium water, high objects, 115% text, calm camera, music at 50%, custom artwork and keys. Switching the preset back off restored the chosen quality. The window option names when a mode applies, clamps to usable display space, and has a 1280 × 720 recovery choice. Brightness applies to the 3D environment, leaving ink and paper alone.

| Choice | Water mesh subdivisions per axis | Detailed rig switch | Broken rig |
| --- | ---: | ---: | --- |
| Low | 96 | 240 m | Simplified |
| Medium | 200 | 380 m | Simplified |
| High | 400 | 480 m | Animated |
| Low-cost override | 96 | 220 m | Simplified, shadows disabled |

The 16 m margin on either side prevents constant model switching. Water changes the sampling of surface displacement, not the navigable coastline or a separate reflection pass. Independent reflection, PC shader-model and texture format overrides are unavailable. The current shader and shared art do not have separate assets for those settings. Keep the three measured mesh densities and rig thresholds until a matched GPU timing comparison warrants more switches. Rendered low, medium and high scenes at the same sailing location, including 1280 × 720 and 3024 × 1964. These captures verify output at those viewport sizes. They do not establish performance differences, monitor changes or macOS full-screen transitions.

## #155 · Standalone career documents

**SYS-11, SYS-17**. Run the [Mac package and verification commands](../../README.md#standalone-mac-build). The locally signed arm64 app contained its own runtime, scenes, music and data. The verifier ran two headless processes from temporary directories with no SDK on the search path. Save and leave followed by Quit returned cleanly in each process. Both saves reported Tom Blackwood at Tortuga on simulation day 3. The document with spaces and accents retained identical bytes and the second captain used an independent slot. An engine-forced exit can report remaining audio objects because it bypasses the game's mixer drain. The normal Quit route passed without that warning.

The [career report](career-audit.md) covers transport, document safety, newer saves and the confirmation options. Finder delivery to a live window and the visible switch prompt still need a desktop check. The local app is ad hoc signed for use on this machine. It is not notarized for distribution.
