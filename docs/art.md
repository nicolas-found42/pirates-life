# Art

One command makes all the art, then checks it:

```sh
tools/blender/build                # everything, about 20 seconds
tools/blender/build ships          # one part: ships, towns or scenes (scenes includes the portraits)
```

It needs Blender 5.2, and Python 3 with numpy and Pillow (or `uv`, which fetches them). The same scripts always give the same files on the same machine. Don't edit the files in `game/art` by hand: change the scripts and build again.

To look at the models without starting the game, render contact sheets:

```sh
blender --background --factory-startup --python tools/blender/preview.py -- game/art /tmp/sheets
```

## What there is

| Files | Made by | Source and licence |
|---|---|---|
| `game/art/ships/*.glb` | `tools/blender/ships.py` | Our own |
| `game/art/towns/*.glb` | `tools/blender/towns.py` | Our own |
| `game/art/scenes/chart_paper.jpg` | `tools/blender/ink.py` | Our own |
| `game/art/scenes/*.jpg`, all others | `tools/blender/scenes.py`, painted by `ink.py` | Our own |
| `game/art/portraits/*.png` | `tools/blender/portraits.py` | Our own |

Every shape and colour comes from these scripts. No outside image, model or font is used.

`kit.py` holds the shared shapes and the paint colours. `check.py` reads the finished files back and fails the build if a file is missing, or if its nodes, materials, size or weight are wrong. `game/art/.gdignore` stops the Godot editor importing the files, because the game loads them itself.

## Ships

`sloop`, `brigantine` and `merchantman`, each with a `_far` version of about a tenth of the triangles or a little more. The names below are the same in both.

Measurements are in metres, as seen in Godot: the bow points along -Z, starboard is +X, and 0,0,0 is at the waterline amidships. The hulls are exactly 24, 34 and 42 m long, without the bowsprit.

| Node | What it is |
|---|---|
| `Hull` | Holds `Body` (the hull and everything on deck) and `Rigging` (masts, bowsprit and ropes) |
| `Guns` | Ports, lids and muzzles |
| `Yard_<n>` | What a sail turns about. Turn it about its own Y. Its glTF extra `kind` is `square`, `fore` or `jib` |
| `Sail_<n>`, `Torn_<n>` | Children of `Yard_<n>`: the whole sail and the ragged one. Show one at a time |
| `Spar_<n>` | The timber that turns with the sail. Jibs have none |
| `Stay_<n>` | Parent of a jib's `Yard_<n>`, leaning along its rope |
| `Flag` | At the masthead, holding `Cloth`: 5 x 3 m, streaming along -Z, with UVs from 0 to 1 |
| `Wreck` | Holds `Wreck_0`, `Wreck_1` and `Wreck_2`: holes, broken rail and splinters. Hide them until she is hurt |

**The game must hide `Torn_<n>` and `Wreck_<n>` when it loads a ship.** The files show everything.

- **Losing sails:** take the highest number first. `Sail_0` goes last.
- **Square sails** hang down and belly towards -Z. Scale Z to fill them.
- **Fore-and-aft sails and jibs** run back along +Z and belly towards +X. Scale X by -1 to change sides.
- **Reefing:** scale Y, and the sail draws up. The pivot of a `fore` sail is halfway up its sloping gaff, so the outer top corner is a little above the pivot.
- **Jibs:** set only the turn of `Yard_<n>` and leave `Stay_<n>` alone. The sail then swings about its rope instead of leaving it. Because it leans, its own Y runs along the rope, not straight up. Small turns look best: 30 degrees or less.

Materials, which the game recolours by nation: `planks`, `band`, `trim`, `deck`, `spar`, `sail`, `iron`, `glass`, `flag`. `band` is the painted stripe, the lookout tops and the stern board, so it shows from above.

Shades between planks are vertex colours that multiply the material. If the game replaces a material instead of changing its colour, turn on `VertexColorUseAsAlbedo`.

## Town parts

Each part stands on 0,0,0 and faces -Z. Sizes suit the oversized ships: a house is about 12 m wide.

- `dock` runs 45 m along -Z from its start. Its deck is 2.6 m above the water, so place it at sea level.
- `fort_star`, `fort_round` and `governor_house` have the same `Flag` and `Cloth` as the ships. `Flag` can be turned with the wind.
- `windmill` has a separate `Arms` node. Turn it about Z.
- `fort_round`, `lighthouse`, `rocks` and `beached_hulk` reach below 0, so they can sit on uneven ground or in shallow water. `small_boat` and `buoy` float at 0.

Materials share names across parts: `wall`, `brick`, `plaster`, `roof`, `slate`, `thatch`, `stone`, `rock`, `wood`, `timber`, `door`, `shutter`, `glass`, `gold`, `iron`, `dark`, `leaf`, `leafdark`, `sand`, `trim`, `flag`, `cloth_red`, `cloth_blue` and `cloth_yellow`.

## Pictures

Scenes are 1920 x 1080 and hold no text. The shore scenes keep their interest on the left and fade on the right, where the menu goes. `title` leaves its left side open instead. `chart_paper` is 2048 x 1280 and blank.

Portraits are 512 x 640 with a clear background. To use a finished portrait, save it over the old one under the same name, then remove that role from `ROLES` in `portraits.py` so the next build leaves it alone.
