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
| `game/art/ships/*.glb.gz` | `tools/blender/ships.py` | Our own |
| Ship surfaces in `game/art/textures/` | `tools/blender/surfaces.py` | Our own |
| `game/art/towns/*.glb.gz` | `tools/blender/towns.py`, `nature.py` and `craft.py` | Our own |
| World surfaces in `game/art/textures/` | `tools/blender/ground.py` | Our own |
| `game/art/scenes/chart_paper.jpg` | `tools/blender/ink.py` | Our own |
| `game/art/scenes/*.jpg`, all others | `tools/blender/scenes.py` and `scene_ships.py`, painted by `ink.py` | Our own |
| `game/art/portraits/*.png` | `tools/blender/portraits.py` | Our own |

Every shape and colour comes from these scripts. No outside image, model or font is used in the
3D, scene and portrait art. The separate interface skin (paper tiles in `game/art/ui`, fonts in
`game/ui/fonts` and ornaments drawn with VectorCraft) is documented in
[docs/design/ui/README.md](design/ui/README.md) and built with `tools/ui`.

`kit.py` holds the shared shapes and the paint colours. `check.py` reads the finished files back and fails the build if a file is missing, or if its nodes, materials, size or weight are wrong. `game/art/.gdignore` stops the Godot editor importing the files, because the game loads them itself.

## Ships

The shipyard builds 27 ships, each with a lighter `_far` model for distances over 480 m. Both versions have the same moving parts. The three reef wrecks are separate models. Their broken planks, bare ribs and leaning spars show the same hull in three stages of decay.

`tools/blender/fleet.py` lists every file key, hull length and gun count. The ships in each row below appear from left to right on the corresponding contact sheet. The numbers are metres of hull, from the stern to the figurehead, without the bowsprit.

| Sheet | Small | Medium | Large | What to look for |
|---|---|---|---|---|
| `pinnace` | War Canoe 18 | Pinnace 20 | Mail Runner 22 | Low sides, a long lateen yard and a jib. The canoe carries ten pairs of oars |
| `sloop` | Sloop 24 | Sloop of War 26 | Royal Sloop 28 | One mast, a wide gaff sail and a fan of jibs |
| `brig` | Brigantine 34 | Brig 36 | Brig of War 39 | Square sails forward, a gaff aft and a red gun deck |
| `barque` | Coastal Barque 30 | Barque 32 | Ocean Barque 34 | Three lateens, brown planks and a long, fine prow |
| `fluyt` | Fluyt 36 | Large Fluyt 39 | West Indiaman 42 | Round belly, narrow deck and cream ribs over tan planks |
| `merchant` | Merchantman 42 | Large Merchantman 45 | East Indiaman 48 | Broad stern, windowed galleries and a spritsail |
| `frigate` | Frigate 44 | Large Frigate 47 | Ship of the Line 52 | Low red and black hull, two batteries and a tall spread of square sails |
| `war` | Fast Galleon 42 | War Galleon 45 | Flag Galleon 49 | Four masts, two lateens aft, red castles and a gilded stern |
| `treasure` | Trade Galleon 46 | Royal Galleon 50 | Treasure Galleon 54 | Green castles, black and cream chevrons and two sails on the bowsprit |

The ship sits at the waterline amidships. In Godot the bow points along -Z and starboard is +X. In the scripts the bow points along +Y and height is Z. `shape.py` makes the turn when it writes the file.

To work on a single ship, build both versions and render the one you want to inspect. The preview reads the finished files and applies the shared textures.

```sh
blender --background --factory-startup --python-exit-code 1 --python tools/blender/ships.py -- game/art/ships flag_galleon
blender --background --factory-startup --python-exit-code 1 --python tools/blender/preview.py -- game/art /tmp/sheets close_flag_galleon war wrecks
python3 tools/blender/check.py game/art ships
```

A family sheet gives two views from 42 degrees above the water at 3840 × 2280. Use `close` for all 27 individual views at 3200 × 2400, or `close_<key>` for just one. The `damaged`, `hurt` and `far` sheets show the other states.

### Moving parts

