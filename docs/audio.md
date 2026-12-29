# Sound and music

Every sound and piece of music in `game/audio` is made by our own scripts in `tools/audio`. To rebuild them all, run:

```sh
tools/audio/build
```

It takes under a minute, checks the results, and fails if a check does. The same scripts always give the same files. It needs `uv` and `ffmpeg` (`brew install uv ffmpeg`). To remake only some, name them: `tools/audio/build rain sighted`.

To see a spectrogram of every sound:

```sh
uv run --project tools/audio python tools/audio/check.py --pictures /tmp/sounds
```

## Source and licence

| Files | Source | Licence |
|---|---|---|
| All sounds listed below | Synthesised by `tools/audio`. No recordings or samples | Ours |
| All music listed below | Written for this game in `tools/audio/score.py` and played by `tools/audio/instruments.py`. No existing tunes | Ours |

If a file from anywhere else is ever added, give it its own row.

## Music

`music_calm`, `music_chase` and `music_battle` are three settings of one tune. They share tempo, key, chords and length, so start all three together and fade between them at any moment.

| | Calm, chase and battle | Port |
|---|---|---|
| Key | D minor | D minor |
| Time | 6/8, 84 beats a minute | 6/8, 100 beats a minute |
| Bars | 40 | 40 |
| Length | 2,520,000 samples (57.14 s) | 2,116,800 samples (48 s) |
| One bar | 63,000 samples | 52,920 samples |

A beat is a dotted quarter note: two to a bar.

| File | For |
|---|---|
| `music_calm` | Open sailing: plucked strings, concertina, a little cello and fiddle |
| `music_chase` | Being chased or chasing: hand drum, low strings, fiddle |
| `music_battle` | Fighting: war drums, brass, full strings |
| `music_port` | Harbour jig |
| `music_tavern` | Fiddles and stamping feet |
| `music_governor` | Bowed strings, lute and no percussion |
| `music_merchant` | Cittern, lute and jingles |
| `music_shipwright` | Reeds, deep strings and work rhythm |
| `sting_victory` | Battle won |
| `sting_defeat` | Battle lost |
| `sting_divide` | Dividing the plunder |
| `coda_epilogue` | Retirement. A fiddle takes up the sea theme over cello and plucked strings. The 15.31-second piece plays once, even if the player turns several pages. |

## Loops

Stereo, with no gap or click where they join.

| File | For |
|---|---|
| `sea_calm` | Fair-weather sea |
| `sea_storm` | Heavy sea |
| `wind` | Steady breeze in the rigging. The game sets its volume and pitch from the wind |
| `rain` | Rain on deck and water |
| `harbour` | Water on stone, distant work and talk, positioned separately for each town |
| `coastal_birds` | Daylight calls at the shore, independent of towns |
| `bow_wash` | Moving water to port and starboard |
| `hull_creak` | Timbers and rope working |
| `shoal_surf` | Warning: breakers close by. Much brighter than `sea_calm` |

## One-shots

Mono. Broadsides are the loudest and menu sounds the quietest.

| File | For |
|---|---|
| `broadside_1` to `broadside_3` | Your guns firing |
| `cannon_far` | A distant gun |
| `hit_hull_1` to `hit_hull_3` | Shot striking timber |
| `hit_sail_1`, `hit_sail_2` | Shot tearing canvas |
| `hit_guns` | A gun knocked out |
| `hit_crew` | Crew hit: a thud and clatter |
| `splash_1` to `splash_3` | Shot falling in the sea |
| `gun_loaded` | One more gun loaded: a tiny click |
| `guns_ready` | The broadside is loaded: guns rumble out, then two rising bell knocks. No other sound in a battle does this |
| `sail_set`, `sail_reef` | More sail, less sail |
| `wind_shift` | The wind has changed |
| `thunder_1`, `thunder_2` | Thunder close by, thunder far off |
| `grapple` | Hooks bite and the hulls grind together |
| `clash` | Boarding fight |
| `cheer` | Boarding won: a drum roll flourish, not voices |
| `sink` | A ship going down |
| `ship_bell` | One stroke of the ship's bell |
| `sighted` | New sail in sight: a two-note horn call |
| `coins` | Money gained or spent |
| `page` | Turning a page or opening a paper |
| `stamp` | Sealing or signing a paper |
| `ui_move`, `ui_choose`, `ui_back`, `ui_refuse` | Moving, choosing, going back, not allowed |


## Verifying reactions

Use `--trace-sound=1` with `tools/capture` to log resolved one-shot names and frames while muted. [Port and activity cues](research/activity-sound-audit.md) describe reactions, outcomes and replay checks. [Sailing and mixer notes](research/controls-audit.md) describe which sounds follow a world position and which share the same musical timeline.
