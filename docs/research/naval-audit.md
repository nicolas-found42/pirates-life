# Naval audit follow-up

Measurements use the rules and test fixtures in this checkout. The PC records are from the offline GOG edition unless the source is separately identified. The evidence notes distinguish code-derived values, direct simulation probes and rendered play.

## #124 · Hold capacity and reserves · SEA-02

Keep the current holds. In On the Account, reserve hands occupy half a ton each and may use up to half the hull's hold. The extra commercial capacity can disappear long before you reach that reserve limit. A sloop with a 45 t hold, 10 t provisions and 30 reserves has 20 t of usable freight room, versus 35 t if she sails with no reserve. That makes the extra hands an explicit choice before a convoy engagement. Our mounted cannon use gunports, which is not how the original pooled cannon figure operates. Comparing tonnage as if it were effective freight in both games would misstate the opening trade balance.

The current columns show tons free with no crew beyond deck capacity, with 10 t of provisions, and with provisions and the maximum number of reserves permitted by that hull. Hammocks change deck capacity and permit moving additional crew above it, subject to the same reserve limits. The last column uses integer reserve spaces at 0.5 t each. The 10 t test is an identical load, not a claim about lasting the same number of days at sea.

| Hull | PC hold | Current hold retained | Provisioned | Provisioned and reserve-heavy |
| --- | ---: | ---: | ---: | ---: |
| War Canoe | 20 | 25 | 15 | 2.5 |
| Sloop | 40 | 45 | 35 | 12.5 |
| Brigantine | 60 | 70 | 60 | 25 |
| Coastal Barque | 60 | 70 | 60 | 25 |
| Fluyt | 80 | 95 | 85 | 37.5 |
| Merchantman | 100 | 120 | 110 | 50 |
| Frigate | 80 | 95 | 85 | 37.5 |
| Fast Galleon | 80 | 95 | 85 | 37.5 |
| Trade Galleon | 120 | 140 | 130 | 60 |
| Pinnace | 25 | 30 | 20 | 5 |
| Sloop of War | 50 | 60 | 50 | 20 |
| Brig | 70 | 80 | 70 | 30 |
| Barque | 70 | 80 | 70 | 30 |
| Large Fluyt | 100 | 115 | 105 | 47.5 |
| Large Merchantman | 120 | 140 | 130 | 60 |
| Large Frigate | 90 | 105 | 95 | 42.5 |
| War Galleon | 90 | 105 | 95 | 42.5 |
| Royal Galleon | 130 | 150 | 140 | 65 |
| Mail Runner | 30 | 35 | 25 | 7.5 |
| Royal Sloop | 60 | 70 | 60 | 25 |
| Brig of War | 80 | 95 | 85 | 37.5 |
| Ocean Barque | 80 | 95 | 85 | 37.5 |
| West Indiaman | 120 | 140 | 130 | 60 |
| East Indiaman | 140 | 165 | 155 | 72.5 |
| Ship of the Line | 100 | 115 | 105 | 47.5 |
| Flag Galleon | 100 | 115 | 105 | 47.5 |
| Treasure Galleon | 140 | 165 | 155 | 72.5 |

`NavalAuditTests.Supplies_guns_and_hands_have_bounded_transfers` fills the hold exactly and verifies that prize recruits and cargo cannot exceed it. Neither operation silently discards the previous payload.

## #125 · Seasonal wind · SEA-04

The English encyclopedia in the local offline GOG release describes the June–November hurricane season under black clouds at lines 2233–2237 and explains the increase in wind around a storm. This is evidence for the documented season. It supplies no measured storm rate.

The GOG 1.0.2.0 (30927) campaign direction update at `0x461e23–0x461ecc` moves one thirty-second of the angular difference toward an easterly target with difficulty-scaled variation. A damped random state supplies that variation. The calculation reads no calendar month or ship position. The equivalent decompilation is at local `all.c:172634–172642`. This is direct evidence against a seasonal direction shift or northwest norther in the inspected prevailing-wind update. The separate battle wind has a nominal 12 and a 4–20 band. [Battle handling research](2004-handling-and-battle.md)

