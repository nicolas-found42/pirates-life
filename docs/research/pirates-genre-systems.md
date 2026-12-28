# Pirates!-genre systems: reference research

Research date: 28 December 2026. Purpose: understand the *systems* of Sid Meier's Pirates! (2004 and 1987) well enough to design an original age-of-sail game at comparable depth.

**How to read this file**

- Everything is described in our own words. No in-game text, art or music is reproduced. Fictional characters are referred to by the role they play.
- Every citation is a link. A source key ending in **`·c`** is **community-derived** (player guides, wiki tests, disassembly), not confirmed by the developer. Keys without it are the official manuals, developer or store pages, press reviews, reference works, repositories or official docs.
- **Unverified** = no source confirms it. **Conflict** = sources disagree; both are given. **Inference** = our reading, not a sourced fact.
- "2004" means the PC version, patch 1.0.2, unless stated. Section 15 covers other versions.
- Main sources: 2004 manual [M04](https://store.steampowered.com/manual/3920); 1987 IBM manual [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt); Sashanan's 2004 strategy guide [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143); a rank-system disassembly write-up [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk); the fan wiki (several pages). Full list at the end.

**Contents:** [1 Core loop](#1-core-loop-on-one-page) · [2 Career](#2-career-structure) · [3 World](#3-world) · [4 Sailing](#4-sailing) · [5 Ships](#5-ships) · [6 Naval combat](#6-naval-combat) · [7 Crew](#7-crew) · [8 Economy](#8-economy) · [9 Diplomacy](#9-diplomacy) · [10 Quests](#10-missions-and-quests) · [11 Romance](#11-romance-as-a-system) · [12 Excluded minigames: dependency map](#12-the-three-excluded-minigames-what-depends-on-them) · [13 Sneaking and minor activities](#13-sneaking-and-other-minor-activities) · [14 UI](#14-ui-and-information-design) · [15 Versions](#15-version-differences) · [16 Weaknesses](#16-known-weaknesses) · [17 Genre gaps](#17-genre-gaps-candidate-features) · [18 Godot](#18-godot-feasibility) · [19 Open questions](#19-open-questions-and-unverified-items) · [Sources](#sources)

---

## 1. Core loop on one page

**Minute to minute:** sail the map → spot a ship or port → decide whether to engage → resolve it in a short action scene → take gold, goods, crew, ships or information → carry them to a port that will accept you.

**Voyage (typically a few game years):** gather a crew → raid while gold per head stays ahead of the crew's rising expectations → divide the plunder → restart with one ship and a small crew [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

**Career (about 24 game years by default):** turn voyages into permanent fame (wealth, rank, rivals, treasures, relatives, lost cities, marriage, revenge) before age closes the door on new voyages [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

**Why it holds together.** Each system's output is another system's input:

| System | Takes in | Gives out |
|---|---|---|
| Sailing | Wind, ship, fleet, season | Time spent, contact with ships and ports |
| Naval combat | Ship, guns, crew, morale | Prizes, gold, damage, losses, reputation changes |
| Crew | Gold per head, months at sea, food | Reload speed, boarding strength, recruiting, mutiny risk |
| Economy | Prizes, town size and wealth | Gold (which is also morale), repairs, upgrades |
| Diplomacy | Who you attack or help | Port access, promotions, land, discounts, hunters |
| World simulation | NPC ships arriving or being stopped | Town wealth, population, garrison, ownership, wars |
| Information (tavern, governors, romance) | Port visits, rank, money | Targets, map pieces, villain sightings |
| Time and age | Everything above | Pressure to divide plunder, slower fencing, retirement |

**Four structural ideas worth keeping in view**

1. **One currency does several jobs.** The gold in the hold is score, upgrade money and crew morale at once. The community-derived morale formula uses total gold aboard, crew size and months at sea (section 7) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
2. **World changes travel on ships.** Governors, immigrants, payroll, invasion forces and peace treaties are visible vessels. The change happens only if the ship arrives, so interception and escort *are* the political game (section 3) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
3. **Short scenes joined by travel.** Meier has described the original as built like a film: high points linked by quick travel, driven by menus [VGHH](https://gamehistory.org/ep-8-sid-meiers-episode-of-the-video-game-history-hour). Soren Johnson's summary of Meier's design lessons credits the game with keeping its minigames to a few minutes so that attention stays on the larger game [SOREN](https://gamedeveloper.com/game-platforms/analysis-sid-meier-s-key-design-lessons).
4. **Failure costs time, not the save.** Defeat means prison or marooning, lost loot and lost months, never death [M04](https://store.steampowered.com/manual/3920). Time is the real resource.

The weak side of the same design: a small set of action scenes carries almost every reward, so repetition is the most common complaint (section 16).

---

## 2. Career structure

### Start options (2004)

| Choice | Options | What it changes |
|---|---|---|
| Era | 1600, 1620, 1640, 1660 (default), 1680 | Balance of power, town ownership, available ships [M04](https://store.steampowered.com/manual/3920) |
| Nation | English, French, Dutch, Spanish | Starting port, first letter of marque, starting ship [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Difficulty | Apprentice, Journeyman, Adventurer, Rogue, Swashbuckler | See below |
| Skill | Fencing, Gunnery, Navigation, Medicine, Wit & Charm | One permanent advantage [M04](https://store.steampowered.com/manual/3920) |

- The first game after installation skips these choices: Apprentice, 1660, Fencing [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- You start at 18 with 40 crew, just outside a friendly port [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Early eras are Spanish-dominated. Later ones have more non-Spanish colonies and more traffic [M04](https://store.steampowered.com/manual/3920) [WP87](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!).

Starting ships by era [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143):

| Era | Dutch | English | French | Spanish |
|---|---|---|---|---|
| 1600 | Fluyt | Merchantman | Sloop | Pinnace |
| 1620 | Brig | Brigantine | Barque | Pinnace |
| 1640 | Brigantine | Sloop | Pinnace | Mail Runner |
| 1660 | Sloop | Sloop | Sloop | Sloop |
| 1680 | Sloop of War | Sloop of War | Brigantine | Fast Galleon |

### Difficulty

| Level | Captain's share [M04](https://store.steampowered.com/manual/3920) | Player speed vs enemies [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
|---|---|---|
| Apprentice | 5% | Player +2 knots |
| Journeyman | 10% | Player +1 knot |
| Adventurer | 20% | Even |
| Rogue | 30% | Enemies +1 knot |
| Swashbuckler | 50% | Enemies +2 knots |

It also scales cannon damage both ways, enemy duelling speed, dance complexity, number of town guards, escort size, map pieces needed, item prices, crew losses, reputation penalties, wind variability and how quickly town information goes stale [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Difficulty can be changed only when dividing plunder [M04](https://store.steampowered.com/manual/3920). **Design note:** the higher share rewards players for raising difficulty mid-career.

### Time

| Activity | Clock |
|---|---|
| Sailing or marching | A day every few seconds [M04](https://store.steampowered.com/manual/3920) |
| Naval battle | A day takes several minutes [M04](https://store.steampowered.com/manual/3920) |
| Duels, land battles, menus, towns | Stopped [M04](https://store.steampowered.com/manual/3920); a port visit costs about a week [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Sacking a town | About 7 days [RAID·c](https://sidmeierspirates.fandom.com/wiki/Raid) |
| Dividing plunder and refitting | About 6 months [M04](https://store.steampowered.com/manual/3920); **conflict:** about 7 [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Prison or marooning | 3–12 months, about 6 on average; a successful escape halves it [M04](https://store.steampowered.com/manual/3920) |

### Ageing and health

Community-derived model [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143): health drops one step every 3 years.

| Health | Excellent | Fine | Good | Fair | Poor (2 steps) | Failing (2 steps) | No new voyages |
|---|---|---|---|---|---|---|---|
| Age | 18 | 21 | 24 | 27 | 30, 33 | 36, 39 | 42 |

- The Medicine skill and two health items each stretch every step by 6 months, moving the limit from 42 up to 54 [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- The practical effect is slower sword fighting. Injury, prison and starvation do not affect health [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- **Conflict:** the manual describes checks at certain ages (30, 35, 40, 50) that make one activity at a time a little harder, including duelling, dancing and recruiting [M04](https://store.steampowered.com/manual/3920). The guide reports only fencing [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- You are never forced ashore while a voyage is still running. The limit applies when you divide the plunder, so a voyage that is never divided can continue indefinitely [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). See section 16.

### Ending a voyage

1. Divide the plunder in any town or pirate haven [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
2. You keep only the flagship, so other ships should be sold first. A new crew of 40 signs on [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
3. Of your share, 90% goes to a retirement fund that counts for score and 10% becomes starting cash [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
4. The crew's opinion of its share affects later recruiting [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
5. The world barely moves during the gap: wars and bounties can shift, towns do not [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Retirement and score

Fame is capped at 126 [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [FAME·c](https://sidmeierspirates.fandom.com/wiki/Fame):

| Source | Max | How |
|---|---|---|
| Rank | 32 | 1 per promotion, 8 ranks × 4 nations |
| Wealth | 24 | Gold and land combined |
| Lost relatives | 16 | 4 × 4 |
| Lost cities | 16 | 4 × 4 |
| Romance | 10 | By partner and stage reached |
| Main villain | 10 | 2 per hideout map piece, 2 for the final defeat |
| Rival pirates | 9 | 1 each |
| Buried treasures | 9 | 1 each |

**Conflict on wealth:** the wiki suggests 1 point per 5,000 gold and says about 22,000 acres fills the category, marking this unconfirmed [FAME·c](https://sidmeierspirates.fandom.com/wiki/Fame). The guide says the formula is unknown, later points cost more, and about 30,000 acres fills it [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

The final screen maps fame to a job on a ladder of 19, from pickpocket (0) through innkeeper (38–44) and surgeon (70–78) to governor (103–126) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [RETIRE·c](https://sidmeierspirates.fandom.com/wiki/Retirement_Job). In 2004, age at retirement no longer counts against the score, unlike the earlier games [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

---

## 3. World

### Map

- One continuous Caribbean: Vera Cruz in the west to Trinidad and Barbados in the east, Florida in the north to Panama in the south [M04](https://store.steampowered.com/manual/3920).
- About 38 named ports are in the manual's gazetteer. Positions and starting ownership are historical per era. Smaller settlements and landmarks are placed differently each game [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- The player can beach a ship anywhere and march inland. Landmarks appear only near points of interest, which turns them into navigation clues [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Town attributes

| Attribute | Values | Drives |
|---|---|---|
| Population | Hundreds to thousands | Goods stocked, recruits, plunder |
| Wealth | Poor, Modest, Prosperous, Wealthy (relative to size) | Prices, merchant gold, plunder; richer towns yield *fewer* recruits [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Garrison | Soldiers | Attack difficulty; under 100 there is no land battle [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Nation | One of four | Access, law, promotions |
| Local attitude | Hidden per-town points | Promotions, whether the fort fires [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk) |
| Shipwright specialty | One upgrade per port, random per game | Upgrade shopping trips [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Governor's daughter | Plain, attractive, beautiful | Romance rewards [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |

The manual combines size, wealth and defence into eight archetypes [M04](https://store.steampowered.com/manual/3920):

| | Rich, strong | Rich, weak | Poor, strong | Poor, weak |
|---|---|---|---|---|
| **Large** | Capital | Port | Town | Colony |
| **Small** | Trading post | Village | Stronghold | Outpost |

### Settlement types

| Type | Who you meet | Services | Notes |
|---|---|---|---|
| Colonial port | Governor, bartender, merchant, shipwright | All | Can be sacked and change nation |
| Settlement | Mayor | Trade, missions | Sends out governors, settlers and troops; always falls to invasion |
| Jesuit mission | Abbot | Trade, amnesty, escorts | Free lead on a villain |
| Pirate haven | Pirate captain | Recruits, repairs, dividing plunder | Can be incited to raid a nation; open to you when no one else is |
| Indian village | Chief | Trade | Can be incited to raid with canoes |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Relations with pirates, Jesuits and Indians look like systems but are not implemented; they are always friendly and the related items do nothing [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Cut content found in the executable includes plague, relic escorts and towns collapsing into settlements [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk).

### How the world changes: ships as messages

This is the most reusable idea in the design. Each NPC ship has a visible mission, origin and destination. Results on arrival or interception [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143):

| Ship mission | If it arrives | If stopped |
|---|---|---|
| Merchant | Wealth up at both ends | Source port poorer |
| Smuggler | Destination benefits | Good cargo, better odds of a specialist |
| New governor | Wealth jumps a step | Gold; a reputation loss if you had agreed to escort them |
| Immigrants | Population up, by as much as 2,000 | Best odds of a specialist |
| Seedlings (escort only) | Wealth up | Mission failed |
| Troops | Garrison up | Garrison stays thin |
| Payroll | Garrison up | 2,000–3,000 gold, sometimes more |
| Grain | No lasting effect noted | Food |
| Treasure ship | Leaves the region | 1,000–3,000 gold plus luxuries and spice |
| Raider | Blockades; lowers wealth, population and garrison | Town protected |
| Invasion force | Town changes hands, or the garrison shrinks | Town protected |
| Pirate raid | Wealth falls on success, garrison on failure | All four nations pleased |
| Indian raid | Population falls on success, garrison on failure | All four nations pleased |
| Treaty, ultimatum or amnesty | Peace, war, or a bounty lifted | Politics unchanged |
| New warship | Joins the nation's patrols; more appear when a nation is harassed | Prize with full guns and few crew |
| Pirate hunter | Chases you while a bounty stands; gives up if you enter a friendly port | Prize |

- Plundered towns recover as traders and governors reach them, so the map does not stay drained [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Every two years a three-ship Spanish treasure fleet collects gold along the Main, from Trinidad to Puerto Bello and Havana, then leaves for Europe. It is worth more the later you catch it: about 1,000 gold a ship early, 3,000 or more after Havana [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Wars, alliances and peace shift through these envoys and at the start of a voyage [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). In 1987, changes were random events with no visible cause, and the player could not prevent them [WP87](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!).

---

## 4. Sailing

### Wind

- The prevailing wind blows toward the west, so eastward trips are slow [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- On Apprentice it always blows due west. Variation grows with difficulty; on Swashbuckler it can occasionally come from north or south [WIND·c](https://sidmeierspirates.fandom.com/wiki/Wind).
- Observed strength: 2–5 knots poor, 6–8 average, up to 20 in a storm [WIND·c](https://sidmeierspirates.fandom.com/wiki/Wind).
- White clouds are gusts to ride. Dark storms give speed at the edges but damage sails and hull closer in. Hurricane season is June to November [M04](https://store.steampowered.com/manual/3920).

### Points of sail

Headings snap to 22.5° steps, giving nine points between running and straight upwind [BSP·c](https://sidmeierspirates.fandom.com/wiki/Best_Sailing_Point) [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat):

| Angle off the wind's direction of travel | Name | Abbreviation in section 5 |
|---|---|---|
| 0° | Running before the wind | RBW |
| 22.5° | Running broad reach | RBR |
| 45° | Broad reach | BR |
| 67.5° | Broad beam reach | BBR |
| 90° | Beam reach | — |
| 112.5°–157.5° | Close-hauled range | — |
| 180° | Into the eye of the wind | RIW in the manual |

- Small fore-and-aft vessels point higher; square-riggers are fastest with the wind behind them [M04](https://store.steampowered.com/manual/3920) [BSP·c](https://sidmeierspirates.fandom.com/wiki/Best_Sailing_Point).
- On the map no ship is ever stopped by the wind, only slowed. In battle a large ship can stall [WIND·c](https://sidmeierspirates.fandom.com/wiki/Wind).
- Reported peaks: Frigate class about 25 knots in a storm at running broad reach; Pinnace class about 20 in ideal conditions [FRIGC·c](https://sidmeierspirates.fandom.com/wiki/Frigate_Class) [BBRW·c](https://sidmeierspirates.fandom.com/wiki/Broad_Beam_Reach). No official table of speeds in knots was found.

### Other sailing rules

| Rule | Detail |
|---|---|
| Sail states | Full or reefed. Reefed is slower but turns tighter and takes less sail damage [M04](https://store.steampowered.com/manual/3920) |
| Shoals | 1987: deep-draught ships could be wrecked; pinnaces and sloops were immune [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt). 2004: shoals cause damage in battle [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Food | Eaten according to crew size and shown as months remaining. Running out crashes morale [M04](https://store.steampowered.com/manual/3920). A Cooper halves use [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Fleet speed | **Conflict:** close to the flagship's speed, less any undermanned ships [M04](https://store.steampowered.com/manual/3920); or the speed of the slowest ship [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Night | Harder to see; easier to break off a battle [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Navigation (1987 only) | Latitude from a sun sight with an astrolabe, longitude by dead reckoning, position checked against a paper map [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt). Removed in 2004 [M04](https://store.steampowered.com/manual/3920) |

**Design note:** wind plus map shape creates a one-way world. It gives ship choice meaning (a sloop goes anywhere, a frigate goes west), but it is also a leading complaint (section 16). The Xbox and PSP versions shrank the map and the iPad version added quick travel, which both ease it [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [PG](https://pocketgamer.com/sid-meiers-pirates/review-5848).

---

## 5. Ships

### 2004 roster: 9 classes × 3 sizes

Stats from the manual's table [M04](https://store.steampowered.com/manual/3920). "Min crew" is manual / guide [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Max crew is before the hammock upgrade.

| Class | Ship | Turning | Min crew | Max crew | Guns | Cargo (t) | Speed | Best point |
|---|---|---|---|---|---|---|---|---|
| Pinnace | War Canoe¹ | Very tight | 6/6 | 50 | 8 | 20 | Very fast | BBR |
| | Pinnace | Very tight | 6/6 | 60 | 10 | 25 | Very fast | BBR |
| | Mail Runner | Very tight | 6/8 | 80 | 12 | 30 | Very fast | BBR |
| Sloop | Sloop | Tight | 8/8 | 75 | 12 | 40 | Fast | BBR, BR |
| | Sloop of War | Tight | 8/10 | 100 | 16 | 50 | Fast | BBR, BR |
| | Royal Sloop | Tight | 8/12 | 125 | 20 | 60 | Fast | BBR, BR |
| Brig² | Brigantine | Tight | 12/12 | 125 | 20 | 60 | Medium | BBR, BR, RBR, RIW³ |
| | Brig | Tight | 12/14 | 150 | 24 | 70 | Medium | as above |
| | Brig of War | Tight | 12/18 | 200 | 32 | 80 | Medium | as above |
| Barque | Coastal Barque | Tight | 10/10 | 75 | 12 | 60 | Slow | BBR, BR |
| | Barque | Tight | 10/12 | 100 | 16 | 70 | Slow | BBR, BR |
| | Ocean Barque | Tight | 10/14 | 125 | 16 | 80 | Slow | BBR, BR |
| Fluyt | Fluyt | Wide | 12/12 | 50 | 8 | 80 | Very slow | RBR, RBW |
| | Large Fluyt | Wide | 12/14 | 75 | 12 | 100 | Very slow | RBR, RBW |
| | West Indiaman | Very wide | 12/18 | 100 | 16 | 120 | Very slow | RBR, RBW |
| Merchantman | Merchantman | Very wide | 16/16 | 125 | 16 | 100 | Slow | BR, RBR, RBW |
| | Large Merchantman | Very wide | 16/20 | 125 | 20 | 120 | Slow | BR, RBR, RBW |
| | East Indiaman | Very wide | 16/24 | 150 | 20 | 140 | Slow | BR, RBR, RBW |
| Frigate | Frigate | Wide | 16/16 | 200 | 32 | 80 | Fast | BR, RBR, RBW |
| | Large Frigate | Wide | 16/20 | 250 | 40 | 90 | Fast | BR, RBR, RBW |
| | Ship of the Line | Wide | 16/24 | 300 | 48 | 100 | Fast | BR, RBR, RBW |
| Combat galleon | Fast Galleon | Wide | 16/16 | 160 | 24 | 80 | Slow | BR, RBR, RBW |
| | War Galleon | Wide | 16/20 | 200 | 32 | 90 | Slow | BR, RBR, RBW |
| | Flag Galleon | Wide | 16/24 | 250 | 40 | 100 | Slow | BR, RBR, RBW |
| Merchant galleon | Trade Galleon | Very wide | 16/16 | 100 | 20 | 120 | Very slow | RBR, RBW |
| | Royal Galleon | Very wide | 16/20 | 150 | 32 | 130 | Very slow | RBR, RBW |
| | Treasure Galleon | Very wide | 16/24 | 200 | 40 | 140 | Very slow | RBR, RBW |

¹ The manual's table prints "Tartane" for the row that matches the War Canoe in game. ² **Conflict:** the guide and IGN's ship list rate the Brig class's turning as medium [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [IGNS](https://ign.com/articles/2005/07/21/sid-meiers-pirates-ship-list-635623). ³ The table prints RIW ("running into the wind"); it looks like an error, but we could not confirm it.

**Hull strength is hidden.** The game never shows it. Community testing finds it rises with ship size, but no numbers were found [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability).

### Roles

| Class | Role in the design |
|---|---|
| Pinnace | Agility specialist; board fast and avoid the gunfight |
| Sloop | The practical flagship for most players; good in every wind |
| Brig | All-rounder that can fight anything |
| Barque | Small trader that keeps some handling |
| Fluyt, Merchantman, Merchant galleon | Prey, cargo haulers and resale value |
| Frigate | Top predator downwind; rare |
| Combat galleon | Spanish heavies and villain flagships |

Within a class the three sizes share a model, best point of sail, resale price and upgrade price. They differ in capacity, speed and turning [SHIPC·c](https://sidmeierspirates.fandom.com/wiki/Ship_Class). Spain uses galleons, the Dutch fluyts, the English and French merchantmen; canoes are Indian-only [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [SHIPC·c](https://sidmeierspirates.fandom.com/wiki/Ship_Class). **Design note:** three sizes per hull is a cheap way to triple a roster.

### Fleet rules

- Up to 8 ships on PC, 5 on Xbox and PSP. Only the flagship fights, and it can be swapped before a battle [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Every ship first receives its minimum crew; everyone else goes to the flagship. Damage raises a ship's minimum crew [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). A big or battered fleet therefore weakens the flagship.
- Undermanned ships sail and reload more slowly but can still fire every gun [M04](https://store.steampowered.com/manual/3920).

### Upgrades [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat)

| Upgrade | Effect |
|---|---|
| Copper plating | Tighter turning |
| Cotton sails | More speed |
| Triple hammocks | +50% crew capacity |
| Iron scantlings | Tougher hull |
| Fine-grain powder | About 30% more range |
| Bronze cannon | Better accuracy, slight auto-aim |
| Chain shot, Grape shot | Unlock those ammunition types (the starting ship has both) |

Each shipwright offers one upgrade, assigned at random per game. Bartenders hint at where to find them [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Damage, repair, sale

- Repair happens in port. A Carpenter or Sailmaker removes 25% of the *remaining* hull or sail damage each month [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Selling captured ships is steady income. The wiki lists base prices such as 600 gold for a Large Frigate and 225 for a Mail Runner [LFRIG·c](https://sidmeierspirates.fandom.com/wiki/Large_Frigate) [MAILR·c](https://sidmeierspirates.fandom.com/wiki/Mail_Runner); upgrades raise the price, up to about 1,800 for a large, fully upgraded one, and repair costs are deducted [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

---

## 6. Naval combat

### Flow

1. In 2004 only the player starts a battle, though hostile ships can chase and fire on the map [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29).
2. The battle opens with both ships in the same relative positions, wind and coastline as on the map, so the approach is already tactical [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat).
3. Real-time control of one ship: steer, set or reef sails, choose ammunition, fire.
4. It ends by boarding, surrender, sinking or separation, and returns you to the same spot.

At most one other ship joins, either an escort or a second attacker [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Guns and ammunition

Broadside only; guns are split evenly between the two sides [M04](https://store.steampowered.com/manual/3920).

| Shot | Range | Mostly damages |
|---|---|---|
| Round | Longest | Hull and guns; some sails and crew |
| Chain | Medium | Sails |
| Grape | Shortest | Crew |

- **Reload** depends on gun crew, morale, the Gunner specialist (about twice as fast) and the Gunnery skill. It pauses while sails are being changed [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat). Ideal crew is roughly the ship's minimum plus 3 men per gun [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Each ball that hits damages one component: hull, sails, crew or guns [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat). Raking fire along the length does more [M04](https://store.steampowered.com/manual/3920).
- The player can fire with some guns loaded. Enemies wait for a full broadside [NAVC·c](https://sidmeierspirates.fandom.com/wiki/Naval_Combat).

### Damage states

| Component | Effect |
|---|---|
| Hull | No handling penalty until it fails; then the ship sinks and its loot is lost [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Sails | Speed falls steadily; at total loss the ship stops and normally surrenders [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Crew | Slower reload, weaker boarding |
| Guns | Fewer shots |

### How fights end

| Outcome | Trigger | Result |
|---|---|---|
| Surrender without a duel | Enemy dismasted, or knows it can neither win nor escape | Prize taken; no sword fight. Main villains and escorts never surrender [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Boarding | Contact between hulls | Sword fight decides it (section 12) |
| Sinking | Hull destroyed | Reputation counts, loot does not [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Escape | Enough distance; easier at night | An enemy you damaged still counts for reputation [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Player's ship sunk | Hull destroyed | Move to another ship, or be marooned if it was the last [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |

**Enemy behaviour** [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143): more guns → stands off; larger crew → tries to board; outmatched → runs; hopeless → strikes its colours. This is a compact, readable AI rule set.

**Dominant tactic:** chain shot to stop the target, grape to thin the crew, then board. It works even on villains [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

**1987 differences:** encounters appeared as text choices (investigate, hail, attack or flee), damage was one combined track, and a ship needed 8 men to sail and 4 per gun to fire [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt) [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability).

---
## 7. Crew

### Recruiting

| Source | Notes |
|---|---|
| Taverns and pirate havens | More men in larger towns, *fewer* in richer ones; needs time to refill after each visit [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Captured ships | Survivors may join, depending on your crew's size and mood [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Men in the water | Pick them up in battle; about half stay [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |

Also raised by rank (Captain, then Baron), current morale and how well the last division paid [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Morale

Five states: very happy, happy, content, unhappy, mutinous.

**Formula (community-derived)** [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). The minimum gold aboard needed to hold a morale level:

`G = R × (20 + C − 19K) × M − 500`, where `R = int((T − D) / 2)² − 4I`, capped at 999

| Symbol | Meaning |
|---|---|
| G | Gold aboard |
| C | Crew size |
| K | 1 with a Cook, otherwise 0 |
| M | 1 unhappy, 2 content, 3 happy, 4 very happy |
| T | Months since the voyage began |
| D | 4 on Apprentice down to 0 on Swashbuckler |
| I | Musical instruments: 0, 1 or 2 |

What it means:

- Expectations grow with the *square* of time, then stop at 64–68 months. After that, about 1,000 gold per man prevents mutiny forever, and 2,000, 3,000 and 4,000 hold the next levels [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Losing men in battle *raises* morale, because the same gold covers fewer people [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- The crew ignores how large the captain's share is [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Big crews win battles and take towns but become unhappy sooner. This is the main tension in the voyage.

| State | Consequences |
|---|---|
| Unhappy | Slower reloading and sail changes, weaker boarding, fewer recruits [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Mutinous | Men desert in port; a ship in the fleet may be stolen, though you can chase it [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [MUT·c](https://sidmeierspirates.fandom.com/wiki/Mutiny) |
| Starving | Morale collapses [M04](https://store.steampowered.com/manual/3920) |

### Pay

Gold is shared only when the plunder is divided. There are no wages. The captain's cut is set by difficulty (section 2). In 1987 officers also took shares and backers took 10% [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt).

### Specialists

Found mostly on captured ships (immigrant ships and smugglers have the best odds) or gained all at once from the main villain's defeat. They stay for life [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

| Specialist | Effect [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
|---|---|
| Carpenter | Repairs 25% of remaining hull damage monthly |
| Sailmaker | Repairs 25% of remaining sail damage monthly |
| Cooper | Halves food use |
| Cook | Crew counts as 19 fewer men for morale |
| Gunner | Reloads about twice as fast |
| Navigator | Faster ships on the map and in battle (amount unknown) |
| Surgeon | Halves permanent losses |
| Quartermaster | Meant to help discipline; no measurable effect |

**Conflict inside the manual:** one passage credits the Cook with making food last longer, while its specialist list gives that job to the Cooper [M04](https://store.steampowered.com/manual/3920). The guide supports the Cooper [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

**Design note:** specialists are collectibles with no personality, cost or loyalty. Section 17 lists ways other games go further.

---

## 8. Economy

### Goods

| Good | Typical price per ton [CARGO·c](https://sidmeierspirates.fandom.com/wiki/Cargo) | Notes |
|---|---|---|
| Cannon | 0–2 | Also equipment; cannot usually be bought |
| Food | 2–5 | Also the crew's supplies |
| Sugar | 3–6 | Sells in smaller towns |
| Goods | 5–10 | Sells in smaller towns |
| Spice | 7–20 | Best in large, rich ports; 40–50 reported at Panama [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Luxuries | 10–30 | Best in large, rich ports |

The wiki marks these figures as approximate. The exact price formula is **unverified**.

### Rules

- Prices follow a town's size and wealth, and trade ships change that wealth, so the player's raids feed back into prices [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- A merchant's gold and stock are limited. Colonel and Marquis ranks raise both [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Merchant gold resets when you leave and re-enter, at the cost of a week. Players use this to unload any amount of cargo [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- Honest trade works but pays less than raiding, and most players only ever sell [CARGO·c](https://sidmeierspirates.fandom.com/wiki/Cargo).
- Spanish law forbids foreign trade. Poor Spanish towns ignore it and rich ones enforce it, so successful smuggling can make a town rich enough to shut you out [M04](https://store.steampowered.com/manual/3920). Disguise items improve the odds slightly [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Where gold comes from

| Source | Typical yield [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
|---|---|
| Ordinary merchant | Hundreds, plus cargo |
| Treasure ship | 1,000–3,000 |
| Payroll ship | 2,000–3,000, up to about 6,000 |
| Selling a captured ship | 10 to about 1,800 |
| Town plunder | 5,000–8,000; 10,000 or more from the richest |
| Fugitive | 1,000–5,000 |
| Buried treasure | 2,000–10,000 |
| Rival pirate's hold | 10% of their career plunder; 12,000–30,000 for the top one, more very late |
| Villain ships | 2,000, 3,000 or 5,000 by rank of villain |
| Lost city | 50,000 |
| Main villain's hideout | 100,000 |

**Money sinks:** repairs, upgrades, items, food, traveller tips, bribes, maps. They run out in mid-game, after which gold is mostly score and morale (inference from [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) and [EURO](https://eurogamer.net/r-pirates-pc)).

---

## 9. Diplomacy

### Standing

There are two hidden layers [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk):

- **Nation points** for each of the four powers. Never below zero.
- **Town points** for each port. Can go negative. Each month three random towns drift one point toward zero. A few towns are hard-coded: several large Spanish ports reset to zero or below every month, while one port always forgives you.

Promotion happens when you visit a governor and nation points + town points reach the next threshold. The log shows small or large flags beside events, so players see the direction but not the number [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

| Event | Nation points | Town points |
|---|---|---|
| Beat an ordinary ship | +1 or +2 with its enemies; −1 or −2 with its nation and allies | — |
| Beat a rival pirate | +3 with everyone | — |
| Stop a pirate raid | +2 with the target's nation, +1 with others | — |
| Sack a town | +2 with its enemies; −2 to −6 with its nation | — |
| Install a new governor after a sack | +2 | +2 |
| Escort a governor | +1 | +2 |
| Governor lost on the way | −3 | −1 |
| Escort settlers or seedlings | +1 | +1 |
| Deliver a peace proposal | +1 with both sides | — |
| Deliver an ultimatum | +1 | — |
| Catch a fugitive | +2 | +2 |
| Successful dance, gift, won fiancé duel, rescue or bribe | — | +1 each |
| Bombard a town | — | −1 (about 30% chance per shot) |
| Time in prison | — | −1 per term |

All from [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk), which was derived from the game's executable.

### Ranks

| Rank | Total points | Step | Fame | Benefit in that nation's ports [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
|---|---|---|---|---|
| Captain | 3 (nation points only) | 3 | 1 | Easier recruiting |
| Major | 6 | 3 | 2 | Repair discount |
| Colonel | 11 | 5 | 3 | Merchants carry more stock and gold |
| Admiral | 16 | 5 | 4 | Upgrade discount |
| Baron | 23 | 7 | 5 | Recruiting improves again |
| Count | 30 | 7 | 6 | Free repairs |
| Marquis | 39 | 9 | 7 | Merchants improve again |
| Duke | 48 | 9 | 8 | Free upgrades |

- A letter of marque is needed before a nation will promote you [M04](https://store.steampowered.com/manual/3920).
- Points above a threshold are lost and paid out as land, 50 acres each [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk).
- **Conflict:** [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk) says thresholds are the same on every difficulty (Apprentice just skips some penalties). The guide has a player-tested table that varies by difficulty, from 2 to 4 points for Captain and 8 to 10 for Duke [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). The disassembly's steps match that table's Adventurer column exactly.
- **Conflict:** the manual says benefits lapse when a nation turns on you [M04](https://store.steampowered.com/manual/3920); the guide says rank and benefits remain, though hostile forts make them hard to use [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### Hostility and recovery

| Element | Rule |
|---|---|
| Alliances | Attacking one ally offends the other [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Enemy of all | Hitting pirates or raiding canoes pleases all four nations [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Bounty | Repeated attacks put a price on your head; that nation then sends hunters [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Port access | Hostile forts fire. You can sneak in, attack, or go elsewhere [M04](https://store.steampowered.com/manual/3920) |
| Amnesty | Pay a governor, or escort a Jesuit envoy to the offended nation [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Safe harbour | Pirate havens always accept you [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |

**Design note:** the player may hold high rank with several warring nations at once, and maximum score requires all four. That removes real allegiance from the late game (inference from the fame table and [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143)).

---

## 10. Missions and quests

### Who tells you what

| Person | Offers |
|---|---|
| Governor | Promotion, land, letters of marque, escort and envoy missions, war news, introductions to his daughter [M04](https://store.steampowered.com/manual/3920) |
| Mayor | Escort for governors and seedlings [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Abbot | Immigrant escort, amnesty envoy, free lead on the villain's henchman [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Barmaid | Nearby rich ships, rival pirates, ships with specialists, treasure fleet [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Bartender | Upgrade locations, villain and fugitive whereabouts, news of governors' daughters [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Mysterious traveller | News of one town, items, treasure map pieces, henchman lead for 1,000 gold [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Captured crews | Recent villain sightings [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |

### Quest families

| Quest | Structure | Reward |
|---|---|---|
| Escort or envoy | Shadow an NPC ship to a port while 1–3 privateers attack, by difficulty | Reputation, world change |
| Fugitive | Told a town → tavern → duel. Hand over or accept an item to let go | 1,000–5,000 gold and reputation, or an item |
| Rival pirate (nine, with historical names) | Rumour gives a haven → hunt a strong, upgraded ship | 1 fame, growing hoard, rare ship; removed for good |
| Buried treasure (one per rival) | Collect map pieces → match landmarks → walk to the spot | 1 fame, 2,000–10,000 gold; that rival now hunts you |
| Lost relatives (four) | Beat the henchman for one map piece at a time → march inland | 4 fame each; also reveals the main villain or a lost city piece |
| Lost cities (four) | Pieces from relatives, rescues and top-tier dances → search inland | 4 fame and 50,000 gold each |
| Main villain | Beat his ship for hideout pieces → march → land battle → duel | 10 fame, 100,000 gold, all missing specialists |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

Map pieces needed [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143):

| | Apprentice | Journeyman | Adventurer and above |
|---|---|---|---|
| Buried treasure | 1 | 2 | 4 |
| Each relative | 2 | 4 | 4 |
| Each lost city | 2 | 3 | 4 |
| Main villain's hideout | 2 | 3 | 4 |

### The three villains, by role

| Role | Ship | Gold each time | Purpose in the design |
|---|---|---|---|
| Henchman | War Galleon | 3,000 | Repeatable gate for the family quest; up to 16 defeats |
| Main villain | Flag Galleon | 5,000 | Career-long goal and final boss |
| Kidnapper | Fast Galleon | 2,000 | Third act of each romance; several copies can be active at once |

The henchman sails only between Spanish ports. All three are tracked by gossip, and each lead goes stale as they move on [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). The chase is a good "moving target plus decaying information" system. Repeating it up to 16 times is what players dislike (section 16).

---

## 11. Romance as a system

Romance is a quest chain that pays out **information**. Set the dance aside and this is what remains [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143):

| Step | Gate or cost | Fame (plain / attractive / beautiful) |
|---|---|---|
| 1. Introduction and first dance | Captain / Colonel / Baron, or a hat item | 1 / 2 / 3 |
| 2. Bring a ring or necklace | Item from a traveller or fugitive | 2 / 3 / 4 |
| 3. Learn of a jealous fiancé | — | 3 / 4 / 5 |
| 4. Win the duel | Sword fight | 4 / 5 / 6 |
| 5. Second dance | — | 5 / 6 / 7 |
| 6. Rescue from the kidnapper | Sea chase and duel | 6 / 7 / 8 |
| 7. Return her home | — | 7 / 8 / 9 |
| 8. Marriage (once per career) | — | 8 / 9 / 10 |

Fame counts only the best romance so far. Rewards per step:

| Partner tier | Ordinary result | Excellent result |
|---|---|---|
| Plain | Fugitive's location | Item |
| Attractive | Item | Henchman's location |
| Beautiful | Henchman's location | Main villain's location, or a lost city piece |

What it unlocks elsewhere:

- **Items.** Governors' daughters give out about half the item list. Shoes, hats, health, disguise, lockpick and signalling items come only from travellers or fugitives [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- **Leads.** Many fugitive quests start here.
- **Town goodwill.** +1 town point per success, so promotions come earlier in that port [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk).
- **A renewable source.** A spouse can be visited again and again for villain leads and lost city pieces [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- **Protection.** You cannot flip a spouse's town to another nation [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

**Reading for our game:** the system is a relationship ladder with rank gates, gifts, a rival, a crisis and a long-term informant. None of that needs a dance. Its content is dated, though: partners are ranked by looks, all are governors' daughters, and the manual writes the player character as a man [M04](https://store.steampowered.com/manual/3920).

---

## 12. The three excluded minigames: what depends on them

Ballroom dancing, turn-based land battles and sword fighting are out of scope for our game. This section does not propose replacements. It lists every system that relies on them, so that each hole can be filled on purpose.

### 12.1 Summary

| Minigame | Systems that depend on it | How serious if removed |
|---|---|---|
| Sword fighting | Boarding, all named enemies, fugitives, romance, weak towns, jail, ageing, 4 item lines, 1 skill | **Critical.** Nearly every reward passes through it |
| Land battles | Town plunder, changing town ownership, villain hideout, reason for large crews, raid incitement | **High.** Removes the top of the economy and the political game |
| Dancing | Romance ladder, item supply, fugitive supply, villain and lost city leads, town goodwill | **Medium.** Mostly an information and item faucet; some leads have other sources |

### 12.2 Dancing

| Depends on the dance | Inputs | On success | On failure | Other source in 2004? | Hole to fill |
|---|---|---|---|---|---|
| Starting a romance | Rank or hat, partner tier, difficulty, Wit & Charm, shoes | Step 1; 1–3 fame; +1 town point | Try again on a later visit | None | A way to win trust that rank can gate |
| Advancing a romance | Same, harder for higher tiers | Step 5 | Repeat | None | A second, harder test |
| Fugitive leads | Ordinary result, plain partner | A fugitive's town | Nothing | Other romance rewards only | **A new source of bounty targets** |
| Item gifts | Good result | Choice of 2–4 items | Nothing | Travellers (paid), fugitives | Item supply at a fair price |
| Henchman leads | Good or ordinary result by tier | Location | Nothing | Abbot (free), traveller (1,000 gold) | Already covered |
| Main villain leads | Excellent result, top tier | Location | Nothing | Rescued relatives | Partly covered; a second route is needed |
| Lost city pieces | Excellent result, top tier | 1 piece | Nothing | Rescued relatives, kidnap rescue | Partly covered; up to 16 pieces are needed in total |
| Spouse as informant | Married | Repeatable leads and pieces | No penalty | None | A long-term contact who keeps giving information |
| Meaning of ranks | Captain, Colonel, Baron | Opens each tier | — | — | Another social benefit for those three ranks |
| Wit & Charm skill, shoes, hats | — | Fewer mistakes, bypassed gates | — | — | New jobs for one skill and two item lines |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk).

### 12.3 Land battles and town assault

| Depends on the battle | Inputs | On success | On failure | Other source in 2004? | Hole to fill |
|---|---|---|---|---|---|
| Town plunder | Crew size and morale, garrison, terrain, difficulty | 5,000–10,000+ gold and cargo, scaled by town size, wealth and defenders beaten | Large crew loss, no gold | None at this scale | **A top-tier, high-risk income source** |
| Changing a town's nation | Overwhelming win; easier if the town is poor | New governor, +2 nation and +2 town points, map changes | No option offered | NPC invasion fleets | **How the player redraws the map** |
| Reputation from sacking | Target nation | +2 with enemies, −2 to −6 with the victim | — | Ship captures (slower) | A major act of war with political weight |
| Hostile port services | Any win | Use merchant and shipwright once | — | None (sneaking reaches only governor and tavern) | Emergency access to a closed port |
| Main villain's hideout | About 200 crew; native mercenaries defend it | Opens the final duel | Try again | None | The climax of the main quest |
| Reason to carry a large crew | — | Balances the morale cost of a big crew | — | Boarding, to a lesser degree | **Something that needs many men** |
| Softening a target | Incited raids, bombardment, stopping troops and payroll | Smaller garrison | Raid succeeds and ruins the plunder | — | A use for garrison numbers |
| Approach by land or sea | Beach nearby, or be fired on by the fort | Starts the battle | — | — | Decide whether landing exists at all |
| Under 100 defenders | Weak garrison | Skips to a sword fight | Repelled unharmed | — | Also breaks if sword fighting goes |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [RAID·c](https://sidmeierspirates.fandom.com/wiki/Raid) [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk).

**Precedents without character combat:** the 1987 game let ships duel forts directly [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt). The iPad version replaced the land battle with a cannon bombardment game, though it still ended in a duel [ILOUNGE](https://web.archive.org/web/20120622112906/http://www.ilounge.com/index.php/reviews/entry/2k-games-sid-meiers-pirates-for-ipad). Xbox and PSP removed overland marching [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Some iPad players complained about the lost land battles [TAF·c](http://forums.toucharcade.com/showthread.php?t=131005).

### 12.4 Sword fighting

| Depends on the duel | Inputs | On success | On failure | Other source in 2004? | Hole to fill |
|---|---|---|---|---|---|
| Boarding ordinary ships | Crew ratio, morale, weapon, skill, age, items, difficulty | Ship, cargo, gold, recruits, specialist, villain sighting | Flagship lost; jail or marooned if it was the last ship | **Yes:** surrender when dismasted or hopeless | **How a boarding is decided.** The surrender path shows a duel is not essential |
| Rival pirates | Same, stronger foe | 1 fame, hoard, rare ship | As above, but marooned rather than jailed | Sinking them (fame, no loot) | Same as boarding, with a personal climax |
| Henchman | Same; cannot surrender or sink | 1 map piece, 3,000 gold | As for rivals | None | Extracting information from a beaten captain |
| Main villain at sea | Same, hardest foe | 1 hideout piece, 5,000 gold | As for rivals | None | As above |
| Main villain's final defeat | One on one, no crew effect | 100,000 gold, specialists, 2 fame | Escape; repeat the land battle | None | **The end of the revenge story** |
| Kidnapper | Same as a villain ship | Rescue, 1 lost city piece, 2,000 gold | As for rivals | None | Rescue outcome |
| Fugitives | One on one in a tavern | 1,000–5,000 gold and reputation, or an item | Jail | None | How a person is caught in port |
| Fiancé | One on one; among the hardest | Romance step 4 | Romance ends | None | A rival's challenge and its cost |
| Tavern brawl with a guard captain | One on one | Reward not confirmed | Jail | — | Minor; can be dropped |
| Villain found in port | Lead matches your current port | As at sea, without the ship | Jail | — | Minor |
| Weakly defended towns | Garrison under 100 | Town plunder | Repelled unharmed | — | Joins the town assault hole |
| Practice bout | Apprentice only | Training | Nothing | — | Drop |

Systems that lose their purpose with it:

| System | Current link | Needs |
|---|---|---|
| Ageing | Slows fencing; the manual also mentions recruiting and dancing | **A new meaning for age**, or a different clock |
| Fencing skill | Faster duels | A new skill or effect |
| Swords, shirts, pistols, armour | Attack speed, defence speed, starting advantage, thrust protection | New jobs for four item lines |
| Crew morale and size in boarding | Set the odds and the number of hits needed to win | Should feed whatever replaces boarding |
| Surgeon | Halves boarding losses | Still useful if losses remain |
| Jail and marooning | The main consequence of losing | A trigger for the "lose time and loot" state |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### 12.5 What any replacement set has to supply

1. A **decisive end to a sea fight** that respects crew, morale, damage and skill, with a real chance of losing.
2. A **captain's vulnerability**: a personal risk that leads to jail, marooning or lost time.
3. A **town-scale operation** that needs preparation and many people, and can change the map.
4. An **information network** that yields fugitives, villains, map pieces and items, and that improves with rank and relationships.
5. A **personal climax** for rivals, the villain and the love interest that does not depend on animated people.
6. A **reason for age to matter**.

**Warning from the genre:** Skull and Bones reduced boarding to a cutscene, and reviewers named that as one of its clearest faults [DTRENDS](https://digitaltrends.com/gaming/skull-and-bones-pc-review) [GSSNB](https://gamespot.com/reviews/skull-and-bones-review-dead-in-the-water/1900-6418186). Taking out the duel without adding a decision in its place is a known failure.

---
## 13. Sneaking and other minor activities

| Activity | How it works | Needs character models? |
|---|---|---|
| Sneaking into a hostile town | Overhead walk to the governor or tavern, avoiding lantern-carrying guards; hide in hay, climb walls, knock guards out from behind. Caught means jail. Merchant and shipwright are not reachable [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | Only if shown. The 1987 game used a chance roll [M04](https://store.steampowered.com/manual/3920) |
| Escaping jail | Same scene from the centre to the gates; success halves the sentence [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | Same as above |
| Overland travel | Beach the ship, march a party using landmarks and a spyglass [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | A map token is enough |
| Treasure digging | Match a drawn map to landmarks, walk to the mark [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | No |
| Coastal bombardment | Fire at a town from the map; slowly hurts population, wealth and garrison, and its opinion of you [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | No |
| Inciting raids | Ask a haven or village to attack the nearest port of a chosen nation [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | No |
| Tavern visits | Talk to 3–5 fixed contacts | Portraits are enough |
| Blockade watching | Follow an NPC invasion or governor and strike just after it lands [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) | No |

Eurogamer found the sneaking tedious [EURO](https://eurogamer.net/r-pirates-pc), and other players called it clunky or unnecessary [GFR3·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/reviews/82345). It appears rarely, because it gives access to only two services [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

---

## 14. UI and information design

### Screens (2004)

| Screen | Answers the question |
|---|---|
| Sailing view | Wind strength and direction, date, food in months, crew and mood, gold, nearby ships and landmarks |
| World map | Where ports are, who owns them, and *what you last heard* about each |
| Fleet status | Condition, crew, guns and upgrades of each ship; change flagship here |
| Captain's log | What happened, with flags showing which nations were pleased; current wars |
| Personal status | Rank with each nation, land, wealth, health, items, specialists |
| Quest log | Open leads |
| Treasure maps | Pieces collected so far |
| Top ten pirates | Rivals' plunder and home, with your place among them |
| Reference encyclopedia | Ships, people, history |

Sources: [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

### What works (our view)

- **Information has an age.** Town facts are from your last visit or a traveller's report and expire faster on harder levels [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143). Asking around is therefore a real action.
- **Everything is on the map.** Click a ship to see its mission, origin and destination [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29). Players choose targets by story, not by level.
- **Fame is itemised**, so an unfinished career shows what is left to do.
- **Months of food** is a better unit than tons.

### What is hidden or confusing

- Exact reputation, the morale formula, hull strength and wealth-to-fame conversion are never shown [RANK·c](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability).
- Reviewers found poor teaching of the rules: GameSpot faulted the Wii version's manual and tutorial [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713); Wired struggled to learn when and how a town can be sacked [WIRED](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game).
- The quest log fills with fugitives late in the game [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).
- PC controls were built around the number pad, which made dancing awkward [EURO](https://eurogamer.net/r-pirates-pc).

**Inference:** show direction and size of every reputation or morale change at the moment it happens, even if the exact totals stay hidden.

---

## 15. Version differences

| | 1987 original | Pirates! Gold (1993) | 2004 remake | Console and mobile |
|---|---|---|---|---|
| Eras | 6, from 1560 | 6 | 5, from 1600 | As 2004 |
| Set scenarios | 6 historical expeditions | — (unverified) | None | None |
| Difficulty levels | 4 | 4 (unverified) | 5 (Rogue added) | 5 |
| Ship types | 9 | About 9 (unverified) | 27 | As 2004 |
| NPC traffic | Random encounters by text | Similar | Visible ships with missions | As 2004 |
| Naval damage | One combined track | Status shown in battle | Hull, sails, crew, guns separately | As 2004 |
| Ammunition | One type | One type (unverified) | Round, chain, grape | As 2004 |
| Upgrades, items, named specialists | No; helpful officers only on easy levels | No items | Yes | Yes |
| Town assault | Real time on land, or ship against fort | As original, plus new enemy troop types on Genesis | Turn-based squads, land only | See below |
| Sneaking | Chance roll | Similar | Stealth scene | Scene (camera differs on Xbox) |
| Navigation | Sun sights, paper map | Sun sights removed; in-game map; faster sailing option | In-game map | Smaller map on Xbox and PSP |
| Romance | Menu events | Merchants' daughters added | Dance scenes and a full chain | Swing or tap controls |
| Treasure fleet | Follows a dated port schedule, with a Silver Train on land | Same idea | Visible three-ship fleet; no Silver Train | As 2004 |
| Age in final score | Yes | Yes | No | No |

Sources: [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt) [M04](https://store.steampowered.com/manual/3920) [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [WP87](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!) [WPG](https://en.wikipedia.org/wiki/Pirates!_Gold) [RFR](https://retrofreakreviews.com/2019/09/19/pirates-review-2) [GN](https://gamesnostalgia.com/game/pirates-gold) [C198X](https://code198x.com/vault/games/pirates) [GOLDMD](https://minirevver.weebly.com/pirates-gold-md.html) [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability).

**1987 ships** (guns / men / tons) [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt): Galleon 36/288/160, War Galleon 32/256/140, Fast Galleon 28/224/120, Frigate 28/224/120, Merchantman 24/198/100, Fluyt 20/160/80, Barque 16/128/60, Sloop 12/96/40, Pinnace 8/64/20.

**1987 expeditions** [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt): Hawkins 1569, Drake 1573, Heyn 1628, L'Ollonais 1666, Morgan 1671, de Pointis 1697. Each starts with a preset fleet, crew and set of wars. This is a cheap way to add short scenarios.

**Later 2004-line versions**

| Version | Main changes |
|---|---|
| Xbox (2005) | Compact map, no overland travel, several landlocked or remote ports removed, fleet of 5, up to 4-player ship battles [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29) |
| PSP (2007) | Based on the Xbox version; similar cuts [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Mac (2008) | Port of the PC game [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29) |
| Wii (2010) | Motion-controlled dancing and duels, both criticised [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713) [NYT](https://nytimes.com/2010/10/12/arts/12pirates.html) |
| iPad (July 2011), iPhone (April 2012) | Touch controls, quick travel to known friendly ports, land battles replaced with a bombardment game plus a duel [PG](https://pocketgamer.com/sid-meiers-pirates/review-5848) [ILOUNGE](https://web.archive.org/web/20120622112906/http://www.ilounge.com/index.php/reviews/entry/2k-games-sid-meiers-pirates-for-ipad) [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29) |
| Mobile today | 2K listed the iOS versions for removal in 2017 [2KSUP](http://support.2k.com/hc/en-us/articles/226498608-iOS-Titles-Being-Removed-From-App-Store-) [KOTAKU](https://kotaku.com/2k-is-temporarily-pulling-xcom-from-the-app-store-remo-1798678820) |

The Xbox and PSP details come from a guide author who had hardly played those versions, so treat them with care [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143).

"As 2004" in the last column of the first table means no difference was reported; we did not check each version.

**Design lesson (inference):** the Xbox, PSP and iPad versions each cut map size, overland travel or land battles, and the game still worked. The loop of ships, ports and rumours stayed in all of them.

---

## 16. Known weaknesses

### From reviews

| Criticism | Who says so |
|---|---|
| The same few minigames repeat until they pall | GameSpot Wii [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713), NYT [NYT](https://nytimes.com/2010/10/12/arts/12pirates.html), Wired [WIRED](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game), Eurogamer Xbox [EUROX](https://eurogamer.net/r-pirates-x?page=2), Game Over Online [GOO](https://web.archive.org/web/20151019101934/http://www.game-over.com/reviews/pc/Sid_Meier%27s_Pirates!.html) |
| Sub-games are thin on their own; ship combat is the best of them | Eurogamer PC [EURO](https://eurogamer.net/r-pirates-pc), NYT [NYT](https://nytimes.com/2010/10/12/arts/12pirates.html) |
| Sailing east against the wind is a chore; for Eurogamer the main reason to stop playing | Eurogamer [EURO](https://eurogamer.net/r-pirates-pc), GameSpot [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713), TouchArcade [TA](https://toucharcade.com/2011/07/20/pirates-review) |
| Dancing is frustrating or badly mapped | Eurogamer [EURO](https://eurogamer.net/r-pirates-pc), GameSpot [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713) |
| Ship progression ends early, so late rewards are small items | Eurogamer [EURO](https://eurogamer.net/r-pirates-pc), [EUROX](https://eurogamer.net/r-pirates-x?page=2) |
| Too easy to gain rank; instant repairs; unlimited ammunition | Game Over Online [GOO](https://web.archive.org/web/20151019101934/http://www.game-over.com/reviews/pc/Sid_Meier%27s_Pirates!.html) |
| Only one ship of your fleet fights | Wired [WIRED](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game) |
| Reused faces and backdrops; inconsistent rules about hostile ports | Wired [WIRED](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game) |
| Weak tutorial | GameSpot [GSWII](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713), TouchArcade [TA](https://toucharcade.com/2011/07/20/pirates-review) |
| The family story is dull | TouchArcade [TA](https://toucharcade.com/2011/07/20/pirates-review) |
| Slavery and Black people are missing from its Caribbean | NYT [NYT](https://nytimes.com/2010/10/12/arts/12pirates.html) |

For balance: the PC version was very well reviewed, with a Metacritic score of 88 [WP04](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29) [MC](https://metacritic.com/game/1300018511).

### From long-time players (community-derived)

| Issue | Detail |
|---|---|
| Never dividing the plunder is optimal | The morale formula stops rising after about 5½ years, so a rich captain can sail forever [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [PLAYF·c](https://steamcommunity.com/app/3920/discussions/0/38596748631552400) |
| Merchant gold resets | Leave and re-enter to sell everything [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Autosave before battles | Reloading removes the cost of defeat [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Rank farming | Provoke raids, then stop them, to please all nations at once [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Repeating villains | Up to 16 fights with the same henchman [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Dancing as the only route to some leads and items | Players ask for alternatives [REDSEQ·c](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |
| Dead features | Pirate, Jesuit and Indian relations; four items; the Quartermaster [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Inland searches are tedious | Lost cities can be anywhere in Mexico [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) [REDGS·c](https://reddit.com/r/GameSociety/comments/1ejfw8/may_discussion_thread_6_sid_meiers_pirates_2004_pc) |
| Marriage leads nowhere | Players ask for heirs or succession [REDSEQ·c](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |
| Sequel wishes | Own colony, online play, better battles, more to do with native peoples [REDSEQ·c](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |

**Reading for our game:** variety *within* the few repeated scenes, meaningful late-game ship and world goals, and a fix for headwind travel would address most of this list.

---

## 17. Genre gaps: candidate features

Cost is a judgement for a small Godot team: **S** = days to two weeks, **M** = three to eight weeks, **L** = more than two months. "Models" means animated characters. All cost ratings are our estimates.

| # | Feature | What it adds | Hooks into | Cost | Models? | Seen in / basis |
|---|---|---|---|---|---|---|
| 1 | Divide the crew between sails, guns, repairs and boarding | Moment-to-moment choices in battle; makes crew size matter | Naval combat, crew, specialists | S–M | No | Naval Action [NACREW·c](https://na.navalgaming.com/playerguide?view=combat/crew-management) |
| 2 | Leaks, pumps, fire and part damage | Battles that swing; reasons to break off | Naval combat, Carpenter, repairs | M | No | Naval Action [NAREP·c](https://na.navalgaming.com/playerguide?view=combat/ship-protection-repairs) |
| 3 | Your whole fleet fights, with simple orders | Uses the ships you own; answers a known complaint | Fleet rules, naval AI | M–L | No | Limit criticised by Wired [WIRED](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game) |
| 4 | Flags: false colours to get close, black flag to offer mercy, red to refuse it | Winning by reputation instead of gunfire | Encounters, surrender, diplomacy | S | No | History [RMGF](https://rmg.co.uk/stories/maritime-history/pirate-flags-decoded) [BRITJR](https://britannica.com/topic/Jolly-Roger) |
| 5 | Personal notoriety | Merchants surrender or flee according to what you did to others | Surrender, prices, hunters | S | No | History [RMGM](https://rmg.co.uk/stories/maritime-history/pirates-fact-or-fiction) |
| 6 | Ship's articles, votes and an elected quartermaster | A crew with a voice; replaces a dead specialist | Morale, dividing plunder | S–M | No | History [ARTW](http://en.wikipedia.org/wiki/Articles_of_piracy) [LOWART](https://sailingtheblackflag.com/sources/pirate-articles-and-crew-agreements) |
| 7 | Injury pay and a common fund | A cost to reckless boarding, and loyalty in return | Morale, Surgeon, gold | S | No | History [UAB](https://digitalcommons.library.uab.edu/cgi/viewcontent.cgi?article=1127&context=vulcan) |
| 8 | Named officers with loyalties, goals and conflicts | Characters without animation; stakes in the crew | Specialists, morale, quests | M | Portraits | Age of Pirates 2 [AOPL·c](https://rpgcodex.net/forums/threads/another-age-of-pirates-2-thread.120844); warning from Tempest, where crew had no personality [TEMP](https://cogconnected.com/review/tempest-review) |
| 9 | Hull fouling and careening | A maintenance rhythm, hidden beaches, risk while beached | Ship speed, map, repairs | S | No | History [CAREEN](https://piratedeck.org/wiki/careening) [WORM](https://sailingtheblackflag.com/themes/shipworm-and-environmental-damage) |
| 10 | Real navigation: bearings, soundings, charts you improve | Discovery and skill at sea; can be optional | Sailing, fog of war, treasure maps | M | No | Sailwind [SWCIN](https://app.cinevva.com/game-reviews/2026-12-11-sailwind-indie-game-design) [SWATL](https://game-atlas.de/en/reviews/sailwind); 1987 sun sights [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt) |
| 11 | Seasonal winds, currents and planned routes | Turns the headwind complaint into a planning puzzle | Sailing, travel, trade | S–M | No | Port Royale 4 [PR4](https://pcgamesn.com/port-royale-4/review); Sailwind [SWRANK](https://rankeno.com/games/sailwind) |
| 12 | Storylet ports: short text events with choices and memory | Variety in repeated port visits at low art cost | Taverns, governors, quests | M (writing) | Portraits | Sunless Sea [SSIGN](https://ign.com/articles/sunless-sea-review) |
| 13 | A second voyage pressure besides greed (fear, sickness or exhaustion) | Different trips feel different | Morale, food, Surgeon | S | No | Sunless Sea's terror [SSHG](https://hardcoregaming101.net/sunless-sea-windows-macintosh-2015) |
| 14 | Legacy: an heir or first mate takes over with part of your estate | Gives death, age and family a purpose | Ageing, fame, marriage | S–M | No | Sunless Sea [SSRPG](https://archive.rpgamer.com/games/indie/sunsea/reviews/sunseastrev1.html); player request [REDSEQ·c](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |
| 15 | Production chains and town needs | Trade worth doing for its own sake | Economy, town wealth, traffic | M–L | No | Port Royale 4 [PR4GS](https://gameskinny.com/reviews/port-royale-4-review-old-school-capitalism) |
| 16 | Send captured ships on trade or raid missions | A use for prizes beyond selling them | Fleet, economy, officers | M | No | Port Royale 4 [PR4](https://pcgamesn.com/port-royale-4/review); Black Flag's fleet [BFFLEET](https://primagames.com/eguides/assassins-creed-iv-black-flag-eguide/side-quests/kenways-fleet) |
| 17 | Smuggling runs: carrying contraband raises the danger until you deliver | Risky trade with clear stakes | Economy, patrols, towns | S–M | No | Skull and Bones [GSSNB](https://gamespot.com/reviews/skull-and-bones-review-dead-in-the-water/1900-6418186) [PCGSNB](https://pcgamer.com/skull-and-bones-review) |
| 18 | Local, graded heat instead of a single bounty | Consequences that build up and can be bought down | Diplomacy, hunters, bribery | S–M | No | Black Flag [BFNAV](https://ubisoft.com/en-us/game/assassins-creed/news/1QoM4qTIi9ERlzDOrxeRgK/assassins-creed-black-flag-resynced-deep-dive-into-the-naval-gameplay) |
| 19 | Bigger rewards while flying a sponsor's flag, all at risk until banked | A push-your-luck choice on every voyage | Letters of marque, gold, ports | S | No | Sea of Thieves [SOTEM·c](https://medium.com/golden-sands-blogpost/guide-to-sea-of-thieves-emissaries-5ce6fcd2a9b8) |
| 20 | Fort and harbour battles by ship | A town assault made of ships, batteries and shoals | Garrison, town capture, upgrades | M | No | 1987 game [M87](https://archive.org/stream/pirates_201907/Pirates_djvu.txt); iPad bombardment [ILOUNGE](https://web.archive.org/web/20120622112906/http://www.ilounge.com/index.php/reviews/entry/2k-games-sid-meiers-pirates-for-ipad) |
| 21 | Build and defend a pirate haven | A late-game goal and gold sink | Economy, world map, crew | M–L | No | Nassau's history [UCA](https://uca.edu/cahss/files/2020/07/Whitmore-CLA-2019.pdf); player request [REDSEQ·c](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |
| 22 | The pardon: a one-time royal offer that splits the pirate world | A strong final act; allies become hunters | Ageing, diplomacy, rivals | M | No | 1717 proclamation, Nassau 1718 [AOG](https://silverandsails.com/topics/act-of-grace) [BRITWR](https://britannica.com/place/Who-was-Woodes-Rogers-and-how-did-he-fight-piracy-in-The-Bahamas) [ROGERS](https://sailingtheblackflag.com/collections/republic-of-pirates/rogers-and-the-end) |
| 23 | Dated shocks: earthquake, fleet wreck, war declaration | Eras that feel different; races for salvage | World simulation, rumours | S–M | No | Port Royal 1692 [JNHT](https://jnht.gov.jm/site_port_royal.php); 1715 fleet [NOAA](https://aoml.noaa.gov/hurricane_blog/300th-anniversary-of-spanish-silver-fleets-fatal-encounter-with-a-hurricane) |
| 24 | Honest treatment of slavery and of who sailed | A truer world and wider cast; answers a known criticism | Crew origins, towns, quests, tone | S (code), high care (writing) | Portraits | [NYT](https://nytimes.com/2010/10/12/arts/12pirates.html) [SLAVE](http://tandfonline.com/doi/abs/10.1080/01440390802486473) [KINKOR](https://link.springer.com/chapter/10.1007/978-3-030-85417-1_5); women pirates tried in 1720 [BONNY](https://en.wikipedia.org/wiki/Anne_Bonny) |

**Notes on a few of these**

- **Combining 4, 5, 1 and 6** gives a boarding and surrender system with no character animation: reputation before contact, crew allocation during the fight, a crew vote after it. This is the most direct cover for the biggest hole in section 12.
- **Combining 20, 16 and 2** covers most of what land battles provided.
- **Combining 12 and 8** covers most of what dancing provided.
- **Item 24:** the evidence is mixed. A study of 1718–1723 finds that pirates saw captured Africans as worthless cargo and often mistreated or killed them [SLAVE](http://tandfonline.com/doi/abs/10.1080/01440390802486473). Kenneth Kinkor's research, cited in a 2022 chapter, counts at least 49 Black crew on one pirate ship, the Whydah [KINKOR](https://link.springer.com/chapter/10.1007/978-3-030-85417-1_5). Our advice: do not present crews as a simple racial utopia, and do not make enslaved people a trade good.
- **Procedural maps** (Windward) are deliberately left out. Reviewers liked the shifting faction territory but found defending it tiring [GNWIND](https://gamersnexus.net/games/1938-windward-game-brilliant-review) [GSWIND](https://gamespot.com/reviews/windward-review/1900-6416142), and a hand-made map suits landmark navigation better.
- **Avoid:** a stamina bar for sailing and repetitive resource gathering, both criticised in Skull and Bones [GSSNB](https://gamespot.com/reviews/skull-and-bones-review-dead-in-the-water/1900-6418186); a sea made of fetch quests, criticised in Tempest [148APPS](https://148apps.com/reviews/tempest-review).

---

## 18. Godot feasibility

### Current version

- **Godot 4.8 is the current stable release, dated 10 December 2026** on the official download page [GDL](https://godotengine.org/download/macos/). Godot 4.9 has a first development snapshot only [GDA](https://godotengine.org/download/archive/).
- The engine is MIT-licensed. Your game can use any licence, but must ship Godot's copyright notice [GLIC](https://godotengine.org/license/).
- 4.8 is under three weeks old with no 4.8.x maintenance release listed yet, so check add-on support before committing [GDA](https://godotengine.org/download/archive/).

### Rendering and ocean

| Option | Licence | What it offers | Limits |
|---|---|---|---|
| Hand-written sine or Gerstner wave shader | Yours | Cheap; works on every renderer; the same formula can run on the CPU for buoyancy | Less convincing in rough seas |
| [Ocean3D Lite](https://github.com/Ocean3D-Org/ocean3d-lite) | MIT | Gerstner surface plus matching buoyancy and a storm control | Very new, few users; wakes and foam are in a paid version |
| [GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves) | MIT | High-quality FFT sea, foam and spray; the most-starred of these on GitHub (about 3,400) | A rendering experiment with no built-in buoyancy; needs compute shaders |
| [godot4-oceanfft](https://github.com/tessarakkt/godot4-oceanfft) | MIT | FFT waves, level of detail and basic buoyancy | Marked as early work in progress; shore interaction still on its to-do list |
| [Godot-RealisticEnvironments](https://github.com/itzMeerkat/Godot-RealisticEnvironments) | MIT (code) | For 4.8: FFT ocean, wind, sky, buoyancy, boat template, hull and mast hitboxes | New; Forward+ only; tested on Windows with one high-end GPU |

- Compute shaders need the Forward+ or Mobile renderer. The Compatibility renderer, the only choice for web export, cannot run them [COMP](https://docs.godotengine.org/en/stable/tutorials/shaders/compute_shaders.html) [REND](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html).
- GPU wave heights must be read back to the CPU for physics, so buoyancy lags by a few frames unless it is predicted [REALENV](https://github.com/itzMeerkat/Godot-RealisticEnvironments).

**Recommendation:** drive ships with our own arcade sailing model (heading, speed, wind angle) and use waves only for visual pitch and roll. Pirates!-style combat does not need physical buoyancy, and this keeps results predictable and saves safe. Start with a Gerstner shader; try an FFT ocean later if the target is desktop only.

### Large sailing maps

- With default precision, the docs suggest staying within about 16–33 km of the origin for top-down 3D games [LWC](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html). A stylised Caribbean fits easily if the map is compressed.
- Double precision needs a custom engine build and rebuilt extensions, does not help 2D rendering, and costs performance [LWC](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html). Avoid it.
- If the world is larger, the docs suggest keeping the player near the origin and shifting the world instead [OPT3D](https://docs.godotengine.org/en/4.6/tutorials/performance/optimizing_3d_performance.html).
- Use two scales: a compressed strategic map for travel, and a separate battle scene built from the local coastline, wind and ship positions.
- [Terrain3D](https://github.com/TokisanGames/Terrain3D) (MIT) supports up to 65.5 × 65.5 km in separate regions and lists Godot 4.5–4.8 for version 1.1.0 [T3DR](https://github.com/TokisanGames/Terrain3D/releases). It suits islands, but a stylised map may not need it.
- NPC routes: `NavigationServer2D` with sea regions, or `AStarGrid2D` with weighted cells for wind and shoals [NAV2D](https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_introduction_2d.html) [ASG](https://docs.godotengine.org/en/stable/classes/class_astargrid2d.html). **Inference:** simulate distant ships as data records and create nodes only near the player.
- Load battle scenes in the background with `ResourceLoader` threaded requests [BGL](https://docs.godotengine.org/en/stable/tutorials/io/background_loading.html).

### Data-driven content

- Define ships, goods, towns, ranks, specialists and events as custom `Resource` files. They are data containers that can be nested, edited in the inspector and saved as text [RES](https://docs.godotengine.org/en/stable/tutorials/scripting/resources.html).
- Keep definitions (read-only `Resource` files) apart from changing world state (plain data written to JSON or binary). The save guide shows a JSON-based approach; note that JSON has no vector types [SAVE](https://docs.godotengine.org/en/stable/tutorials/io/saving_games.html).
- Put tuning numbers, such as the morale curve and reputation table, in data from the first prototype.
- Optional MIT-licensed add-ons: [LimboAI](https://github.com/limbonaut/limboai) for ship AI and [Dialogue Manager](https://github.com/nathanhoad/godot_dialogue_manager) for port events. Both list Godot 4.6 or later.

### Feasibility summary

| System | Difficulty in Godot | Why |
|---|---|---|
| World simulation, economy, diplomacy, morale | Low | Data and timers; heavy testing needed, not heavy tech |
| Sailing map | Low–medium | Shader, camera, coast collision, weather zones |
| Naval combat | Medium | Handling feel, AI, projectiles, damage feedback |
| Ports, taverns, events | Medium | Mostly writing and UI |
| Realistic ocean | Medium–high | Available add-ons are young; performance varies |
| Animated characters | High | The cost we are avoiding by dropping three minigames |

---

## 19. Open questions and unverified items

### Not verified

| Item | Status |
|---|---|
| Hull strength per ship | No numbers found; only relative order [DUR·c](https://sidmeierspirates.fandom.com/wiki/Durability) |
| Exact speeds in knots per ship and point of sail | Only scattered observations [WIND·c](https://sidmeierspirates.fandom.com/wiki/Wind) [FRIGC·c](https://sidmeierspirates.fandom.com/wiki/Frigate_Class) |
| Goods price formula | Not found; price ranges are approximate [CARGO·c](https://sidmeierspirates.fandom.com/wiki/Cargo) |
| Wealth-to-fame formula | Sources conflict (section 2) |
| Fleet speed rule | Manual and guide conflict (section 4) |
| Rank thresholds by difficulty | Two community sources conflict (section 9) |
| Whether benefits lapse in disgrace | Manual and guide conflict (section 9) |
| Ageing's effect beyond fencing | Manual and guide conflict (section 2) |
| Quartermaster's effect | Manual claims one; no effect found [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Brig class turning rate and its "into the wind" entry | Manual and guide conflict (section 5) |
| Reward for winning the tavern brawl | Not found |
| Treasure fleet start year | The guide gives both even and odd years [FAQ·c](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| Several Pirates! Gold details | Marked in section 15; its manual was not read |
| Xbox and PSP differences | Second-hand (section 15) |
| Whether iPhone matches iPad exactly | Not checked |
| Godot add-ons running on 4.8 | Read from their pages only; nothing was installed or tested |

### Questions for the design team

1. What ends a boarding if there is no duel: a tactical choice, a crew calculation, or a negotiation?
2. Does the captain age? If so, what gets harder now that fencing is gone?
3. Can the player capture towns? If yes, by ship, by proxy or by blockade?
4. Is the setting the historical Caribbean or an invented archipelago? This affects slavery, real names and research load.
5. How is headwind travel made acceptable: a smaller map, quick travel, currents, or route planning?
6. Is allegiance exclusive, or may the player serve all sides as in 2004?
7. How much of the hidden maths (morale, reputation) will players see?
8. Is web export a goal? It rules out compute-shader oceans.

---

## Sources

`·c` marks community-derived sources.

| Key | Source |
|---|---|
| M04 | [2004 official manual (PC)](https://store.steampowered.com/manual/3920) |
| M87 | [1987 official manual, IBM version (scanned text)](https://archive.org/stream/pirates_201907/Pirates_djvu.txt) |
| FAQ·c | [Sashanan, strategy guide v1.6 for PC v1.0.2, with contributed formulas](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143) |
| RANK·c | [noloyolo, rank system from disassembly](https://www.speedrun.com/sid_meiers_pirates_2004/guides/i83yk) |
| FAME·c | [Fan wiki: Fame](https://sidmeierspirates.fandom.com/wiki/Fame) |
| RETIRE·c | [Fan wiki: Retirement jobs](https://sidmeierspirates.fandom.com/wiki/Retirement_Job) |
| MUT·c | [Fan wiki: Mutiny](https://sidmeierspirates.fandom.com/wiki/Mutiny) |
| DUR·c | [Fan wiki: Durability](https://sidmeierspirates.fandom.com/wiki/Durability) |
| WIND·c | [Fan wiki: Wind](https://sidmeierspirates.fandom.com/wiki/Wind) |
| BSP·c | [Fan wiki: Best sailing point](https://sidmeierspirates.fandom.com/wiki/Best_Sailing_Point) |
| BBRW·c | [Fan wiki: Broad beam reach](https://sidmeierspirates.fandom.com/wiki/Broad_Beam_Reach) |
| FRIGC·c | [Fan wiki: Frigate class](https://sidmeierspirates.fandom.com/wiki/Frigate_Class) |
| SHIPC·c | [Fan wiki: Ship class](https://sidmeierspirates.fandom.com/wiki/Ship_Class) |
| NAVC·c | [Fan wiki: Naval combat](https://sidmeierspirates.fandom.com/wiki/Naval_Combat) |
| CARGO·c | [Fan wiki: Cargo](https://sidmeierspirates.fandom.com/wiki/Cargo) |
| RAID·c | [Fan wiki: Raid](https://sidmeierspirates.fandom.com/wiki/Raid) |
| LFRIG·c | [Fan wiki: Large Frigate](https://sidmeierspirates.fandom.com/wiki/Large_Frigate) |
| MAILR·c | [Fan wiki: Mail Runner](https://sidmeierspirates.fandom.com/wiki/Mail_Runner) |
| IGNS | [IGN ship list](https://ign.com/articles/2005/07/21/sid-meiers-pirates-ship-list-635623) |
| PLAYF·c | [Steam discussion on playing indefinitely](https://steamcommunity.com/app/3920/discussions/0/38596748631552400) |
| REDSEQ·c | [Reddit: sequel wishes](https://reddit.com/r/SidMeiersPirates/comments/3exzsq/discussion_what_would_you_like_to_see_in_a_sid) |
| REDGS·c | [Reddit: 2013 discussion thread](https://reddit.com/r/GameSociety/comments/1ejfw8/may_discussion_thread_6_sid_meiers_pirates_2004_pc) |
| GFR3·c | [GameFAQs user review](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/reviews/82345) |
| TAF·c | [TouchArcade forum: iPad version](http://forums.toucharcade.com/showthread.php?t=131005) |
| WP04 | [Wikipedia: 2004 game](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!_%282004_video_game%29) |
| WP87 | [Wikipedia: 1987 game](https://en.wikipedia.org/wiki/Sid_Meier%27s_Pirates!) |
| WPG | [Wikipedia: Pirates! Gold](https://en.wikipedia.org/wiki/Pirates!_Gold) |
| RFR | [Retro Freak Reviews: original and Gold](https://retrofreakreviews.com/2019/09/19/pirates-review-2) |
| GN | [GamesNostalgia: Pirates! Gold](https://gamesnostalgia.com/game/pirates-gold) |
| C198X | [Code198x: Pirates!](https://code198x.com/vault/games/pirates) |
| GOLDMD | [Minirevver: Gold on Mega Drive](https://minirevver.weebly.com/pirates-gold-md.html) |
| VGHH | [Video Game History Hour ep. 8, interview with Sid Meier](https://gamehistory.org/ep-8-sid-meiers-episode-of-the-video-game-history-hour) |
| SOREN | [Soren Johnson on Sid Meier's design lessons](https://gamedeveloper.com/game-platforms/analysis-sid-meier-s-key-design-lessons) |
| EURO | [Eurogamer PC review, 2004](https://eurogamer.net/r-pirates-pc) |
| EUROX | [Eurogamer Xbox review, 2005](https://eurogamer.net/r-pirates-x?page=2) |
| GSWII | [GameSpot Wii review, 2010](https://gamespot.com/reviews/sid-meiers-pirates-review/1900-6281713) |
| WIRED | [Wired review, 2004](https://wired.com/2004/12/flaws-dont-scuttle-pirate-game) |
| NYT | [New York Times Wii review, 2010](https://nytimes.com/2010/10/12/arts/12pirates.html) |
| GOO | [Game Over Online review (archived)](https://web.archive.org/web/20151019101934/http://www.game-over.com/reviews/pc/Sid_Meier%27s_Pirates!.html) |
| TA | [TouchArcade iPad review, 2011](https://toucharcade.com/2011/07/20/pirates-review) |
| PG | [Pocket Gamer iPad review, 2011](https://pocketgamer.com/sid-meiers-pirates/review-5848) |
| ILOUNGE | [iLounge iPad review, 2011 (archived)](https://web.archive.org/web/20120622112906/http://www.ilounge.com/index.php/reviews/entry/2k-games-sid-meiers-pirates-for-ipad) |
| 2KSUP | [2K Support: iOS titles being removed](http://support.2k.com/hc/en-us/articles/226498608-iOS-Titles-Being-Removed-From-App-Store-) |
| KOTAKU | [Kotaku on the 2017 removals](https://kotaku.com/2k-is-temporarily-pulling-xcom-from-the-app-store-remo-1798678820) |
| MC | [Metacritic](https://metacritic.com/game/1300018511) |
| NACREW·c | [Naval Action player guide: crew](https://na.navalgaming.com/playerguide?view=combat/crew-management) |
| NAREP·c | [Naval Action player guide: repairs](https://na.navalgaming.com/playerguide?view=combat/ship-protection-repairs) |
| AOPL·c | [RPG Codex: Age of Pirates 2 officers](https://rpgcodex.net/forums/threads/another-age-of-pirates-2-thread.120844) |
| TEMP | [COGconnected: Tempest review](https://cogconnected.com/review/tempest-review) |
| 148APPS | [148Apps: Tempest review](https://148apps.com/reviews/tempest-review) |
| SWCIN | [Cinevva: Sailwind review](https://app.cinevva.com/game-reviews/2026-12-11-sailwind-indie-game-design) |
| SWATL | [Game Atlas: Sailwind review](https://game-atlas.de/en/reviews/sailwind) |
| SWRANK | [Rankeno: Sailwind review](https://rankeno.com/games/sailwind) |
| PR4 | [PCGamesN: Port Royale 4 review](https://pcgamesn.com/port-royale-4/review) |
| PR4GS | [GameSkinny: Port Royale 4 review](https://gameskinny.com/reviews/port-royale-4-review-old-school-capitalism) |
| SSIGN | [IGN: Sunless Sea review](https://ign.com/articles/sunless-sea-review) |
| SSHG | [Hardcore Gaming 101: Sunless Sea](https://hardcoregaming101.net/sunless-sea-windows-macintosh-2015) |
| SSRPG | [RPGamer: Sunless Sea review](https://archive.rpgamer.com/games/indie/sunsea/reviews/sunseastrev1.html) |
| BFFLEET | [Prima: Black Flag, Kenway's Fleet](https://primagames.com/eguides/assassins-creed-iv-black-flag-eguide/side-quests/kenways-fleet) |
| BFNAV | [Ubisoft: Black Flag Resynced naval gameplay](https://ubisoft.com/en-us/game/assassins-creed/news/1QoM4qTIi9ERlzDOrxeRgK/assassins-creed-black-flag-resynced-deep-dive-into-the-naval-gameplay) |
| GSSNB | [GameSpot: Skull and Bones review](https://gamespot.com/reviews/skull-and-bones-review-dead-in-the-water/1900-6418186) |
| PCGSNB | [PC Gamer: Skull and Bones review](https://pcgamer.com/skull-and-bones-review) |
| DTRENDS | [Digital Trends: Skull and Bones review](https://digitaltrends.com/gaming/skull-and-bones-pc-review) |
| SOTEM·c | [Player guide: Sea of Thieves emissaries](https://medium.com/golden-sands-blogpost/guide-to-sea-of-thieves-emissaries-5ce6fcd2a9b8) |
| GNWIND | [GamersNexus: Windward review](https://gamersnexus.net/games/1938-windward-game-brilliant-review) |
| GSWIND | [GameSpot: Windward review](https://gamespot.com/reviews/windward-review/1900-6416142) |
| RMGF | [Royal Museums Greenwich: pirate flags](https://rmg.co.uk/stories/maritime-history/pirate-flags-decoded) |
| RMGM | [Royal Museums Greenwich: pirate myths](https://rmg.co.uk/stories/maritime-history/pirates-fact-or-fiction) |
| BRITJR | [Britannica: Jolly Roger](https://britannica.com/topic/Jolly-Roger) |
| ARTW | [Wikipedia: pirate code](http://en.wikipedia.org/wiki/Articles_of_piracy) |
| LOWART | [Sailing the Black Flag: articles](https://sailingtheblackflag.com/sources/pirate-articles-and-crew-agreements) |
| UAB | [UAB history journal: freedom and vengeance](https://digitalcommons.library.uab.edu/cgi/viewcontent.cgi?article=1127&context=vulcan) |
| CAREEN | [Piratedeck: careening](https://piratedeck.org/wiki/careening) |
| WORM | [Sailing the Black Flag: shipworm](https://sailingtheblackflag.com/themes/shipworm-and-environmental-damage) |
| UCA | [University of Central Arkansas paper: Nassau 1718](https://uca.edu/cahss/files/2020/07/Whitmore-CLA-2019.pdf) |
| AOG | [Silver and Sails: the 1717 pardon](https://silverandsails.com/topics/act-of-grace) |
| BRITWR | [Britannica: Woodes Rogers](https://britannica.com/place/Who-was-Woodes-Rogers-and-how-did-he-fight-piracy-in-The-Bahamas) |
| ROGERS | [Sailing the Black Flag: Rogers' despatches](https://sailingtheblackflag.com/collections/republic-of-pirates/rogers-and-the-end) |
| JNHT | [Jamaica National Heritage Trust: Port Royal](https://jnht.gov.jm/site_port_royal.php) |
| NOAA | [NOAA: 1715 fleet](https://aoml.noaa.gov/hurricane_blog/300th-anniversary-of-spanish-silver-fleets-fatal-encounter-with-a-hurricane) |
| SLAVE | [Slavery & Abolition: Black people under the black flag](http://tandfonline.com/doi/abs/10.1080/01440390802486473) |
| KINKOR | [Springer chapter (2022) citing Kinkor](https://link.springer.com/chapter/10.1007/978-3-030-85417-1_5) |
| BONNY | [Wikipedia: Anne Bonny](https://en.wikipedia.org/wiki/Anne_Bonny) |
| GDL | [Godot download page](https://godotengine.org/download/macos/) |
| GDA | [Godot release archive](https://godotengine.org/download/archive/) |
| GLIC | [Godot licence](https://godotengine.org/license/) |
| COMP | [Godot docs: compute shaders](https://docs.godotengine.org/en/stable/tutorials/shaders/compute_shaders.html) |
| REND | [Godot docs: renderers](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html) |
| REALENV | [Godot-RealisticEnvironments repository](https://github.com/itzMeerkat/Godot-RealisticEnvironments) |
| LWC | [Godot docs: large world coordinates](https://docs.godotengine.org/en/stable/tutorials/physics/large_world_coordinates.html) |
| OPT3D | [Godot docs: optimising 3D](https://docs.godotengine.org/en/4.6/tutorials/performance/optimizing_3d_performance.html) |
| T3DR | [Terrain3D releases](https://github.com/TokisanGames/Terrain3D/releases) |
| NAV2D | [Godot docs: 2D navigation](https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_introduction_2d.html) |
| ASG | [Godot docs: AStarGrid2D](https://docs.godotengine.org/en/stable/classes/class_astargrid2d.html) |
| BGL | [Godot docs: background loading](https://docs.godotengine.org/en/stable/tutorials/io/background_loading.html) |
| RES | [Godot docs: resources](https://docs.godotengine.org/en/stable/tutorials/scripting/resources.html) |
| SAVE | [Godot docs: saving games](https://docs.godotengine.org/en/stable/tutorials/io/saving_games.html) |
