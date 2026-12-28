# Art

One command makes all the art, then checks it:

```sh
tools/blender/build                # everything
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
| `game/art/towns/*.glb.gz` | `tools/blender/towns.py`, `nature.py` and `craft.py` | Our own |
| World surfaces in `game/art/textures/` | `tools/blender/ground.py` | Our own |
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

The houses and cottages have four families. English houses have brick walls and shingle roofs, with thatch on the smaller cottages. Look for blue slate and dormers in French ports, red tile and shaded arcades in Spanish ports, and wood and palm thatch on Tortuga. The town plan finds dry ground for the fort and church first, then fits houses, gardens and stalls into the gaps.

## Islands and water

`tools/blender/build towns` also makes the plants, landmarks, wildlife and world surfaces. To check a single part and keep the menus untouched, run these from the project root.

```sh
blender --background --factory-startup --python-exit-code 1 --python tools/blender/towns.py -- game/art/towns house_spanish
python3 tools/blender/ground.py game/art/textures roof
python3 tools/blender/check.py game/art towns
blender --background --factory-startup --python tools/blender/preview.py -- game/art /tmp/sheets towns
```

The eight sheets are 4320 × 2700. They show the finished meshes with their colour pictures and baked shade. Check waves, night light and the placement of buildings in the game.

- `craft.py` lays wood grain along timbers and stone courses across walls. `SPANS` in `ground.py` gives the width of a repeat in metres. Each surface has a colour picture, a normal map and a roughness map. The material name picks the set.
- `leaves.png` holds the cutouts for the plants, nets and flowers. The palm fronds bend along their ribs. From far off, `grove_far` takes the place of `tree_clump`. The menu painter uses solid shapes.
- `Land.cs` samples the chart every four metres. The terrain shader uses height, slope, woodland cover and distance along the streets to blend the beach, paths, scrub, woods and cliffs. The open coast has eight landmarks. Wrecks appear on selected banks when the corresponding ship models are installed.
- The sea uses the red and green channels of `ripples.jpg` for slope and blue for height. `seabed.jpg` carries sand, coral and weed. `foam.jpg` carries lace, bubbles and a softer pattern that breaks up the surf. These pictures are data, so the shaders read them without sRGB conversion. Keep the long swell in step with `Swell.HeightAt`.
- The build checks a 40 MB ceiling for the packed town and nature models and 25 MB for their pictures. Keep contact sheets outside the game.

## Pictures

Scenes are 1920 x 1080 and hold no text. The shore scenes keep their interest on the left and fade on the right, where the menu goes. `title` leaves its left side open instead. `chart_paper` is 2048 x 1280 and blank.

Portraits are 512 x 640 with a clear background. To use a finished portrait, save it over the old one under the same name, then remove that role from `ROLES` in `portraits.py` so the next build leaves it alone.
