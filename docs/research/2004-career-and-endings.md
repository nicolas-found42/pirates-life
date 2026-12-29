# Careers in the 2004 PC game

The eight Stage 8 audits covered the installed Steam archives and the local executable analysis in `resources/decomp`. This is a static reading. Function addresses identify the inspected build of `all.c` and `img.bin`. Names for data fields are inferred from the branches and their callers. Playback, balance and timing in a running copy were outside this check.

## Captain and crew

- **Signing on.** `0046e300` renders name, experience, skill and era. `0046eb00` handles the three groups of five choices. The table at `00725758` selects one of 25 illustrations by experience and skill. The corresponding signup textures appear in the installed Pak archives. `00471a40` sets the lowest tier's start to 1660. `0046fe30` and `00471e00` use nationality and era when choosing a harbour and supplies.
- **Under sail and in combat.** `00467f90` reduces the difficulty penalty on low speeds for a navigator. `00477cb0` changes the angle for assisted gunnery, the enemy's chance to aim and the enemy reload delay. `0047a040` counts the delay down. `0040c730` uses the wit and charm skill in the audience rules. `004048a0` uses elapsed years and Medicine in a health grade capped at seven.
- **Our rules.** Captains choose Tortuga or the most populous working shipyard under their home flag in 1690. The crew, sloop and purse stay the same. The opening charts use the selected harbour. The national connection grants five standing points. The six independent portraits, five specialties, four difficulties and fixed 25% share follow [our design](../design/game-design.md#22-career-ageing-and-endings). The signup page names the harbour and explains the effects.

## Treasure maps and expeditions

The installed English encyclopedia’s traveller, buried treasure and lost city entries start at archive offsets `0x447d8`, `0x4618a` and `0x4ab2c`. The decoded entries at lines 1978–1981, 2029–2036 and 2277–2281 of `ref/opedia.txt` connect informants, partial clues, named pirate hoards and journeys inland. The map and landmark routines at `004741b0`, `00465db0` and `004920a0` and the recovery path at `0043ffc0` provide the executable cross-check.

Our chart dealer sells four pieces for each of twelve historical rivals. The sketch renders the local coast under the pieces already found. Recognising the site early saves money. Checking a wrong shore costs six hours. The rival may hold a grudge after the crew digs up the cache. [The seed 7 route](../playtests/stage-7.md#hunt-a-rivals-buried-fortune) demonstrates a complete recovery.

## Dividing the plunder and retiring

The English encyclopedia in `Assets/lang0.FPK` starts at archive offset `0xbf0`. Its division entry at `0x4efde` describes the captain's choices at `0x4f710`. The executable resolves a detail that the menu labels alone leave unclear.

1. Town action four in `00410d30` calls `004102a0`. It computes the outgoing captain's cut before the choice. The five levels pay 5%, 10%, 20%, 30% and 50%.
2. Continuing can offer one step up for a haul of at least 10,000 or one step down for less. That branch credits the cut, advances months and prepares the next voyage.
3. Voluntary retirement requires confirmation. Health grade seven forces retirement. Both retirement paths credit the outgoing share and call `00457190` without taking the next voyage's layover.
4. `0043fd70` scores banked savings, land, ranks and accomplishments. `004544e0` prepares category results, a separate difficulty field and an occupation index. `00456dd0` builds a narrative including age, health, residence, companionship and unfinished work. `00457190` also renders individual accomplishments. The ten records stored in `champ.ion` belong to a separate ranking screen.

In *On the Account*, retiring directly pays the final share immediately. Continuing calls the usual refit. A captain can inspect a read-only breakdown from the ending. Seven sources earn fame at the multiplier in force when progress was made. Captures and alliances with distinct historical rivals remain credited even if they end. The calendar closes in 1722. After a refit the crew can suggest a single difficulty step based on its actual share against expectations. The final account describes a life ashore. The title screen lists the twelve highest scores from independent retirement records. Reopening a finished save leaves its record and playable backup intact.

## Reports and upheavals

- **The fleet.** `00460480` checks for an existing fleet. `00415730` creates three or four vessels with staggered departures. `004157c0` advances a shared route through eligible Spanish ports. The route table at `00722a10` includes Havana and Europe. The encyclopedia's Havana entry at archive offset `0x5c32` describes the Florida passage.
- **Witnesses.** `00406f60` checks proximity to the fleet's destination before a tavern witness reveals the voyage. It marks the ships and appends log type `0x40` via `0043a970`. This stores the time the captain learned the news. `0043b8e0` and `0043aa10` format the destination. The dated chronicle here gives all captains access to time-sensitive reports, with recent local leads in relevant taverns.
- **Town and crown.** The encyclopedia records the Port Royal disaster at archive offset `0x9a42`. The town simulation in `00460480` handles shocks such as migration, disease and raids. In `0044d2e0` a governor's passage affects the town economy and a missionary's passage can improve standing. The inspected branches do not establish fixed dates for three playable historical events.

The staged disasters and royal proclamation in [§14](../design/game-design.md#14-living-world) are our scenarios. Our silver convoys draw on existing Spanish merchants and warships in odd years, with course reports from local taverns and the player’s lookout. In 1715 they gather early at Havana. The fleet has two lots of 6,000 pesos. A simulated transport receives its lot on departure. Only the unassigned lots and silver still aboard transports lost to the storm become available for salvage.

- [USGS earthquake history for 7 June](https://earthquake.usgs.gov/learn/today/index.php?day=7&month=6&submit=View+Date) dates the Port Royal shock to 1692.
- [NOAA on the 1715 fleet](https://www.aoml.noaa.gov/es/hurricane_blog/300th-anniversary-of-spanish-silver-fleets-fatal-encounter-with-a-hurricane/) dates the storm to 31 July. For play on the existing chart, displaced debris reaches Cay Sal Bank. This is a fictional recovery site.
- [The London Gazette, issue 5573, page 1](https://www.thegazette.co.uk/London/issue/5573/page/1/data.pdf#page=1) dates the proclamation to 5 September 1717 and permits surrender through 5 September 1718, inclusive.

## Sound

`00499810` reads sound classes, loop flags and taper settings. `0052f700` can adjust an existing stream or fade between streams. On the retirement branch at `004576f0` the queued command carries index 7 through `004a1b37` and `004a08b0` to the music selector. The installed `audio2dscripts.csv` maps that index to looping town music. The separate fame cue at index 65 is requested in a promotion branch at `0040c730`. A request does not establish what was audible.

Our [score](../audio.md) uses an original, finite retirement cue so reading at leisure never restarts it. Only playback logic, filenames and metadata informed the comparison.