The campaign strength readout instead comes from `0x45fa70`. It divides 128,000 by 4,000 plus the least weighted distance to the three moving cloud centers. Each of the two secondary centers adds a 2,000-unit distance penalty before the minimum. The observed movement and replacement of those centers uses local positions and randomness in the campaign routine at `0x46355c–0x463979`. The inspected cloud and strength paths do not reference month. A seasonal change in dark-storm frequency remains unverified because these checks do not cover every weather-related event or sample a full season.

Four local controlled GOG replays began from the same unmodified Journeyman 1660 `west-b` career. In disposable copies, set the ship and map cell off Havana (201, 193) or Guadeloupe (411, 105), and use the original tick 4,641 or tick 40,641 for the January and July pairs. Update both serialized clock fields and the display label for the July copies. All started with the same 270° course, raw starting speed 612 and the same ship and sails. The dates were visible on the live HUD. Read samples once the voyage clock began moving with no helm input. The direction and strength are the wind fields used by the HUD. Range endpoints may fall on different ticks within each run.

| Location and start | Observed ticks after loading | Wind from | Strength |
| --- | ---: | ---: | ---: |
| Off Havana, 24 January 1660 | 49–389 | 89.98–90.02° | 9–10 knots |
| Off Havana, 24 July 1660 | 36–544 | 90.06–90.63° | 7–8 knots |
| Off Guadeloupe, 24 January 1660 | 46–920 | 91.17–91.92° | 9–11 knots |
| Off Guadeloupe, 24 July 1660 | 15–870 | 91.31–92.01° | 13–18 knots |

The controlled dates share location, course and ship, and each replay has its own live cloud positions and random state. For example, Havana recorded 10 knots at a weighted cloud distance of 8,725 units. The eastern July replay recorded 18 knots at 2,995 units. Both match the distance calculation. All four bearings stayed close to east. These short observations support the direction routine, provide actual strength readings and leave the seasonal occurrence of hurricanes open.

Our own rules are deliberate. Campaign trade winds shift up to 16° either way over a year, regional winter northers apply in the northwest on a 19-day cycle, and June–November changes dark-storm rate and radius. The calculations are in `Passage.cs`, `World.AdvanceWeather` and `Weather.Step`.

## #126 · Tactical wind, dismasting and sail orders · SEA-05, SEA-06, SEA-11, SEA-42

Keep the source of the breeze continuous across the change of clock. Changing weather at the beginning of every fight would undermine the choice of where and how to give chase. The fixed 90° sample kept that direction from travel through battle and back in all eight across-wind/downwind runs with a pinnace or frigate, in clear seas and near the moving edge of a dark cloud. The first drawn transition moved neither heading nor position discontinuously in the simulated fixture. In clear weather sampled strength held at 1.000. The frigate crossing the storm path recorded 1.124 → 1.128 → 1.697. Other storm fixtures reached clear air by the end.

| Hull | Speed after 8 s at 0.7× | 1.0× | 1.3× | Identical-speed first helm tick, rig intact / gone |
| --- | ---: | ---: | ---: | --- |
| Pinnace | 21.727 m/s | 22.680 m/s | 23.632 m/s | 0.0299° / 0.0299° |
| Sloop | 17.643 m/s | 19.324 m/s | 21.005 m/s | 0.0168° / 0.0168° |
| Frigate | 12.762 m/s | 15.014 m/s | 17.266 m/s | 0.0104° / 0.0104° |

The heading samples use the same initial speed, full sail and a 60 Hz tick. A dismasted ship already loses drive and the tight-turn benefit from reduced sail, so adding input lag would make a damaged ship harder to control a second way. Ordinary wind retains the 0.7–1.3 strength band. Six gust cells add up to 0.35 each locally. A white squall multiplier can reach 1.32 and dark-cloud edge and core values reach 1.7 and 2.0 respectively at full strength. The storm core also does damage. Retain immediate reversal of sail orders. The sloop reversed a reef at 47.2% canvas and a hoist at 50.1%. Reload stayed at zero throughout sail work and advanced upon completion.

Reproduce with `Matched_handling_samples` and `Battle_clock_transition_does_not_replace_the_breeze` in `NavalAuditTests`.

