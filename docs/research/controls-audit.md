# Sailing, menus and recovery

The comparison uses build `6235bed` as the baseline. Captures use an embedded Godot 4.8 .NET Metal viewport on Apple silicon with the dummy audio driver. In a checkout run `tools/capture` with a fresh output prefix. Movie times are simulation times. They do not measure rendering throughput.

## #57, #59, #137 and #151 · Orders under sail

The flagship and wind instruments formerly covered the command pad at the largest text setting. The order rows now share a central column with the gunnery slip. There are separate buttons for Target, Pursue, Fire, Fleet and Menu. Selection cycles through eligible ships. Pursue commits without the opening broadside. A change of encounter or a covered pad invalidates an order held across the transition. Fire and Pursue also require the original target. An out-of-range selection cannot substitute a different neutral ship. Unavailable ammunition identifies the fitting a shipwright must install.

Keep orders specific to each activity. At sea the helm has continuous port and starboard controls. A landing, boarding, chart or conversation replaces the sea pad with the decisions for that screen. A numbered grid would obscure the distinction between holding a turn and committing the crew to a choice.

- **RUN-04**. At 1440 × 900 the three rows cleared both instruments at 100%, 115%, 130% and 150%, before and during engagement. At 1280 × 720 with 150% type, calmer motion and numerical figures, both cameras showed the instruments and gunnery text. Quests opened at (719, 836), then F11 reopened the same page after Escape. Clicking the neighbouring ship panel after closing did not issue an order.
- **RUN-05**. Right-stick click toggles figures. Right shoulder switches the chase camera. The same shoulder still turns a page inside a book. Verified using scripted pad events, a held stick, V and I with the keypad off and a separate pad sequence in combat. The maintainer requested a simulated DualSense. SDL3 opened a virtual Sony 054c:0ce6 controller as PS5. A temporary test bridge sent the resulting button events into Godot by the same input route as the scripted controls. This exercised button mapping, holds and menu transitions. Physical pairing and the OS driver were outside this test.

At 30 frames/s a 0.7 s R3 hold changed only figures, and a 0.4 s R1 hold changed only the view. Two Options presses entered and exited pause. D-pad right selected ship 8 and Square engaged her. Holding R3 and R1 again in battle turned off the respective settings, then V and I restored each separately. A separate launch saved figures on F8 and L3 in a temporary options file with the compact layout. After restart I and R3 were inert, F8 and L3 worked and Shift+J opened Quests. Reset restored R3 and removed the L3 override. Both full and compact layouts report shared actions, such as U for the fort survey and a custom U binding.

