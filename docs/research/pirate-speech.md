# Pirate speech on September 19

[Issue #161](https://github.com/nicolas-found42/pirates-life/issues/161) · SYT-030

The English Windows GOG game changes its wording on **September 19 in Windows local time**. In a normal Journeyman career the tavern asked “Who would you like to talk to?” on September 18 and “Who would ye like to talk to?” on September 19. The saved game stayed on 24 April 1660. Reopening the tavern gave the same result. After a restart the wording followed the new process's date, even when the save came from the other date.

## 1. Trigger in the shipping build

Use [the pinned GOG executable and English archive](../../compliance/reference/pc.json), version 1.0.2.0 (30927). Addresses below use image base `0x400000`. The two addresses in the audit point inside instructions. Neither identifies the condition that enables the feature.

| Site | What it does |
| --- | --- |
| `0x6bb360` | Initializes the shared formatter. Its table at `0x70db80` registers the text callback at offset 4 and the date callback at offset 12. |
| `0x4ce5c0` | Resolves the effective locale via `0x4f5bd0`. With IDs 6 through 11 inclusive, calls Windows `GetLocalTime` through `0x6c0054`. The comparisons at `0x4ce5e5` and `0x4ce5ed` require month 9 and day 19. Success sets byte `0x8cac15` to 1. No year, rank, campaign date or input condition intervenes. |
| `0x6bafaf` | Operand of the instruction at `0x6bafae` that loads the fourth replacement string during static initialization. The two 32-entry arrays begin at `0x8e9ed8` (search) and `0x8e9e58` (replace). |
| `0x4ce3d0` | Reads the flag and skips the substitution loop when clear. When set, the loop compares and replaces words in a working string. The paired runs exercise slots 13, 14 and 17, counting from zero. |
| `0x4ce53c` | Operand of a push at `0x4ce53b` for one of four prefixes starting at `0x70db98`. After substitution, the prefix path needs at least 32 bytes, an alphanumeric character in the first ten bytes and a wrapping 33× text hash with remainder 0–2 modulo 7. A short label can change a word without gaining a prefix. |

Windows US English (1033) resolves to formatter ID 6. The suffix selector at `0x4f5ef0` also identifies ID 7 as British English and 9 as Canadian English. The separate Canuck setting writes `0x8cac14`. It was left at default. The date branch clears that setting's flag. The numeric bounds do not establish six available language packs. Only US English ran here. A Windows preference without corresponding game resources can fall back to English. To test exclusion, first verify an effective locale outside 6–11 and matching resources, then repeat the paired launches below.

The Steam executable has a different layout. These addresses and results apply to the pinned release. The negative date branch does not clear an already set byte, so the trials used fresh processes. Midnight transitions within a session remain untested. Another flag read at `0x41a51b` occurs during fencing-instructor setup. Its visible effect remains unknown.

## 2. Repeat the paired conversation

1. Use an isolated English installation and a fresh profile per launch. Prepare a port arrival before entering the tavern. Our Incognito save was in Guadeloupe, population 4,200, at tick 22,699. Copy the same file to slot 5 in both profiles. Its SHA-256 was `f92bfcde6c8a395bb11f1820802a0381550f908643583d8b385bfcabc48b2a0a`.
2. Start one process on 18 September 2026 and the other on 19 September 2026 at local noon. We supplied each date with process-local libfaketime in disposable Wine profiles. A separate Win32 probe in each launch environment reported the date and language 1033. Elapsed time ran at ordinary speed with no rate adapter. The host clock, executable and English assets stayed unchanged. Captures were private, muted, hidden and 1600 × 1200.
3. Record the main menu. Load slot 5, choose **Visit the Tavern**, read the prompt, press Escape and repeat. Return to port, choose **Check Status** and press F4 for the Captain’s Log. Use synthetic input and the same sequence on both dates. Repeat with the opposite date's arrival file after a restart.
4. Compare the visible choices and destinations as well as the text. Both runs offered the governor, tavern, merchant, shipwright, plunder division, status and departure in that order. Both reached the tavern twice, returned to the same port and opened the same report and journal. The matched endpoint was the repeatable conversation prompt. We excluded a variable bartender news response.

| Surface | September 18 | September 19 | Control |
| --- | --- | --- | --- |
| Main menu | Change Your System Options | Change Yer System Options | Load A Game still loaded the same save |
| Guadeloupe | Do you… | Do ye… | Same seven actions and population |
| Tavern on both visits | Who would you like to talk to? | Who would ye like to talk to? | Both prompts referenced the Lolita visit |
| Status | Your crew of 40 is | Yer crew of 40 be | Same captain, 40 crew, 100 gold and 3 food |
| March and April visits to Lolita | Ordinary visit line | Both gained “Avast!” | The short Guadeloupe visit stayed ordinary |
| Separate shared save with April immigration | Immigrants are flocking to St. Kitts | “Shiver me timbers!” followed by “Immigrants be flocking to St. Kitts” | Same dated event and destination |

## 3. Display and storage

The shared formatting wrappers call through the table at `0x4f613d`. The tavern uses them around `0x4075fb`. The [journal](log-audit.md) appends structured events at `0x43a970` and formats a port visit from its city parameter at `0x43b8e0`. The same saved events rendered differently. These examples establish display-time conversion.

For a separate persistence check, compare independently generated arrivals and departure quicksaves. Read each active record as seven little-endian 32-bit fields and compare the bytes in order.

- Both arrivals held **eight identical records** (224 bytes) at tick 22,699. The complete arrival files differed. Loading added the current visit, giving nine visible rows.
- The first nine records of both departures matched (252 bytes). The ninth was Guadeloupe, event `0x23`, city 13 at tick 22,699. The later departure at tick 24,240 was six ticks after its counterpart and included a tenth event, a French–Dutch peace. These departures cannot establish equality of the entire world state.

## On the Account

The [options schema](../../game/scripts/Options.cs) and [menu](../../game/scripts/career/MenuSheets.cs) expose text size. We found no global speech switch. The [bartender](../../game/scripts/career/TavernSheets.cs) selects an authored greeting by rank. The [journal](../../game/scripts/career/PapersSheet.cs) displays saved text. This investigation leaves the existing writing, settings and localization scope unchanged.

To repeat the control, prepare a seed 3 Antigua save before asking for advice. Use **Continue → Tavern → Ask the bartender → Introductions** on 4 March 1690. The rank-zero greeting addresses a friend. The choice names Sacha van der Linde and opens a chart preview of Willemstad · Curaçao with a 40-day estimate. Escape back to the tavern and repeat. Return to port, pause and open **Ship’s log**. Restart, set **Text size** to **large** and continue a fresh copy. Both saved port rows, the greeting, advice and chart destination matched. Staging English rank one on another copy changed the greeting to “Evening, Captain.” The trial covers a preview and an assigned rank. It does not exercise setting course or earning promotion.

- `tools/compliance revalidate` checks the pinned files, date branch, formatter, both initializer tables, three observed pairs and four prefix sites. It does not start the PC game.
- `tools/compliance check --issue 161` checks the current advice, serialized state and journal, then repeats the rendered routes and rank control with synthetic keys and dummy audio.
- `python3 -m unittest discover -s tools/compliance_lib -p test_speech.py` exercises malformed tables, a wrong destination, hidden and disabled choices, changed wording and changed saved events.

The historical audit classification remains unverified. The [reachability record](../../compliance/reference/content-reachability.json) carries the new PC result. Automated coverage stays partial because the date comparison and interpretation of the rendered PC events require the separate trials.