## #127 · Shoals and inaccessible coastline · SEA-08, SEA-09

| Draught | Speed target in shoals | Damage from continuous exposure | Environmental hull limit |
| --- | ---: | --- | --- |
| Shallow | 100% | None | 12% for player and traffic |
| Medium | 70% | None | 12% for player and traffic |
| Deep | 40% | Configured 0.02 hull fraction per second at class top speed, scaled by actual speed, agility and hull protection | 12% for player and traffic |

An exposed rock can damage any draught. A rock impact in the real chart deals up to 14% hull damage from the square of inward travel, before strong frames. A coastline contact pushes the hull seaward and caps the ship at 25% of her class speed. The player's prompt identifies a named eligible landing first, warns about a grounded hull or damaging shoals when there is no landing, and offers no synthetic beach destination. This preserves the naval choice about draught without encouraging deliberately pushing onto the coast to enter a town.

The 12% floor applies only to environmental damage and cannot heal a hull already weaker from a fight. Verification uses the shipping tuning and `Ship.Move`, `Ship.Batter`, `StayAfloat`, plus the existing navigation and battery cases. The settlement art fallback work separately covers the broken landing sheet.

## #128 · Pursuit and escape · SEA-13, SEA-27, SEA-28, SEA-32

From 80 m behind an otherwise identical reduced-sail sloop across a fixed 90° wind, the full-sail sloop overtook in 15.667 s on all four difficulties. This is a matched motion comparison without steering AI. Keep equivalent hull physics at every setting. The pilot should be able to judge a chase by wind, damage and hull rather than having the same opposing vessel get faster when the player changes difficulty. Tougher settings change fire cadence and damaging-hit conversion.

Proud and Cautious captains, for example, seek 90 m and 130 m respectively, both hold fire until loaded, and can choose a different shot at their selected ranges. An escort chooses protection using the mission and threat. The fight indicator reports the selected hull, bearing of the guns and the breakaway threshold. A normal close attack starts at 380 m times clarity, while firing from outside battle requires the narrower of opening range and the shot's useful range. Battle starts in place. The test fixture crosses 900 m to 500 m, checks the separation counter reset by re-entry, crosses the shortened darkness threshold and resets separation by re-opening fire. `Engagement.Step` imposes a fort-range minimum of battery range plus 45 m and does so independently of other contacts. In a paired convoy fixture with fixed starting bearings the Proud merchant chose Outgun and fired from 95 m in 0.017 s. The Cautious merchant chose Flee and fired no shot through two seconds. In both fixtures the Steady armed escort joined the fight and fired from 115 m in 0.033 s. At 238 m a close chase and direct fire each kept both nearby ships and opened with the same position. Direct fire also discharged a round. At night near a 255 m fort battery, 290 m was still inside the breakaway minimum. Spacing to 320 m for ten seconds released the engagement. Native captures at 135 m show close chase and direct fire each supplying the live breakaway threshold and which side bears.

## #129 · Shipwright fittings · SEA-14 through SEA-19

Keep the current modifiers. Each purchase alters a different decision and multiple fittings and specialists can combine on our ship. A single fitting which also matched every original benefit would diminish those decisions. The selected yard now explicitly states both bronze cannon benefits.

| Check | Controlled observation or shipped calculation |
| --- | --- |
| Copper plating | On the first equal-speed helm tick the pinnace turned 0.0299° plain and 0.0365° plated. The frigate turned 0.0104° plain and 0.0126° plated. Commanded turn-rate factor is 1.22. A 30° turn took 0.983 s plain and 0.883 s plated on the pinnace, and 2.033 s and 1.767 s on the frigate. |
| Cotton sails | Measured fair-wind sloop 19.324 m/s plain, 21.836 cotton only and 25.233 stacked with clean hull and a Navigator at skill 2. Hull and Navigator bonuses multiply. |
| Fine powder | Round, chain and grape nominal reach changes 240/120/80 m → 276/138/92 m. At 60 m the matched round hit took 0.1298 hull plain and 0.1493 with powder. A chain hit took 0.0888 sail plain and 0.1021 with powder. Grape cost three hands in both. The short-shot carry floor remains 40 m. |
| Bronze cannon | 10° nominal aiming gate becomes 12.5°. Spread becomes 80% of plain guns at the same aim. Bronze and Gunnery together widen the aiming gate to 15°. Across 96 matched seeds the maximum observed spread was 4.969° plain, 3.975° with bronze and 3.313° with both. |
| Strong frames | Across 96 matched hits cumulative hull fraction removed fell from 19.560 to 15.648. Total crew casualties stayed at 440. A Surgeon or Medicine specialty is the separate route to protecting crew. |
| Hammocks | The stock sloop goes from 75 to 90 deck berths. Adding its 45 possible reserve places uses 22.5 t of the 45 t hold under either setup. |

