# On the Account · Game audit results

[Tracker #56](https://github.com/nicolas-found42/pirates-life/issues/56) compares the 2004 PC material with [the audited game](https://github.com/nicolas-found42/pirates-life/tree/6235bed4ddf26ace136c6bc6a827959240f4ee69). Each issue below links to its acceptance checklist. The notes link to decisions, examples, tests and outstanding observations. An implemented rule, a controlled demonstration and a complete playthrough provide different evidence. Rows are a record of work, not a blanket claim of acceptance.

The 99 child issues cover 303 distinct findings. Four bug reports cover seven findings. The other issues contain 85 design proposals and ten investigations. The parent also holds 20 existing matches and 42 additions. The coverage check counted each of the 365 identifiers once.

## Verifying this change

- Run `dotnet test --project tests/OnTheAccount.Tests` and `dotnet build game/OnTheAccount.csproj`. The integrated Mac run passed 1,279 tests with no skips and built with no warnings.
- Run `python3 tools/check-scene-art.py` for all 15 distinct referenced illustrations. The [missing-picture exercise](illustration-audit.md) separately removes one image from a temporary copy.
- Use the [capture recipes](controls-audit.md), [audio checks](../audio.md) and [Mac export verifier](../../README.md#standalone-mac-build) for the rendered game, tracks and installation. The recordings use private save folders and dummy audio.
- The [controls report](controls-audit.md) distinguishes software DualSense input, native Linux window moves between virtual monitors, offline audio measurements and Mac Launch Services tests. The individual investigations separate observed PC results from branch analysis and unknown outcomes.

## Reproduced defects

[Implementation or test entry point](../../game/scripts/career/CareerHud.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#57](https://github.com/nicolas-found42/pirates-life/issues/57) · [controls](controls-audit.md) | RUN-04 | Fixed the pad overlap. Tested all four scales and clicked Quests at 150%. |
| [#58](https://github.com/nicolas-found42/pirates-life/issues/58) · [illustration](illustration-audit.md) · [adventure](adventure-audit.md) | RUN-01, RUN-02, RUN-03, RUN-06 | Supplied the missing expedition scene, protected the text fallback and added a CI guard. Visited all four cities and checked their saved results. |
| [#59](https://github.com/nicolas-found42/pirates-life/issues/59) · [controls](controls-audit.md) | RUN-05 | Separated R3 figures from R1 chase. Held inputs, menu transitions, remapping, resetting and restarting passed with a simulated DualSense. |
| [#60](https://github.com/nicolas-found42/pirates-life/issues/60) · [equipment](equipment-audit.md) | KIT-37 | Corrected all 27 nominal speeds and verified the War canoe at 24.2 m/s. |

## Boarding, courtship, cover and landing

[Implementation or test entry point](../../game/scripts/career/ShoreWalkSheet.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#61](https://github.com/nicolas-found42/pirates-life/issues/61) · [actions](actions-audit.md) | ACT-01, ACT-02, ACT-03, ACT-04, ACT-30 | Added optional combat exchanges, readable rush and advantage and a way back to the crew fight. |
| [#62](https://github.com/nicolas-found42/pirates-life/issues/62) · [actions](actions-audit.md) | ACT-08 | Added an untimed social rehearsal. It leaves the actual courtship decisions with the player. |
| [#63](https://github.com/nicolas-found42/pirates-life/issues/63) · [actions](actions-audit.md) | ACT-09, ACT-10, ACT-11, ACT-12 | Added the quay and back lane, a cover-specific errand and an optional wait before a single escape attempt. |
| [#64](https://github.com/nicolas-found42/pirates-life/issues/64) · [actions](actions-audit.md) | ACT-13, ACT-14, ACT-05 | Added a controllable shore party with bearings, a local map and a route to landward assault. |
| [#65](https://github.com/nicolas-found42/pirates-life/issues/65) · [actions](actions-audit.md) | ACT-17, ACT-18, ACT-19, ACT-20, ACT-21, ACT-22, ACT-23, ACT-24 | Added a tactical drill. At Baracoa the gate took four orders and three simulated casualties. Keep the normal assault available. |
| [#66](https://github.com/nicolas-found42/pirates-life/issues/66) · [actions](actions-audit.md) | ACT-25, ACT-31 | The settlement and offer show the same payment and adjusted Word gain. A refused arrival explains the closure and possible cover. |
| [#67](https://github.com/nicolas-found42/pirates-life/issues/67) · [actions](actions-audit.md) | ACT-28 | **PC investigation.** Nevis accepted a same-day attack after the French capture on 22 January 1660. After the player victory, the first repeat tested on 3 February was available. Our 90-day rule applies to player actions. |
| [#68](https://github.com/nicolas-found42/pirates-life/issues/68) · [actions](actions-audit.md) | ACT-29 | **PC investigation.** Both ordinary defeats returned the flagship with survivors and no jail. The one-pirate attack against an empty garrison won immediately. No low-survivor defeat was demonstrated. |

## Adventures and exploration

[Implementation or test entry point](../../src/OnTheAccount.Sim/Careers/Career.CacheSearch.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#69](https://github.com/nicolas-found42/pirates-life/issues/69) · [adventure](adventure-audit.md) | ADV-01, ADV-02, ADV-03, ADV-04, ADV-05, ADV-06 | Followed both witness choices into the Good Intent route. The record preserves each unfinished branch at retirement. |
| [#70](https://github.com/nicolas-found42/pirates-life/issues/70) · [adventure](adventure-audit.md) | ADV-08, ADV-09, ADV-10, ADV-11, ADV-12, ADV-15, ADV-38 | Added invitation, gift and dispute consequences. Clothing can open a conversation without erasing trust requirements. |
| [#71](https://github.com/nicolas-found42/pirates-life/issues/71) · [adventure](adventure-audit.md) | ADV-16, ADV-17 | Followed the named shore rescue through the home-port reunion. Boarding instead prevents a second rescue or reward. |
| [#72](https://github.com/nicolas-found42/pirates-life/issues/72) · [adventure](adventure-audit.md) | ADV-18 | Composed a dedicated wedding scene from saved partners, port and officiant. Replaying uses the recorded day. |
| [#73](https://github.com/nicolas-found42/pirates-life/issues/73) · [adventure](adventure-audit.md) | ADV-19, ADV-20, ADV-22 | Varied warrants and surfaced the stakes of apprehension and failure. |
| [#74](https://github.com/nicolas-found42/pirates-life/issues/74) · [adventure](adventure-audit.md) | ADV-23, ADV-24, ADV-25, ADV-26, ADV-27, ADV-28 | Added partial-map deduction and directed searches with persistent cache progress. |
| [#75](https://github.com/nicolas-found42/pirates-life/issues/75) · [adventure](adventure-audit.md) | ADV-30, ADV-31, ADV-32, ADV-33 | Connected clues, course setting and alternate landing routes. Checked all four sites, including decline, reload and replay. |
| [#76](https://github.com/nicolas-found42/pirates-life/issues/76) · [adventure](adventure-audit.md) | ADV-39 | **PC investigation.** Verified the PC boarding and shore branches. Deliberate sinking with the hostage aboard remains unobserved. |

## The career and its ending

[Implementation or test entry point](../../src/OnTheAccount.Sim/Careers/Career.Embarkation.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#77](https://github.com/nicolas-found42/pirates-life/issues/77) · [career](career-audit.md) | CAP-01, CAP-02, CAP-03, CAP-04, CAP-05 | Made the starting era, flag, berth, captain and actual opening resources visible together. |
| [#78](https://github.com/nicolas-found42/pirates-life/issues/78) · [career](career-audit.md) | CAP-06, CAP-07, CAP-08, CAP-09, CAP-10, CAP-11, CAP-20 | Exposed difficulty and specialty effects. Keep the four difficulty bands and their different pressure and combat modifiers. |
| [#79](https://github.com/nicolas-found42/pirates-life/issues/79) · [career](career-audit.md) | CAP-12, CAP-13 | Showed age, wounds, recovery and the era-specific deadline. Keep the bounded career length. |
| [#80](https://github.com/nicolas-found42/pirates-life/issues/80) · [career](career-audit.md) | CAP-14, CAP-15, CAP-16, CAP-17, CAP-18, CAP-19 | Reconciled the division forecast, protected balance, retained assets, refit time and actual payout. |
| [#81](https://github.com/nicolas-found42/pirates-life/issues/81) · [career](career-audit.md) | CAP-22, CAP-23, CAP-24, CAP-25, CAP-26 | Distinguished holdings from peak accomplishments and explained the sources and thresholds of fame. |
| [#82](https://github.com/nicolas-found42/pirates-life/issues/82) · [career](career-audit.md) | CAP-27, CAP-28, CAP-29 | Connected occupational outcomes and retirement text to the captain’s deeds. |
| [#83](https://github.com/nicolas-found42/pirates-life/issues/83) · [career](career-audit.md) | CAP-31, CAP-32 | Made comparison and removal of retirement records explicit and preserved legacy record identity. |
| [#84](https://github.com/nicolas-found42/pirates-life/issues/84) · [career](career-audit.md) | CAP-33, CAP-34, CAP-35, CAP-36, CAP-37, CAP-38 | Explained loss, recovery, captivity and return costs, including the shorter wait with a loyal shipmate. |

## Fleets, commerce and crew

[Implementation or test entry point](../../game/scripts/career/PortSheets.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#85](https://github.com/nicolas-found42/pirates-life/issues/85) · [commerce](commerce-audit.md) | CO-01, CO-02, CO-03, CO-04, CO-05 | Added flagship exchange, naming and scuttling previews. Keep six total hull slots to preserve the command trade-off. |
| [#86](https://github.com/nicolas-found42/pirates-life/issues/86) · [commerce](commerce-audit.md) | CO-08, CO-09, CO-10 | Quoted work against the selected ship and preserved purse and condition when the quote is canceled. |
| [#87](https://github.com/nicolas-found42/pirates-life/issues/87) · [commerce](commerce-audit.md) | CO-11 | **PC investigation.** The PC article describes occasional hull sales. The inspected visit and action dispatch do not establish a completed purchase. |
| [#88](https://github.com/nicolas-found42/pirates-life/issues/88) · [commerce](commerce-audit.md) | CO-12, CO-13, CO-14, CO-15, CO-36 | Made mixed-lot proceeds, available stock and the hold limit inspectable before sale. |
| [#89](https://github.com/nicolas-found42/pirates-life/issues/89) · [commerce](commerce-audit.md) | CO-17 | Separated permission to dock from permission to trade and showed the reason for a refusal at the counter. |
| [#90](https://github.com/nicolas-found42/pirates-life/issues/90) · [commerce](commerce-audit.md) | CO-19, CO-38 | Added recruitment forecasts that use local supply, space and crew conditions. |
| [#91](https://github.com/nicolas-found42/pirates-life/issues/91) · [commerce](commerce-audit.md) | CO-20, CO-21, CO-22, CO-23 | Exposed food draw, desertion and mutiny risks. Keep proportional ration savings without stock decay. |
| [#92](https://github.com/nicolas-found42/pirates-life/issues/92) · [commerce](commerce-audit.md) | CO-24, CO-25, CO-27 | Made hiring and active posts legible. Keep six posts and flagship field repairs so independent command has a real cost. |
| [#93](https://github.com/nicolas-found42/pirates-life/issues/93) · [commerce](commerce-audit.md) | CO-30 | Added a local watch interruption that affects tavern recruitment. |
| [#94](https://github.com/nicolas-found42/pirates-life/issues/94) · [commerce](commerce-audit.md) | CO-31, CO-33, CO-34, CO-35 | Connected dated port reports and cargo leads to their destinations on the chart. |

## Equipment, manual and practice

[Implementation or test entry point](../../src/OnTheAccount.Sim/Careers/Encyclopedia.Guides.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#95](https://github.com/nicolas-found42/pirates-life/issues/95) · [equipment](equipment-audit.md) | KIT-01, KIT-02, KIT-03, KIT-04 | Applied personal combat equipment to close fighting and gave the player feedback on its effect. |
| [#96](https://github.com/nicolas-found42/pirates-life/issues/96) · [equipment](equipment-audit.md) | KIT-05, KIT-06 | Distinguished dress eligibility and footwear effects from relationship progress and trust. |
| [#97](https://github.com/nicolas-found42/pirates-life/issues/97) · [equipment](equipment-audit.md) | KIT-07, KIT-08, KIT-09 | Compared monthly stock, tier costs and small-port purchases. Recorded a 75-peso captain forecast on both settings, a seven-gold Apprentice trading gain and a ten-gold Journeyman division. These were different voyages. |
| [#98](https://github.com/nicolas-found42/pirates-life/issues/98) · [equipment](equipment-audit.md) | KIT-10, KIT-15, KIT-17, KIT-18 | Explained equipment effects on gifts, cooperation and cover where those decisions occur. |
| [#99](https://github.com/nicolas-found42/pirates-life/issues/99) · [equipment](equipment-audit.md) | KIT-11, KIT-12, KIT-13, KIT-14, KIT-16 | Made navigational, weather and voyage benefits measurable under controlled conditions. |
| [#100](https://github.com/nicolas-found42/pirates-life/issues/100) · [equipment](equipment-audit.md) | KIT-19, KIT-20, KIT-21 | Clarified personal property loss and escape options following capture. |
| [#101](https://github.com/nicolas-found42/pirates-life/issues/101) · [equipment](equipment-audit.md) | KIT-22 | Connected the sea chest to the captain’s papers and individual equipment entries. |
| [#102](https://github.com/nicolas-found42/pirates-life/issues/102) · [equipment](equipment-audit.md) | KIT-23, KIT-24, KIT-25, KIT-26, KIT-27, KIT-28, KIT-29, KIT-30, KIT-36 | Linked 207 articles, including twelve outcome pages, live port and rank reports, current offers and measured hull performance. |
| [#103](https://github.com/nicolas-found42/pirates-life/issues/103) · [equipment](equipment-audit.md) | KIT-32 | **PC investigation.** Identified five archived bonuses. The fresh and post-retirement encyclopedia tests both opened the normal index. A playable shortcut or unlock predicate remains unknown. |
| [#104](https://github.com/nicolas-found42/pirates-life/issues/104) · [equipment](equipment-audit.md) | KIT-33, KIT-34, KIT-35 | Made ship and boarding practice repeatable without career changes. Traced unused PC practice cases separately from the ordinary dance and its timed footwork cue. |

## Harbours and shipping

[Implementation or test entry point](../../src/OnTheAccount.Sim/Careers/Career.MinorHarbour.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#105](https://github.com/nicolas-found42/pirates-life/issues/105) · [world](world-audit.md) | MAP-03, MAP-38 | Applied era-specific active harbours to new careers while preserving the ports of older saves. |
| [#106](https://github.com/nicolas-found42/pirates-life/issues/106) · [world](world-audit.md) | MAP-04, MAP-05 | Added departure bearings and checked navigability against real chart geometry. |
| [#107](https://github.com/nicolas-found42/pirates-life/issues/107) · [world](world-audit.md) | MAP-06, MAP-07, MAP-08 | Added inland travel costs and the choice to remain aboard. Verified both sides of Panama’s approach. |
| [#108](https://github.com/nicolas-found42/pirates-life/issues/108) · [world](world-audit.md) | MAP-09, MAP-14, MAP-15 | Made settlement and traffic selection respect active crowns and routes. |
| [#109](https://github.com/nicolas-found42/pirates-life/issues/109) · [world](world-audit.md) | MAP-16, MAP-17 | Opened local taverns at eligible minor landings with news, recruitment and trading. |
| [#110](https://github.com/nicolas-found42/pirates-life/issues/110) · [world](world-audit.md) | MAP-18, MAP-19 | Added minor repairs, prize sales and stocked-haven hammock fitting. Major fittings stay with major yards. |
| [#111](https://github.com/nicolas-found42/pirates-life/issues/111) · [world](world-audit.md) | MAP-20, MAP-27, MAP-28, MAP-29 | Sent raids and colonial parties through the world so outcomes depend on reaching their targets. |
| [#112](https://github.com/nicolas-found42/pirates-life/issues/112) · [world](world-audit.md) | MAP-21, MAP-22, MAP-23, MAP-24, MAP-25, MAP-26, MAP-30, MAP-39 | Civic escorts use the launch berth and the same departure date as the offer. Verified arrival, loss and refusal branches including a shared harbour. |
| [#113](https://github.com/nicolas-found42/pirates-life/issues/113) · [world](world-audit.md) | MAP-31, MAP-32, MAP-34 | Distinguished assembly, old sightings and blockades. Convoy ships can divert after a port changes hands. |
| [#114](https://github.com/nicolas-found42/pirates-life/issues/114) · [world](world-audit.md) | MAP-33 | **PC investigation.** Followed one Spanish Treasure Fleet hull from 859 to 2,476 gold. Cartagena dwell was 7.4–15 days. Matched port and control wealth held steady across the measured stops. Prize proceeds after combat remain unobserved. |

## Crowns and rival captains

[Implementation or test entry point](../../src/OnTheAccount.Sim/Careers/Career.PirateStandings.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#115](https://github.com/nicolas-found42/pirates-life/issues/115) · [politics](politics-audit.md) | POL-01, POL-02, POL-03, POL-04, POL-05, POL-45, POL-46 | Connected crown audiences to lawful targets, fees, service progression and first investiture. |
| [#116](https://github.com/nicolas-found42/pirates-life/issues/116) · [politics](politics-audit.md) | POL-07, POL-14, POL-15, POL-24 | Reported known diplomatic dates, expired news and consequences of divided loyalty. |
| [#117](https://github.com/nicolas-found42/pirates-life/issues/117) · [politics](politics-audit.md) | POL-08, POL-09, POL-10, POL-11, POL-12 | Compared promotion benefits in a voyage and added two pages of crown ranks. |
| [#118](https://github.com/nicolas-found42/pirates-life/issues/118) · [politics](politics-audit.md) | POL-16, POL-17, POL-18, POL-19, POL-20, POL-21 | Made harbour restrictions and hunter pursuit conditions visible. |
| [#119](https://github.com/nicolas-found42/pirates-life/issues/119) · [politics](politics-audit.md) | POL-25 | Explained escort distance credit, departure requirements, diversion and arrival. |
| [#120](https://github.com/nicolas-found42/pirates-life/issues/120) · [politics](politics-audit.md) | POL-26 | **PC investigation.** The refugee escorts drew one and two new attackers. A controlled approach confirmed the first hunter engaged the settler ship. The treaty escorts had no linked attacker at departure. Our game redirects existing traffic. |
| [#121](https://github.com/nicolas-found42/pirates-life/issues/121) · [politics](politics-audit.md) | POL-31, POL-32, POL-37 | Preserved first settlement credit and distinguished a waiting rival from a closed objective. |
| [#122](https://github.com/nicolas-found42/pirates-life/issues/122) · [politics](politics-audit.md) | POL-33, POL-34, POL-35, POL-36, POL-40, POL-42 | Explained deed scores, rank and settled rival credit across retirement and reload. |
| [#123](https://github.com/nicolas-found42/pirates-life/issues/123) · [politics](politics-audit.md) | POL-38, POL-39, POL-43, POL-44 | Distinguished home bases, recent sightings and reported destinations from confirmed vessel information. |

## Ships, encounters and prizes

[Implementation or test entry point](../../tests/OnTheAccount.Tests/NavalAuditTests.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#124](https://github.com/nicolas-found42/pirates-life/issues/124) · [naval](naval-audit.md) | SEA-02 | Compared capacities across hull classes. Keep the existing cargo trade-offs and reserve space. |
| [#125](https://github.com/nicolas-found42/pirates-life/issues/125) · [naval](naval-audit.md) | SEA-04 | **PC investigation.** Replayed January and July off Havana and Guadeloupe. The measured easterlies varied with random drift. Strength followed nearby clouds. These runs do not establish seasonal storm frequency. |
| [#126](https://github.com/nicolas-found42/pirates-life/issues/126) · [naval](naval-audit.md) | SEA-05, SEA-06, SEA-11, SEA-42 | Measured sailing and damage. Keep continuous wind and the same physical rules across difficulties. |
| [#127](https://github.com/nicolas-found42/pirates-life/issues/127) · [naval](naval-audit.md) | SEA-08, SEA-09 | Clarified draught, shoal risk, grounding and safe approaches. Checked real chart hazards. |
| [#128](https://github.com/nicolas-found42/pirates-life/issues/128) · [naval](naval-audit.md) | SEA-13, SEA-27, SEA-28, SEA-32 | Improved target visibility and the distinction between pursuit, commitment and leaving a fight. |
| [#129](https://github.com/nicolas-found42/pirates-life/issues/129) · [naval](naval-audit.md) | SEA-14, SEA-15, SEA-16, SEA-17, SEA-18, SEA-19 | Measured fitting effects in isolation. Keep separate trade-offs for the helm, sails, guns and protection. |
| [#130](https://github.com/nicolas-found42/pirates-life/issues/130) · [naval](naval-audit.md) | SEA-20, SEA-39 | Separated early special-shot access, shot selection and replacement cannon costs. |
| [#131](https://github.com/nicolas-found42/pirates-life/issues/131) · [naval](naval-audit.md) | SEA-21, SEA-38 | Preserved captured fittings and let the player transfer guns into available mounts. |
| [#132](https://github.com/nicolas-found42/pirates-life/issues/132) · [naval](naval-audit.md) | SEA-22, SEA-23, SEA-24, SEA-25 | Compared target selection, assisted aim, ripple and reload. Difficulty affects opponents without changing basic ship motion. |
| [#133](https://github.com/nicolas-found42/pirates-life/issues/133) · [naval](naval-audit.md) | SEA-30, SEA-31 | Allowed a surrendered prize to be secured while another opponent remains, with explicit boarding context. |
| [#134](https://github.com/nicolas-found42/pirates-life/issues/134) · [naval](naval-audit.md) | SEA-34 | **PC investigation.** Confirmed active opposing roster slots. Unrelated and allied PC fixtures were unavailable. In our game both intervening ships lost four hands and suffered sail damage with no immediate standing change. |
| [#135](https://github.com/nicolas-found42/pirates-life/issues/135) · [naval](naval-audit.md) | SEA-36, SEA-44 | Bounded recruitment from survivors by proximity, availability and crew space. |
| [#136](https://github.com/nicolas-found42/pirates-life/issues/136) · [naval](naval-audit.md) | SEA-41, SEA-43 | Separated ordinary trader armament from armed traffic and improved vessel identity. |

## Visual checks

[Implementation or test entry point](../../game/scripts/career/ShipyardInspection.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#137](https://github.com/nicolas-found42/pirates-life/issues/137) · [controls](controls-audit.md) | ART-02, ART-03 | Added fame, speed units, relevant target information, load and arc cues at both tested sizes. |
| [#138](https://github.com/nicolas-found42/pirates-life/issues/138) · [naval](naval-audit.md) | ART-04 | Kept rig damage coherent across detail levels. Inspected three representative families and checked 54 model packages. |
| [#139](https://github.com/nicolas-found42/pirates-life/issues/139) · [commerce](commerce-audit.md) | ART-05, ART-06 | Showed port identity and grouped available services on arrival. |
| [#140](https://github.com/nicolas-found42/pirates-life/issues/140) · [commerce](commerce-audit.md) | ART-07, ART-08 | Added character and offer context for tavern and governor conversations. |
| [#141](https://github.com/nicolas-found42/pirates-life/issues/141) · [commerce](commerce-audit.md) | ART-09 | Kept stock, hold, prices and both balances together at large type. |
| [#142](https://github.com/nicolas-found42/pirates-life/issues/142) · [commerce](commerce-audit.md) | ART-10 | Added an inspectable model of the selected yard hull and an itemized work quote. |
| [#143](https://github.com/nicolas-found42/pirates-life/issues/143) · [career](career-audit.md) · [adventure](adventure-audit.md) | ART-11, ART-12 | Staged ceremonies, division and retirement around the saved captain, participants and actual settlement. |

## Music, positional audio and encounters

[Implementation or test entry point](../../game/scripts/Sound.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#144](https://github.com/nicolas-found42/pirates-life/issues/144) · [controls](controls-audit.md) | SND-01, SND-02, SND-06 | Measured all five arrangements, three input routes for the same sale, service changes and master mute in the game mix. |
| [#145](https://github.com/nicolas-found42/pirates-life/issues/145) · [activity sound](activity-sound-audit.md) | SND-03, SND-04, SND-05, SND-07 | Separated three tavern introductions from the page turn. Compared two ranks in recorded playback and traced audience, leaders, ceremonies, captivity, hunger, signing and coda behavior. |
| [#146](https://github.com/nicolas-found42/pirates-life/issues/146) · [controls](controls-audit.md) | SND-08, SND-11 | Repaired clipping in a four-ship volley. Peak was −1.5 dBFS. Shot direction matched all six load and camera cases. |
| [#147](https://github.com/nicolas-found42/pirates-life/issues/147) · [controls](controls-audit.md) | SND-09, SND-10 | Repeated crossings retained distinct quay sources. Measured daylight, dusk, wake, storm, warning and surroundings mute. |
| [#148](https://github.com/nicolas-found42/pirates-life/issues/148) · [activity sound](activity-sound-audit.md) | SND-12, SND-13, SND-14, SND-15, SND-16 | Traced activity entry, decisions, cancellation, replay and grade changes. Three Effects settings produced byte-identical response and result frames. |

## Menus, files, settings and release

[Implementation or test entry point](../../game/scripts/career/MenuSheets.cs)

| Issue | Finding IDs | Decision and evidence |
| --- | --- | --- |
| [#149](https://github.com/nicolas-found42/pirates-life/issues/149) · [controls](controls-audit.md) · [career](career-audit.md) | SYS-01, ART-01, SYS-02 | Added title navigation, credits, optional embarkation and direct pause links to records and files. |
| [#150](https://github.com/nicolas-found42/pirates-life/issues/150) · [log](log-audit.md) | SYS-03 | **PC investigation.** Saved and reloaded 999 PC log entries and recovered a purchased map after replacing the log. Verified current 80-entry display and 400-entry storage boundaries and a surviving order. |
| [#151](https://github.com/nicolas-found42/pirates-life/issues/151) · [controls](controls-audit.md) | SYS-04, SYS-05, SYS-06 | Added separate target, pursue and fire orders plus full and compact keyboard previews. Verified click paths and stored bindings. |
| [#152](https://github.com/nicolas-found42/pirates-life/issues/152) · [controls](controls-audit.md) | SYS-09 | Protected same-day entries, described recovery points and added before and after battle policy. Keep single-save restrictions. |
| [#153](https://github.com/nicolas-found42/pirates-life/issues/153) · [controls](controls-audit.md) | SYS-12 | Added combined hull preview, cancel, validation and reversible reset. Rendered all five file types and checked persistence. |
| [#154](https://github.com/nicolas-found42/pirates-life/issues/154) · [controls](controls-audit.md) | SYS-13, SYS-14, SYS-15 | Restored custom settings from a low-cost override. Checked both window extremes, identical reloaded rendering and live moves between two virtual Xorg displays. |
| [#155](https://github.com/nicolas-found42/pirates-life/issues/155) · [controls](controls-audit.md) · [career](career-audit.md) | SYS-17, SYS-11 | Verified the signed Mac package, isolated saves, restart, cold opening and the warm document prompt. A background Launch Services rehearsal covered both file choices and a retired captain. |

## Existing behavior retained under #56

These identifiers stay on the parent to avoid duplicating already available features. The tests cover the corresponding rule families. The additional rendered checks cover selected routes in signup, trade, crew, steering and combat, shore actions, chart navigation, recovery, retirement and the manual. They do not establish every possible combination or every original-game branch.

| Baseline area | Existing matches and project additions | Recheck |
| --- | --- | --- |
| Starting a career, plunder and retirement | CAP-21, CAP-30 | [Career checks](career-audit.md) |
| Geography, settlements and living world | MAP-01, MAP-02, MAP-10, MAP-11, MAP-12, MAP-13, MAP-35, MAP-36, MAP-37 | [World checks](world-audit.md) |
| Sailing, ship combat and prizes | SEA-01, SEA-03, SEA-07, SEA-10, SEA-12, SEA-26, SEA-29, SEA-33, SEA-35, SEA-37, SEA-40 | [Naval checks](naval-audit.md) |
| Boarding, dancing, stealth and land battles | ACT-06, ACT-07, ACT-15, ACT-16, ACT-26, ACT-27 | [Actions checks](actions-audit.md) |
| Fleet, trading, crew and officers | CO-06, CO-07, CO-16, CO-18, CO-26, CO-28, CO-29, CO-32, CO-37 | [Commerce checks](commerce-audit.md) |
| Crowns, diplomacy, contracts and rivals | POL-06, POL-13, POL-22, POL-23, POL-27, POL-28, POL-29, POL-30, POL-41 | [Politics checks](politics-audit.md) |
| Story, relationships and exploration | ADV-07, ADV-13, ADV-14, ADV-21, ADV-29, ADV-34, ADV-35, ADV-36, ADV-37, ADV-40, ADV-41 | [Adventure checks](adventure-audit.md) |
| Equipment, instruction and encyclopedia | KIT-31 | [Equipment checks](equipment-audit.md) |
| Menus, input, saves and settings | SYS-07, SYS-08, SYS-10, SYS-16 | [Controls checks](controls-audit.md) |
