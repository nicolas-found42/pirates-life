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

A second visual check reopened a synthetic 81-record save in the game. J opens the ship’s papers. The left shoulder or left bracket wraps to Log from Ships. Walking down to Close put the scrollbar at its lower stop with milestone 002 as the final row. To reproduce the persistence cases, run the five boundary-case tests.

```sh
dotnet test --no-restore --project tests/OnTheAccount.Tests -- --filter-class '*CaptainsLogAuditTests'
```

## Original PC game

An existing GOG capture makes the lower bound **at least three visible events**. In the local recording notes at `telemetry/macos-native/logs/playthrough-batch3a/04-f4-pedia.json`, F4 opens Captain’s Log and shows two town visits and a governor instruction. The session did not accumulate enough log events to fill the original scroll range. F4 is backed by case 4 of the pause dispatcher in the decompilation at `resources/decomp/all.c:259917–259933`. The English label is in the `[PAUSEMENU]` group of `Pak1.FPK / text.ini`.

The GOG-backed static listing supports a stronger data-level result:

- **999 retained events.** The append function at `0043a970` starts at log count × 28 bytes, fills an event slot, and increments the count only while it is below 999. At capacity, it writes the event into index 999, then shifts 999 records left using 0x1b51 32-bit copies. The count stays 999 and the newest event is now index 998. The zeroing loop at career initialization clears 7,000 words, or 1,000 slots. See lines 326268–326310 and 417704–417713.
- **A scrollbar for all eligible rows.** The normal F4 dispatch passes mask 0xff. The setup walks from zero through the retained count at stride 28. A record passes its bitmask and signed-byte check before contributing a formatted line and measured height. The viewport creates the scrollbar when that total exceeds its height and renders only rows within the current window. There is no independent last-80 slice in this path. The negative sign bit or omitted flags can hide particular record types, so 999 stored does not itself establish 999 visible in a typical career. See lines 169032–169173 and 169267–169386.
- **Serialization includes the log block and count.** The standard branch at lines 165458–165475 reads or writes 28,000 bytes of log records, alongside the four-byte count at lines 165507–165511. A distinct selector reads or writes 7,168 bytes, or 256 records. The listing alone does not tie that smaller serializer branch to a named retail save version. The stream helpers reach WriteFile and ReadFile at lines 431674–431688 and 266292–266306. This supports persisted history under the standard format. Runtime overflow and save/reload at the limit remain unobserved.
- **Other surfaces.** Evidence under `resources/decomp/all.c:327446–327477` suggests the event overlay scans a smaller recent slice of the log and therefore does not establish independent mission recovery. The 1660 capture contains a governor encouragement, rather than a verified active contract whose first log entry later aged out. Existing reference saves and recordings did not establish that old-active-contract behavior.

The static result applies to the inspected local listing associated with the offline GOG data, while the three visible events are from the GOG capture. Steam and GOG executables were different in the parent audit. A longer stock-session test should count the event type, confirm overflow with numbered events and then reopen from an ordinary named save at each boundary. The remaining original UI maximum and whether an active lead outlives its introductory narrative are unresolved.