The handling test isolates one change at a time. Existing shipwright tests verify different shot range on live rounds and stat ownership through flagship changes. The powder and strong-frame figures are measurements from matched tests with each fitting the sole change. The original comparison remains a difference in how the benefits are defined.

## #130 · Starting ammunition and market stock · SEA-20, SEA-39

All openings use round shot until the appropriate hardware is fitted. Continue to let a new captain earn special ammunition by finding a yard. Tortuga sells both. The simulated chain quote was 69 pesos and one day for the fixture sloop. Antigua quoted 84 pesos and one day, subject to the listed availability of the actual yard. The original 1660 English start had chain and grape in the recorded opening. Our comparable start uses a better-armed brigantine, so fitting gate and starting gun count must be compared jointly.

| Port | Supplied merchant quote | Quote after stock depleted | Observed stock after three days |
| --- | --- | --- | ---: |
| Tortuga | 7 cannon at 29 pesos | 56 pesos, unavailable | 1 |
| Antigua | 7 cannon at 36 pesos | 62 pesos, unavailable | 1 |

Each port's ordinary cannon stock is bounded, moves toward its normal stock by one unit every three calendar days and does not consume the merchant's munitions stock. The yard independently quotes replacement mounts as part of its repair route. Replacing all twelve mounts on the fixture sloop took three days at either yard. The per-mount prices were 25 pesos in Tortuga and 28 in Antigua. `CannonTradeTests` cover zero funds, full gunports, save/load and rank-rated yard charges. `FittingTests` exercise Tortuga upgrades, different ships' fittings after shifting the flag and successful selection of the unlocked shot.

## #131 · Prize fittings and gun salvage · SEA-21, SEA-38

The victory panel lists the special-shot equipment actually carried by the defeated captain. It stays on the captured hull. The master gunner's accuracy or morale and the captain's temperament do not transfer as equipment. If the flagship has free mounts, taking guns shows how many each side will have. The operation immediately removes them from the prize's surviving hardware record and never buys them from the town or touches cargo. The tested 5-gun prize with 3 open mounts leaves two aboard and cannot be stripped twice by repeating the action. The saved flagship kept its resulting gun count after the prize was scuttled. A separate native capture went from sail through surrender to the ordinary prize screen, where six cannon from the captured pinnace could move directly into six empty flagship mounts. The same screen showed seven willing hands and their deck or reserve allocation.

## #132 · Two-target aim, ripple timing and difficulty · SEA-22 through SEA-25

A deliberate target still wins. The automatic broadside prefers an active ship with a useful firing solution over a nearer ship outside the arc. In a controlled chart the target 60 m ahead lost automatic priority to the opponent 80 m to port. An explicit selection still targeted the bow contact. The HUD shows the chosen ship, broadside side and whether she bears.

The fixed 10° nominal aim gate and temperament-driven aimed share remain independent of difficulty. At a Proud 30% aiming share the matched reference is a single incoming round from 90 m. Ship motion is disabled and hits in this fixture cause hull damage. See the accompanying `Matched_incoming_rounds_show_collision_and_damage_conversion` test for the 128 deterministic seeds per condition. The collision-only control yielded 102 damaging contacts out of 128. The four standard conversion settings produced 32, 45, 50 and 58 damaging contacts respectively. Damage eligibility rises from 30% to 37.5%, 43.5% and 49.5% across the four difficulties, with the hit-only control using a 100% conversion setting. Keep this layer separate so harder gunnery does not silently change the player's aim gate or navigation.