The final embedded replay checked every frame with the keypad enabled and 150% text. Use Tortuga, four ships 170 metres away and the calm camera. Hold R3 from 0.7 to 1.4 s and R1 from 1.7 to 2.1 s. Press Options at 2.3 and 2.8 s, D-pad right at 3.2 s and Square at 3.5 s. Hold R3 from 4.2 to 4.9 s and R1 from 5.2 to 5.7 s. Finish with V at 6.25 s and I at 6.85 s. The virtual controller delivered one down and one up per press. These are the only changes to the three sampled fields in the [recorded sequence](https://github.com/nicolas-found42/pirates-life/issues/56#issuecomment-8202100000).

| Frame | Chase view | Figures | Battle |
| ---: | --- | --- | --- |
| 0 | Off | Off | No |
| 23 | Off | On | No |
| 53 | On | On | No |
| 107 | On | On | Yes |
| 128 | On | Off | Yes |
| 158 | Off | Off | Yes |
| 190 | On | Off | Yes |
| 208 | On | On | Yes |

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

### Checks against recorded output

Run `uv run --frozen --project tools/audio python tools/audio/check.py` to measure the delivered tracks. For the event sequence add `--trace-sound=1` to a capture. A separate test used the movie writer at 30 frames/s with the dummy audio driver, disposable saves and the rehearsal-only master mute removed in a private test copy. The resulting 48 kHz stereo PCM includes the game mix and all player volume settings. The regular capture and review movies remain silent. These are measurements of game output, without a physical speaker or listener panel.

- Enter Tortuga, open Tavern at 1.5 s, Merchant at 5.7 s and Shipwright at 10 s, backing out between visits. In a second run open Haven keeper at 1 s. Correlation with the time-aligned original room recordings was 0.91 on the quay, 0.96 in the tavern, 0.95 at the merchant, 0.93 at the yard and 0.96 at the governor. The transport kept its place through rapid changes. Raising every bus under master mute recorded silence.
- Inspect provisions, cancel, then sell one ton using Enter, simulated Cross and a click. The three sales produced one coin sound each at frames 132, 169 and 209. The matched component measured −20.4 dBFS each time. No coin sound accompanied the canceled selection. Buying light sails used a stamp. At rank 0 and English rank 5, the bartender greeted the visitor differently on screen. His recorded component rose from −37.7 to −33.0 dBFS. The whisper and traveler offer were stable at −30.2 and −32.9 dBFS.
- Use the four-ship pointer run above. Overlapping gun reports had saturated the output. The master limiter now holds the recorded mix at or below −1.5 dBFS. Matched reload samples at frames 213 and 266 rose from −35.5 and −36.5 to −33.6 and −34.4 dBFS. In the departure and pursuit run, changing from a galleon to a hunter after 160 ms canceled the delayed coin response and left one hunter response.
- In a disposable scenario send incoming round, chain and grape shot toward the player from 74 m at 150 m/s. Reverse sides for the chase-camera pass. For the first 600 ms after the cue, right minus left RMS in dB was +1.04, −2.30 and +0.96 from overhead and −1.72, +1.80 and −1.72 in chase view. The stronger channel matched the source on all six approaches. The spectral centroids were 886–887, 641–643 and 1,217–1,219 Hz respectively. Hits have separate hull, sail and crew effects.
- Move between the Tortuga and Port-de-Paix anchorages and reverse at two-second intervals. The daytime run retained two fixed harbour sources plus surf, birds and two bow streams over two round trips. After dusk the bird target fell to zero. Storm wash rose to 0.21 per side, and the hunter warning remained audible in the data after muting Surroundings. The social practice refusal sequence at Effects levels 0, 0.5 and 1 produced silence, −40.30 and −28.26 dBFS RMS over seconds 5.1–7.4. The response and grade images were byte-identical.

## #149 and #152 · Pause, files and checkpoints

**SYS-01, SYS-02, ART-01**. Continue and Saved careers appear when files exist. The title separates ship trial, prototypes, help, roll, credits and exit. [Embarkation papers](career-audit.md) are optional. Pause gives direct access to chart, treasure, personal records, rivals, log, quests, fleet, encyclopedia, settings and available files. Closing the top sheet restores focus beneath it. The single-save menu omits manual slots and quick actions are refused.

**Single-save and battle check.** Pause, open Chart, return to pause and resume. Both quick shortcuts were refused. F11 still opened the journal. No extra file appeared, even after initiating a fight. In the ordinary career a deliberate attack wrote the pre-battle slot. Choosing *Let her go* for La Candelaria wrote a new latest slot with the release and changed reputation, while the earlier file retained its original last log entry.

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

The 16 m margin on either side prevents constant model switching. Low water samples the swell on a 96-division mesh, medium uses 200 and high uses 400. The shader shades all three with the same coastline table, surf and ripple highlights. The harbor frames show the same surf band, shoals and harbor outlines at all three levels. Water detail changes surface tessellation and does not add ship, cloud or harbor reflection passes. Nearby ships retain full rigs at every level. At distance, low simplifies rigs sooner than medium and high keeps the full rigs farthest. High also plays the 1.65-second dismasting animation while the ship is onscreen. The other tiers switch to the broken rig immediately.

The PC manual lists four water tiers, three ship detail levels and six separate world detail levels. The original toggles for water shader and reflection sources, background duelers, cumulative world effects, global trilinear filtering, global shader disabling and advanced lighting have no individual switches here. The project's materials choose their own texture filtering and the same shader handles shoreline foam and shallows throughout.

Matched 1440 × 900 embedded Metal captures on an M5 Pro used the same seed, time and inputs within each scene. Each sample contains 110–111 rendered frames at 30 simulated FPS. The table uses Godot Movie Maker's average CPU and GPU render time per frame in milliseconds, in that order. Encoding is excluded. The close case begins in Antigua, heads out past Montserrat and gathers eight other ships. The wide case uses twelve ships and an identical zoom-out across each setting.

| Water / objects / shadows | Close CPU / GPU | Wide CPU / GPU |
| --- | ---: | ---: |
| Low / low / on | 1.87 / 4.60 | 2.25 / 4.66 |
| Medium / medium / on | 1.63 / 4.91 | 5.02 / 6.43 |
| High / high / on | 1.64 / 4.50 | 4.89 / 4.78 |
| Low / high / on | 1.73 / 5.38 | — |
| High / low / on | 2.43 / 4.78 | — |
| High / high / off | 1.16 / 4.05 | 1.77 / 4.67 |

These short samples include scene startup and scheduling variance. The detail tiers did not produce a stable GPU ranking across the two scenes. Shadows off reduced average render time in both paired samples. Keep the shadow switch and reversible low-cost option. There is no measured basis in this comparison for adding legacy shader, reflection or world switches.

Use the following embedded capture, substituting `waterDetail` and `objectDetail` with 0, 1 or 2. For the wide case set `--ships=12 --near=500 '--keys=X@0.65-1.55'`.

```sh
CAPTURE_SIZE=1440x900 tools/capture /tmp/ota-display --movie --scene=career \
  --call=antigua --sail=1 --seed=3 --hour=0.45 --ships=8 --near=340 --shots=3.4 \
  '--options={"waterDetail":1,"objectDetail":1,"shadows":true,"teaching":false,"calmCamera":true}'
```

Windowed presets now refit on display changes. The fitting calculation reserves the window frame and preserves the requested aspect ratio. The saved size restores when the game moves back to a sufficiently large screen. The menu says when the windowed size is deferred while fullscreen. An invalid size uses the automatic window size. `WindowSizingTests` exercised both endpoints and a simulated move across large, short and portrait working areas and back. The embedded renderer separately produced 1280 × 720 and 3024 × 1964 output.

A native Godot window ran under Xorg with the dummy driver and Openbox inside an isolated ARM64 Linux container. Xinerama reported 3456 × 2160 at (0, 0) and 1366 × 750 at (3456, 0). After starting at the saved 3024 × 1964 size, `xdotool windowmove` moved the X11 window onto the second output. The game refit it to 1116 × 725 once Openbox's frame was accounted for. Moving it back restored 3024 × 1964. The container used Godot's X11 display driver with the OpenGL compatibility renderer and dummy audio. This exercises the actual display-change path without altering or interacting with the macOS desktop. Native macOS fullscreen behavior was outside the check.

In an embedded test copy with the options file redirected to an isolated path, the safe-window control saved 1280 × 720 windowed. The low-cost choice was persisted across a relaunch and then turned off. Every other saved option matched exactly, including 140% brightness, 115% text, calm camera, clear flags, four volume values and the U key binding. A fixed-frame 1280 × 720 harbor capture using that custom profile in memory matched the capture using the reloaded profile pixel for pixel.

## #155 · Standalone career documents

**SYS-11, SYS-17**. Run the [Mac package and verification commands](../../README.md#standalone-mac-build). The locally signed arm64 app contained its own runtime, scenes, music and data. The verifier ran two headless processes from temporary directories with no SDK on the search path. Save and leave followed by Quit returned cleanly in each process. Both saves reported Tom Blackwood at Tortuga on simulation day 3. The document with spaces and accents retained identical bytes and the second captain used an independent slot. An engine-forced exit can report remaining audio objects because it bypasses the game's mixer drain. The normal Quit route passed without that warning.

The [career report](career-audit.md) covers transport, document safety, newer saves and the confirmation options. The separate background Launch Services rehearsal exercised cold and warm document delivery, both choices on the switch prompt, and opening a retired captain. The career report describes its isolated observer. The local app is ad hoc signed for use on this machine. It is not notarized for distribution.
