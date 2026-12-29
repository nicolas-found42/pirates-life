# Captain’s log retention and quest recovery

GitHub #150 · SYS-03 · original comparison from the local 2004 PC files.

## On the Account

The append routine in [Career.cs](../../src/OnTheAccount.Sim/Careers/Career.cs) stores an entry, then removes the oldest 100 when the log count reaches 401. The screen in [PapersSheet.cs](../../game/scripts/career/PapersSheet.cs) reads the newest 80 stored events in reverse chronological order. The old-sighting notices above this list come from tavern reports. They do not count toward the 80 or recover missing captain’s-log rows. The Log has one scrolling page and no older-page or event-type filter. The figures setting can reveal the change field of a visible entry without exposing more history.

In a local synthetic probe, I accepted a commission, replaced the opening event list with recognizable append inputs and held the clock fixed to avoid mission expiration. The tests call the normal append rule before saving and reopening each case. The display column is the actual projection used by the player interface.

| Appended milestones | Stored after append | Oldest stored | Oldest displayed | Newest displayed |
| ---: | ---: | ---: | ---: | ---: |
| 79 | 79 | 001 | 001 | 079 |
| 80 | 80 | 001 | 001 | 080 |
| 81 | 81 | 001 | 002 | 081 |
| 400 | 400 | 001 | 321 | 400 |
| 401 | 301 | 101 | 322 | 401 |

Reload preserves each stored list. In the 81-entry case the opening marker stays in the file but cannot be selected in the log. At 401 it is also gone from the save. The test asserts that the outstanding commission still has instructions and an active deadline after reload. Players can read its brief in **Ship’s papers → Orders** and find its destination in **F11 → Active missions**. Those surfaces load the contract itself. Scrolling the Log never recovers the missing opening marker.

A second visual check reopened synthetic 81- and 401-append saves in the game. J opens the ship’s papers. The left shoulder or left bracket wraps to Log from Ships. Walking down to Close put the scrollbar at its lower stop. The final rows were 002 and 322 respectively. To reproduce the persistence cases, run the five boundary-case tests.

```sh
dotnet test --no-restore --project tests/OnTheAccount.Tests -- --filter-class '*CaptainsLogAuditTests'
```

## Original PC game

An existing GOG capture makes the lower bound **at least three visible events**. In the local recording notes at `telemetry/macos-native/logs/playthrough-batch3a/04-f4-pedia.json`, F4 opens Captain’s Log and shows two town visits and a governor instruction. The session did not accumulate enough log events to fill the original scroll range. F4 is backed by case 4 of the pause dispatcher in the decompilation at `resources/decomp/all.c:259917–259933`. The English label is in the `[PAUSEMENU]` group of `Pak1.FPK / text.ini`.

The English GOG 1.0.2.0 (30927) runtime opened the log with F4 in a fresh Apprentice career after casting off from St. Kitts. The oldest and only displayed entry was a January 1660 visit to St. Kitts. The autosave made at the preceding arrival contained zero records. In existing unmodified GOG career files, the log counts were two for `antigua`, one for `montserrat`, three for `yorkshire` and one for `san-jose-arrival-backup`.

For a controlled viewport stress case, copy the archived `yorkshire` save to a disposable profile and put it in a named load slot. Its career payload follows the file title, 20-byte file header and 128 size-prefixed records. From the career payload, the log begins after `0xd8 + 0x45c00 + 0x1000 + 0x4a00` bytes. The count follows the 28,000-byte log block and `0x200 + 0x100 + 4 + 0x800 + 0xc0` bytes of other state. Fill 999 records with copies of the original three records at their 28-byte stride. Place the St. Kitts visit first, the Montserrat visit in the middle and the governor instruction last, with increasing timestamps. Load normally, open F4 and move the scrollbar from the newest end to the oldest end. The oldest January 1660 St. Kitts entry was reachable from an imported save with exactly 999 stored events. The newest end showed the governor instruction. The synthetic case measures the viewport and serialization path with eligible row types. It does not measure natural accumulation in a long playthrough.

The GOG-backed static listing supports a stronger data-level result:

- **999 retained events.** The append function at `0043a970` starts at log count × 28 bytes, fills an event slot, and increments the count only while it is below 999. At capacity, it writes the event into index 999, then shifts 999 records left using 0x1b51 32-bit copies. The count stays 999 and the newest event is now index 998. The zeroing loop at career initialization clears 7,000 words, or 1,000 slots. See lines 326268–326310 and 417704–417713.
- **A scrollbar for all eligible rows.** The normal F4 dispatch passes mask 0xff. The setup walks from zero through the retained count at stride 28. A record passes its bitmask and signed-byte check before contributing a formatted line and measured height. The viewport creates the scrollbar when that total exceeds its height and renders only rows within the current window. There is no independent last-80 slice in this path. The negative sign bit or omitted flags can hide particular record types, so 999 stored does not itself establish 999 visible in a typical career. See lines 169032–169173 and 169267–169386.
- **Serialization includes the log block and count.** The standard branch at lines 165458–165475 reads or writes 28,000 bytes of log records, alongside the four-byte count at lines 165507–165511. A distinct selector reads or writes 7,168 bytes, or 256 records. The listing alone does not tie that smaller serializer branch to a named retail save version. The stream helpers reach WriteFile and ReadFile at lines 431674–431688 and 266292–266306. This supports persisted history under the standard format. Runtime overflow and save/reload at the limit remain unobserved.
- **Other surfaces.** The shipped readme documents F11 for the Quest Log. The pause menu at `resources/decomp/all.c:336579–336607` exposes active pirate, relative and lost-city map records from dedicated campaign flags independently of the event log. The event overlay at lines 327446–327477 scans a smaller recent slice of the log.

The 999-row import and the static retention limit agree for the tested event types. Natural overflow over many voyages remains unobserved. Steam and GOG executable results are edition-specific.

The stock Load/Save interface wrote the injected case to a fresh slot. Reading the new slot confirmed that it contained all 999 events, with the same first and last records. Reopening that slot again placed the F4 view at the newest end before scrolling.

### Keeping an active lead after the opening visit ages out

Load the original Apprentice `antigua` checkpoint, enter the tavern and speak to the traveller at the back table. In the tested branch, buying the map for 200 gold displayed Jean Lafitte’s treasure southeast of Guadeloupe. Cast off and use F10 to save. The initial Antigua save contained two dispatch records and the saved voyage after the purchase added one port-visit event. The purchase itself added a dedicated map record and no separate Captain’s Log row.

Make a disposable copy of this stock map save, replace only the 28,000-byte event array and its count with the synthetic 999-record history, and load it through the normal slot chooser. That replacement models aging out the opening Antigua visit and leaves the active map state byte-for-byte intact. The recovered ship still showed its active Quests marker and F5 opened the same map, with the same destination and landmarks. The alternate reading surface therefore recovers the active instructions after the associated log context has disappeared. The test models the old-record eviction with a prepared save and exercises quest recovery in the stock interface.