| Node | What it is |
|---|---|
| `Hull` | Holds `Body` (the hull and everything on deck) and `Rigging` (masts, bowsprit and ropes) |
| `Guns` | Carriages, lids and muzzles. The extra `count` gives the total on both sides |
| `Yard_<n>` | What a sail turns about. Turn it about its own Y. Its glTF extra `kind` is `square`, `fore` or `jib` |
| `Sail_<n>`, `Torn_<n>` | Children of `Yard_<n>`: the whole sail and the ragged one. Show one at a time |
| `Spar_<n>` | The timber that turns with the sail. Jibs have none |
| `Stay_<n>` | Parent of a jib's `Yard_<n>`, leaning along its rope |
| `Flag` | At the masthead, holding `Cloth`: 5 x 3 m, streaming along -Z, with UVs from 0 to 1 |
| `Wreck` | Holds `Wreck_0`, `Wreck_1` and `Wreck_2`: scorch marks and splinters. Hide them until she is hurt |

**The game must hide `Torn_<n>` and `Wreck_<n>` when it loads a ship.** The files show everything.

- **Losing sails:** take the highest number first. `Sail_0` goes last.
- **Square sails** hang down and belly towards -Z. Scale Z to fill them.
- **Fore-and-aft sails and jibs** run back along +Z and belly towards +X. Scale X by -1 to change sides.
- **Reefing** draws a square sail or jib up by scaling its own Y. For a gaff or lateen, scale Y on the yard instead. This keeps the canvas on the sloping timber. A lateen extends ahead of the mast as well as aft.
- **Jibs:** set only the turn of `Yard_<n>` and leave `Stay_<n>` alone. The sail then swings about its rope instead of leaving it. Because it leans, its own Y runs along the rope, not straight up. Small turns look best: 30 degrees or less.

### Surfaces and budgets

`hull.py` builds the planking, castles and batteries. `fittings.py` puts the boats, crew and gear aboard. `rig.py` hangs the sails. The writer joins fixed pieces by material, shares indexed corners and stores the shade under rails and galleries in byte vertex colours. Every GLB is packed with gzip and a zero timestamp.

`Art.cs` paints each material from three shared JPEGs ending in `_colour`, `_normal` and `_rough`. The ten names are `planks`, `band`, `trim`, `deck`, `spar`, `sail`, `iron`, `carving`, `rope` and `keel`. The surface dimensions in metres are in `shape.TILE`. The grain runs along U. The game tints `band` by nation, lights the windows with `glass` and supplies its own picture for `flag`. Keep `VertexColorUseAsAlbedo` on for the painted surfaces.

The checker counts whole and torn sails together. Allow 25,000 to 70,000 triangles close up, 3,000 to 6,000 at a distance and at most 15,000 per reef wreck. All the packed models together must stay under 70 MB and the shared surfaces under 25 MB.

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
- `Land.cs` samples the chart every four metres and builds terrain tiles around the camera. The shader uses height, slope, woodland cover and distance along the streets to blend beach, paths, scrub, woods and cliffs. The [survey](research/2004-chart-and-trade.md) places 32 landmarks and 140 small settlements on dry ground. It also places wrecks and reefs on 28 banks. The chart, the labels at sea and the pilot all use the same positions.
- The sea uses the red and green channels of `ripples.jpg` for slope and blue for height. `seabed.jpg` carries sand, coral and weed. `foam.jpg` carries lace, bubbles and a softer pattern that breaks up the surf. These pictures are data, so the shaders read them without sRGB conversion. Keep the long swell in step with `Swell.HeightAt`.
- The build checks a 40 MB ceiling for the packed town and nature models and 25 MB for their pictures. Keep contact sheets outside the game.

## Pictures

Scenes are 1920 x 1080 and hold no text. The shore scenes keep their interest on the left and fade on the right, where the menu goes. `title` leaves its left side open instead. `chart_paper` is 2048 x 1280 and blank.

Portraits are 512 x 640 with a clear background. To use a finished portrait, save it over the old one under the same name, then remove that role from `ROLES` in `portraits.py` so the next build leaves it alone.
