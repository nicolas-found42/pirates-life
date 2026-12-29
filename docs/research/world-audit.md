# Coastal world audit

## #105 · MAP-03 and MAP-38 · Historical harbours and dates

The five shared PC opening years define availability for the 44 common town names. On the Account adds nine permanent harbours, so the working counts are 37, 41, 48, 52 and 51. The 1690 campaign keeps all 53. The chart, offing, markets, traffic, missions and start selector use the active roster. A Dutch 1600 home start uses Saba. The start selector prefers a working yard and falls back to an eligible national roadstead.

The roster is fixed for the career. Old saves keep their original eligibility, including the captain's berth and open contracts. The two sailing speeds use the same calendar beginning 1 March. The 24 era and nation checks verify start date, an active home berth, traffic origins and cache sources. A simulated older save at St. Eustatius retains its harbour and cargo.

## #106 · MAP-04 and MAP-05 · Chart and berth

The current 8 m chart and widened channels suit directly steered ships of different draughts. A course names the anchorage, and the nearest available berth wins where two are close. The harbour list now indicates close shoals and the departure heading. The label describes the clearance at the berth. The pilot and grounding share the underlying distance grid.

Approach cases pair Bonaire and Curaçao, Grand Bahama and Eleuthera, and St. Martin and St. Eustatius. The fixtures check end point, correct harbour and clearance at the berth. They sample shallow and deep hulls with reduced rig strength. A full manual docking trial under contrary wind remains unmeasured. Existing atlas tests separately sample the water approaches to all landmarks.

## #107 · MAP-06 through MAP-08 · Inland port access

Puerto Príncipe, Panama and Gran Granada keep their coastal anchorage and inland market. Entering from the approach offers a choice to walk the track or stay aboard. The distance adds elapsed time on each leg and keeps the flagship at the charted coast. The port describes shipwright work as arranged at the coastal landing. The chart shows the distance as days and preserves the dotted route. This is a controlled traversal. There is no new free-walking overworld.

Tests visit each town, check the additional travel charge each way and verify return to the same coastal berth. Cancellation happens before the journey starts. Prison release continues to place the flagship at a usable coastal berth. A fresh human-run inland custody escape remains unverified.

## #108 · MAP-09, MAP-14 and MAP-15 · Geography and traffic

Terrain and place names stay consistent. Historic starts favour sites near the local crown for European settlements and clusters of active harbours for pirate havens. The isolated shuffle keeps repeated seeds reproducible. The independent target draws remain in use. The 1690 settlement seeds are unchanged.

The moving-vessel snapshot on 26 March 1640 counts ships within 1,800 m of Havana and of the Yucatán Channel. A channel may contain more ships than a harbour but support a different traffic mix.

| Seed | Havana ships | Havana merchant / warship / pirate | Yucatán ships | Yucatán merchant / warship / pirate |
| --- | ---: | --- | ---: | --- |
| 8 | 2 | 1 / 0 / 1 | 16 | 16 / 0 / 0 |
| 9 | 5 | 2 / 0 / 3 | 10 | 10 / 0 / 0 |
| 10 | 7 | 2 / 2 / 3 | 10 | 10 / 0 / 0 |

A separate test follows a named ship across the range where a chart vessel receives a live hull, damages it, leaves range and comes back. Cargo, destination and damage survive. The counts describe one day and one radius. They do not measure a per-voyage encounter rate.

## #109 · MAP-16 and MAP-17 · Minor taverns

European settlements and minor pirate havens offer a tavern. Here the captain can recruit, read local port news, buy a traveller's eligible equipment and sometimes obtain a regional map fragment. The fragment shares its purchase state with the major-port source. Civic offers remain with the mayor. A rival who has stopped at the haven leaves a short-lived berth and a next passage that the player can hear directly. The physical detour and departure use the same vessel and persisted state. The major-port face-off remains a separate encounter.

## #110 · MAP-18 and MAP-19 · Small yards and markets

A modest European settlement or pirate haven can repair hull and rigging or buy an uncommanded alongside prize. Purse and remaining cargo capacity constrain sales. The cannon counter exchanges one mounted gun at a time without consuming munitions cargo. Missions and villages offer food and a few local goods. The chart gives the available service types. Repairs consume time and money. A stocked haven fits additional hammocks. Other permanent fittings remain a major-yard service.

## #111 · MAP-20 and MAP-27 through MAP-29 · Raids and expeditions

The chief can commission a war canoe sortie from the village's own approach. The two-sortie cap and fee are visible for pirate commissions. Reinforced defenders can repel the raid, and losing the vessel stops the attack before it reaches town. Crown expeditions check live strength against current defences. The player's current harbour and a crown's last active harbour remain protected. Colonial expedition routes terminate at the village approach, with conversion, resistance or loss reported at the nearby major port. Tests issue a village sortie and preserve its order and departure on reload, and the autonomous world tests cover capture and colonization.

## #112 · MAP-21 through MAP-26, MAP-30 and MAP-39 · Settlement dispatches

Village healers can arrange medicine for a town facing an outbreak alongside offering local relief. The two paths have separate recipients, travel risks and effects. A mayor or abbot can offer more than one resettlement destination. A civic passage names ship, departure, receiving port and meeting date. The vessel remains at that berth until her departure window. A new governor takes office on arrival, while the loss branch affects local prosperity and retains the officeholder. Seedling delivery gives stocks and lasting growth. Distinct reports record lost consignments. The direct letter clears local heat after a day. The longer priest voyage can restore wider amnesty on arrival. Holy relics travel to the intended mission approach while the nearby major harbour archives the report. A new military passage assigns an actual hull in the sim to six months of patrol duty and a defence reinforcement. Funding occurs after a ship and route are available.

## #113 · MAP-31, MAP-32 and MAP-34 · Silver Convoy

On the Account keeps its April and May circuit across active Spanish ports. One to three available merchants and an escort assemble. The 1715 voyage follows its own seasonal staging. The chronicle distinguishes the off-season, shortages, blockade, an assembled fleet and a passed opportunity. A pursuit report names its source, date, reported origin and next stop. An old or changed route is marked stale. The captain can seek fresh word or steer to the last reported destination.

## #114 · MAP-33 · Original Treasure Fleet investigation

The equivalent GOG binary was identified by the audit hashes. Read the 13 signed little-endian 32-bit integers at file offset 0x322a10 and resolve them using the archived English city-name table. The entries are Cumaná, Caracas, Puerto Cabello, Coro, Rio de la Hacha, Santa Marta, Cartagena, Puerto Bello, two Havana entries, two route-45 exit entries and an end marker. The route-advance branch at local decompilation lines 324454–324490 skips entries, including ineligible cities. The executable's ordinary route contains no Veracruz despite the help's claim.

The initial ship branch at lines 166467–166541 sets onboard gold to 400–999. The arrival branch at lines 331588–331602 adds a random result to that same field for convoy ships, which gives direct source evidence for gold growth at qualifying known stops. The decompiler does not recover the bound of the random helper in the arrival call. The immediately preceding generic port inventory and wealth mutation checks a different ship class, class 0, while convoy initialization uses 26. This provides a static control. Other update branches have not been excluded.

A live version-matched observation still needs to bracket one actual stop and one independent control harbour, compare early and late captures and time Cartagena's stay. The existing reference recordings do not include those comparisons. Exact city wealth and dwell effects remain open. The game keeps its own convoy economy while that evidence is missing.