The 24-gun broadside ran across 0.750 s in the 60 Hz fixture. Starting with a ready battery and setting chain and helm during the ripple did not change the shot already committed. Reducing the firing ship to two mounted guns or removing the target after ten updates stopped each sample at six discharges (0.150 s). Shared reload persists across sides. Reefing and hoisting pause reload.

| Sloop crew | Ordinary reload | Our Gunner skill 2 | Landsman enemy | Able Seaman enemy | Sea Dog enemy | Terror enemy |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 8 | 29.760 s | 25.655 s | 37.200 s | 29.760 s | 25.655 s | 22.545 s |
| 75 | 5.952 s | 5.131 s | 7.440 s | 5.952 s | 5.131 s | 4.509 s |

These reload values are derived from the measured formula with fixed hands. The two player columns apply at every difficulty. Only the opposing load timer uses the difficulty factor. If a gun or a crew member is lost while loading, the subsequent steps use the new condition.

## #133 · Securing a surrendered prize and grappling · SEA-30, SEA-31

The HUD gives the 60 m approach range for taking a struck ship. Reaching that distance secures it and removes that surrendered hull from the active surface battle. In the two-opponent regression the nearer ship struck 52 m away, the prize sheet opened and the enemy 180 m away remained engaged throughout the choice. Letting the captured crew go resumed their separate voyage. When the second engagement expired out of range, the released hull stayed afloat, the prize sheet stayed closed and the career could be saved. The campaign retains the tactical choice deck when we initiate and the defensive scene when they board. On contact the message now names whose party goes across. Cutting free sets the existing grace interval and pushes the ships apart as space permits. The encounter remains continuous through the player's subsequent choices. The player-led fixture sheered off, reached at least 40 m separation and retained control even when placed back in immediate contact. A seeded set of three enemy-led defensive scenes likewise returned the helm and opened the gap after a successful cut. Passing contact and contact while the grapple grace interval is active display different sailing messages.

## #134 · Third-party projectile investigation · SEA-34

Source inspection of the original's firing routine at `all.c` lines 173950–174017 shows that it picks from four opposing-group battle records gated by their active bit. The collision loop at lines 10290–10323 also walks a fixed battle roster and checks active bits. The second opponent in a flotilla fits that roster. The inspected setup and collision code do not establish a political relationship or show an unrelated vessel being imported into a fight. No matched original save was available with a third-party vessel present, so allied or neutral hits and their standing consequences in that edition remain unverified.

Our fixed fixture used a 76 m third party in front of the 95 m target. Both neutral and allied variants lost 6.66% hull at tick 90, with the target intact. This demonstrates collision eligibility. The fixture lacks a career standing ledger. An active enemy sinking receives opponent credit through the career path. It does not establish a standing penalty for a nonfatal third-party hit. Friendly prizes take casualty and damage accounting through their own crew path.

A second test used a live career and ordinary round-shot damage distribution. Start seed 7 with peace events suppressed, leave port and retain the first Spanish merchant and the first English merchant. Set the flagship at (4300, 1230), heading 0, and place the Spanish merchant 95 m east and the English merchant 76 m east. Engage Spain with the clock cut and no wind. Run once with the English hull outside the fight and once with its captain joined against the target. Keep the bearings fixed and fire twelve guns at the Spanish ship with aiming set to 100. Read the hit events and all four standings for three seconds after firing.

| English vessel | Player shot killing crew | Crew | Sail condition | Hull condition |
| --- | ---: | --- | --- | --- |
| Outside the fight | Tick 89 | 37 → 33 | 100% → 87.22% | 100% |
| Allied with the player | Tick 104 | 37 → 33 | 100% → 95.95% | 100% |

In both trials, the ledger just after engagement and at the end read England −0.5, France 1.75, Spain −5 and Netherlands −0.5. Later rounds reached the Spanish target in both. Neither observation establishes what an outright sinking or a later diplomatic event would do.

## #135 · Survivors and volunteers · SEA-36, SEA-44

