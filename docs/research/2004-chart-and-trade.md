# The Caribbean survey and its shipping

The December 2026 audit covered the supplied Steam game, the local disassembly and the ten FPK indexes. The indexes contain 15,116 entries. The working copy of `decomp/all.c` has 488,549 lines and 7,591 function headers. Three reviews followed the chart and weather, trade and customs, and shipping and news. The addresses below refer to that executable, with image base `0x400000`. Function names in the decompilation are inferred.

## Rebuilding the chart

From this project, run the command below with the folder that contains `Assets`. The generator also reads the adjacent `decomp/img.bin`. A normal build only needs the checked-in JSON.

```sh
uv run tools/map/build.py "/path/to/supplied/game folder"
dotnet test --project tests/OnTheAccount.Tests --filter-class OnTheAccount.Tests.AtlasTests
```

1. The scenario loader at `0x46c8d0` reads a 462 × 293 navigation mask from `piratemap.dta`. Each cell is four survey units. For finer coasts, use the 58 placed elevation fields in `landscape.ini`, including the mainland tiles, Bermuda, the Exumas and the small Antilles. Read each 8-bit bitmap from the bottom up, apply its scale and take the contour between water level 127 and land at 128.
2. Convert the survey point `(u, v)` to `(12 × (u − 1070), 12 × (550 − v))` in metres. The playable rectangle measures 22,176 × 14,064 metres. Union the overlapping sheets, enlarge tiny cays for the ship scale, fill the cut edge south of the isthmus and give Bonaire a visible shore. All 490 dry outlines have to remain covered. A second check requires a dry sample on the eight-metre simulation grid near an interior point of each outline. Otherwise even a complete polygon can disappear between soundings. The result has 178 joined coastal outlines.
3. Read the 44 rows of 32 bytes at `0x7242d0` in the scenario table and pair them with `citynames_enu.txt`. Preserve the earlier names on the chart, including Port Royale, Vera Cruz and Puerto Bello. The overlay in `cityloc.dta` uses different units. The old game filters towns by era. All 44 appear together here. Panama, Gran Granada and Puerto Príncipe have the inland flag. Each has a separate Caribbean landing and a dotted route to the actual town.
4. Keep Baracoa and add Trinidad de Cuba, Trujillo, Cap-Français, Grenada, Bonaire, Saba and two independent communities. These nine additions bring the market count to 53. The four routes off the chart supply traffic. They have no shop or governor.
5. The original chooses reef and clue locations during play. See `0x465db0` and `0x4920a0`, especially lines 176350–176480. There is no single set of coordinates for every career. Our chart distributes the seven pools of twenty names in `location_names_enu.txt` along accessible coasts. These are Spanish, English, French and Dutch villages, pirate havens, other villages and missions. The 32 other land sites include the different tree counts, temple pieces, rocks, ruins and forts. The boarded rescue shack and the rock with a painted cross have separate models from the deserted cabin and stone head. These are the two expedition sites in the model list near `0x707624`. The 28 offshore sites use our soundings with reefs or wrecks, including the example Shark Reef in the encyclopedia entry for landmarks. The chart fixes these locations so a saved bearing continues to make sense. They are places to sight from sea. Trading uses the 53 ports.

## Findings that affect play

| Evidence in the supplied build | How it informs this game |
|---|---|
| `0x460480` advances a 200-tick day. `0x467f90` slows the clock near ships and land. The position update around `0x469080` applies heading and speed. | Our pilot keeps the same helm, sail and clock as manual sailing. It can run five normal ticks per tick in clear water. Seasonal wind shifts, winter northers, current drift and the hurricane season come from the design for this game. |
| `0x413710` selects nearby origins, destinations, cargo and errands. `0x4750c0` searches the grid around land. | Keep a persistent roster across the whole sea. Compare sailing times via six possible turning points. Bring a distant vessel into the nearby simulation with her existing cargo, destination and orders. |
| `0x44d2e0` settles arrivals and losses separately for governors, immigrants, troops and other errands. | Address each dispatch to a port. Arrival there delivers its change. Diversion and sinking do not. A lost cargo can only affect prices once it falls due. Releasing a ship leaves her orders intact. |
| `0x428570` relates prices to town size and wealth. `0x428a30` resets stocks monthly. `0x410d30` sets the merchant's purse on entry. | Give merchants continuing purses and stores. Production, consumption, deliveries, shortages, treaties, raids and storm damage all matter. A round trip through the door cannot refresh the trader's money. |
| `0x40fe00` gates trade. The audit found no quantity-based seizure roll in the examined trade routines. | Track recent contraband volume even when split across small runs. Display the risk before a sale. Confiscation costs the cargo and standing. |

The independent ports use the community names Kalinago and Miskitu. The descriptions draw on the account of canoe use in [Lennox Honychurch's history of Dominica](https://dlis.gov.dm/images/e-resources/sba/kalinago/The_Dominica_story_by_Lennox_Honychurch.pdf#page=6) and the discussion of coastal exchange in [Business History Review](https://www.cambridge.org/core/journals/business-history-review/article/rise-and-fall-of-george-frederic-augustus-ii-the-central-american-caribbean-and-atlantic-life-of-a-miskitu-king-18051824/95104178A18D586FD39B892D1BC2BA18). The latter discusses a later period. Market quantities, officeholders and prices are game settings.
