# Ship models in the 2004 reference

The ten archives (Pak0 through Pak8 and lang0) contain 15,116 entries, including 1,249 NIF files. The [ship table](2004-handling-and-battle.md) has 27 playable ships. The art groups them into **nine families**, each with three ranks. A second sail state, a separate deck or a lower-detail mesh can look like another hull in a file listing.

| Model stem | Ships represented, smallest first |
|---|---|
| `tartane` | War canoe, pinnace, mail runner |
| `sloop1` | Sloop, sloop of war, royal sloop |
| `ship_brigantine` | Brigantine, brig, brig of war |
| `barque` | Coastal barque, barque, ocean barque |
| `fluyt` | Fluyt, large fluyt, West Indiaman |
| `ship_merman` | Merchantman, large merchantman, East Indiaman |
| `frigate` | Frigate, large frigate, ship of the line |
| `fastgalleon` | Fast galleon, war galleon, flag galleon |
| `treasure_galleon` | Trade galleon, royal galleon, treasure galleon |

Each stem has four NIFs, with the plain name and with `-battle`, `-lowend` and `_furled` suffixes. All 36 have paired reference views. Other ship-related geometry includes a stationary frigate, a duelling frigate, three intro scenes, three decks with three lighting variants each, the plunder deck and three wrecks. Menu buttons, map icons, foam and smoke also carry ship names.

## Coverage and limits

The inventory checked file sizes against the archives. The reader parsed 1,154 files. Of these, 812 have paired views, another 286 contain visible triangle blocks (including interface graphics, character parts and water overlays), and 56 have no visible mesh blocks. The remaining 95 are partial reads, mostly particle systems and older formats. No additional playable ship appears in the roster or the matching hull groups.

The game has [its own models and paint](../art.md). Each rank gets a separate near and distant model, plus the three wrecks for the reefs. Study the families by sail plan first, then compare stern height, gun decks, bowsprit, paint and deck fittings. The raw inventory, renders and archive contents stay outside the project.