After an opponent sinks within 120 m, a boat can carry up to one quarter of the people still aboard, capped at 12. The offer waits for the engagement to end and for the prize sheet to close. If boats are outside reach by then, the captain cannot take their people. The sink tally excludes people already knocked overboard by earlier gunfire, so swimmer pickups and boats draw from separate parts of the crew count. A 24-person wreck offered six hands in the probe. Accepting added six once and declining left the original crew untouched. The capture screen separately shows how many remaining volunteers will fit on deck and in reserve. Taking volunteers reduces the count aboard the prize before it is let go. At morale 95 and reputation 1.2 the 30-person prize yielded twelve volunteers and the nine-person prize yielded three. With one deck berth and half a ton free for a reserve berth, two signed and a repeat attempt was refused.

## #136 · Ordinary traffic identity and armament · SEA-41, SEA-43

The four naval name pools add five original names apiece. England now has 46 merchant / 19 naval, France 44 / 19, Spain 72 / 25 and the Netherlands 50 / 19. Pirates draw from their separate 24-name pool. Generic ships avoid all occupied ship names and story and rival ship names case-insensitively. Pool exhaustion appends and advances a unique vessel suffix. The exhaustion test fills every flag and role pool with prize names, then checks its suffix against those held hulls and against reserved story and rival names. A separate test retains the captured ship name through a save and flagship change.

| Hull | Ordinary merchant hands before normal rounding | Typical armed hands before normal rounding | Merchant guns | Armed guns |
| --- | --- | --- | --- | --- |
| Sloop | 20.6–41.3 | 37.5–75 | 4–6 | 6–12 |
| Merchantman | 34.4–68.8 | 62.5–125 | 4–8 | 8–16 |
| War galleon | 55–110 | 100–200 | 8–16 | 16–32 |

This table compares 50–100% manning bounds before the actual minimum and integer round. Individual temperaments restrict those bounds further, and a unique or re-purposed ship may carry more than an ordinary merchant of the same class. Their gun allotment need not fall when they take on cargo or arrive in port. This lowers the ordinary counterfire risk without making a merchant automatically surrender and without changing navy armament. The sample validates seeded generic launch records against both class limits and role-specific maxima.

## #138 · Hull silhouettes and rig condition · ART-04

The view keeps one rig state across both models and reserves a 32 m range around the model switch to avoid flicker. A flag keeps its white surrender texture during a livery change. Both changes are renderer-only. Automated inspection opened all 54 near and far GLB packages, checked the rig, flag anchor and cloth, damage cues and sail node pairs, and found those components in every package. The pinnace contains two yard nodes, the sloop four and the war galleon eleven in each respective model. The geometry uses a separate pared-down mesh at distance. The simulation still owns heading, sail order, speed and damage.

Use the exported test fixtures with `tools/capture`, loading the 1, 0.42 and 0 rig-condition saves. At low detail, steer the camera through the switch with X and back with Z. Reduced sail is a separate control (S) on a standing rig. A separate 1440×900 render sequence verified full, reduced near and reduced far on the pinnace, sloop and war galleon. Compare one ship family to another at the same angle and distance and confirm that a stationary flag remains tied to the hull when a mast is gone. The nine rendered combinations at 1440×900 covered each representative hull with 100%, 42% and 0% rig. The 0% fixture kept the mast absent while zooming out and back. The rig inspection does not establish a per-hull fresh dismasting animation or a stock PC graphical match.


### Repeat the naval probes

From the repository root, use isolated output for fixtures and native embedded rendering with dummy audio.

```sh
audit_out="$(mktemp -d)"
OTA_NAVAL_VIEW_FIXTURES="$audit_out" dotnet test --project tests/OnTheAccount.Tests -- --filter-query '/*/*/NavalAuditTests/*' --output detailed
tools/capture "$audit_out/prize" --movie --open-file="$audit_out/prize.career" --keys=Tab@1.05,F@1.52 --shots=1.38,3.1,5.4 '--options={"teaching":false}'
tools/capture "$audit_out/rig" --open-file="$audit_out/war_galleon-0.career" --keys=X@1.7-3.4,Z@4.4-6.2 --shots=1.5,3.8,6.4 '--options={"objectDetail":0,"teaching":false}'
```
