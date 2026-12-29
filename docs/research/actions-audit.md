# Boarding and shore audit follow-through

Build under audit `6235bed`. The acceptance checks below cover changes on the audit branch. The PC executable data identifies possible control flow. A screenshot or a native playthrough is needed to establish a rare outcome in the shipped game.

## #61 · Boarding and face-offs

- **ACT-01, ACT-02 and ACT-03.** Open Fleet before grappling. The boarding preparation cycles between Standard, Quick and Guarded. Quick strengthens a correctly read rush through the gap. Guarded strengthens a correctly read brace and blunts the defenders' following effort. Commit hands as usual. After the rush, read their line, pick Brace or Rush, and check the explanation and next round. You can back out of that exchange without using it. A wrong read gives the opposing crew an opening.
- **ACT-04.** Compare the same rival before and after obtaining two independent accounts. Strong and weak responses are marked in their button explanations when the temperament is known, including with figures turned off. The matched rival test checks hidden odds when facing the captain cold and a strong tell after two independent reports. The captain can be taken prisoner, bargained with or deliberately let sail without terms. Unconditional release retains the captain, ship and cargo, grants no prize or pact and prevents another face-off for seven days.
- **ACT-30.** The title bar puts the two crews, reserve and round score together. Each choice reports the change and a completed encounter calls out casualties. The trial leaves Repel's cut-free, defend and yield options in place.
- **Decision.** Keep crew command as the basis of taking a ship, with the personal exchange as a voluntary extra order. It rewards reading a cue and preparing beforehand, so it has a useful job even without a separate fencing activity.

## #62 · A social invitation

- **ACT-08.** Visit a contact in their own port after becoming a confidant. On the dossier, choose Practise an introduction together. Read the handover, ask about their work and recognise the cue to finish. Two correct cues earn a report about the correspondent's port. A weaker rehearsal gives feedback. Finishing either takes six game hours. Review the report through the chart.
- **Existing route.** Close the rehearsal at any point to return to conversation and favours. The role-play has no timer. Neither result rewrites the contact's relationship or confidence. Boarding a ship again after the visit uses the same usual port flow.
- **Decision.** This works better as a voluntary exchange with a contact than as a requirement for courtship. The contact gets an opportunity to react in the moment and the original story and favours still carry the relationship.

## #63 · Harbour cover and escape

- **ACT-09 and ACT-10.** At a closed crown harbour, choose a cover and compare the quay and back lane before making the same bribe. The lane costs an extra six hours and cuts exposure by 6 percentage points by day or 11 points at night before the usual bounds. The three cover buttons identify which leads the player can reach. The merchant brings back at most three tons of provisions, the fisherman hears a pilot's report and the envoy hears the governor. The Good Intent account retains its per-lead restrictions.
- **ACT-11.** When arrested, compare a quick run to the boat with waiting six hours for the relief watch. The wait adds 14 percentage points before the upper bound. There is still a single attempt to run. Ransom, lockpicks and serving the sentence remain separate choices.
- **ACT-12.** Survey the harbour from the same closed-arrival menu or stay at sea. The survey reports the garrison, spare hands and restrictions. Both naval and landward assaults call the same truce and player-cooldown gate.
- **Decision.** Keep a compact route choice that is predictable enough to compare with time and bribes. A longer stealth phase needs evidence that repeatedly clearing a hostile quay is worth the extra inputs.

## #64 · A shore party and a landward assault

- **ACT-13.** Use the landing command near an empty shore or open Sound the shore from a harbour survey. Choose among three possible bearings, land six scouts beyond the waterline and walk in 32-metre steps. Water and chart edges block travel. The local sketch shows the beach, ship, party, track and known marks. The sea view remains at the original anchor when the party returns.
- **ACT-14.** Find the roads behind an eligible crown town from the beach. The landward assault needs 18 available hands beyond sailing crews, enough time to bring the party up and a legal target. A battery that has not been silenced increases resistance in this route by 18%. The sea approach still has to silence it.
- **ACT-05.** With twelve or fewer in the garrison, a landward approach asks the keeper for the keys without the full allocations. The choice uses the same settlement and casualty rules. It can fail. Leave before making the demand to avoid the attack.
- **Decision.** The trial uses a short overland radius and the same chart coast. It makes reconnaissance and a different route to town possible while the principal ship-to-fort encounter stays valuable.

## #65 · Tactical landing rehearsal

- **ACT-17, ACT-18 and ACT-19.** From a harbour survey with the fort silenced, open the landing rehearsal. Select a formation and a destination or target, then confirm an order. Two squares of road movement and one through a grove are the main starting scales. The defender replies after each committed order. Muskets fire through friendly lines, veterans are effective at close quarters, and the defenders have separate militia, watch and mounted patrol roles.
- **ACT-20, ACT-21 and ACT-22.** Repeat the same drill with or without an allied guide party. The wall breaks sight and stops movement, while the grove slows entry and shelters the formation. Scout from within three visible squares to reveal the hidden militia or meet it while entering its square. The attack prompt shows flank, cover, casualties and morale change before the order.
- **ACT-23 and ACT-24.** Morale is tracked for each formation. The result separates casualties from routed hands who return. A steady formation securing the gate or breaking the defending force wins. Withdrawal is available throughout the drill and leaves the actual career untouched.
- **Matched Baracoa check.** Seed 7, 32 available hands, six defenders and a silenced fort. The usual landing reached ransom in five choices, cost one hand and advanced three game days. The tactical rehearsal reached the gate in four committed orders after selecting the veteran formation, cost three counters and advanced no campaign time. Selecting destinations and confirming each order requires nine UI activations for this route. No physical controller or real-time human performance has been measured.
- **Decision.** Keep the usual wall, treasury and retreat assignments for campaign resolution. The drill shows what positional control adds without requiring it during every sack. Its commands do not override the chosen town terms or grant a reward.

## #66 · Town terms and access

- **ACT-25.** At Set terms, read the quoted payment, maximum cargo, trade disruption and changes to standing, Fear or Word for each eligible outcome. A ruler transfer gives no cash and has its existing survivor, foreign relations and last-harbour restrictions.
- **ACT-31.** The aftermath gives casualties, the chosen settlement and a direct entry action if the flagship is in the offing. A closed harbour displays its reason and offers cover. An overland landing from outside the offing directs the player back to the buoys.
- **Ransom.** Only plunder takes stocked goods. Choosing ransom pays the quoted amount from the town and previews the actual Word increase at the captain’s current reputation, even if the current ruler later refuses service. The Baracoa replay pays 630 pesos and improves Word by 4. The receipt keeps the hostile entry reason and opens a cover route.

## #67 · ACT-28 · Repeat-sack investigation

Checked 29 December 2026. The Steam and offline GOG editions have the same archived readme and different executables. Code observations below refer to the local PC decompilation. `resources/pirates-steam/Support/readme_body_ENG.htm:702` documents re-sacking after an AI sack.

| Setup | On the Account | PC evidence and last day checked |
| --- | --- | --- |
| Untouched control | Cooldown starts at zero. Other assault restrictions still apply. | The controlled hostile Nevis save at 22 January 1660 offered an assault with 40 pirates against 20 soldiers. Unmodified friendly Nevis offered lawful entry in January and February. |
| Autonomous raid succeeds | The raid reduces wealth and readiness. The player cooldown remains zero. | A staged French attack resolved through the original AI on 22 January 1660. The game wrote capture event 7 and changed Nevis from English to French at tick 4138. Neutral French standing admitted the captain to ordinary services. A re-approach from the game-written capture state on the same date offered attack with 40 pirates against 20 soldiers after resetting the flagship’s approach and setting French standing to −40. Selecting it opened the rampart fight. The log, new ruler and city flags stayed intact. |
| Player takes payment and leaves the ruler | Cooldown starts on the day terms settle. The deterministic test shows the attack stays blocked at day 89.99 and can proceed on day 90. | The live rampart raid at Nevis raised the purse from 600 to 3,700 pesos and reduced population from 4,600 to 3,800. The player declined a governor appointment. In the captured aftermath save of 3 February 1660, the English incumbent and city flag word were unchanged. Resetting only the flagship’s position, speed and bearing to the same approach produced another attack option with 40 pirates against 40 soldiers. This is the first post-sack date tested and an upper bound on when another attack became possible. The original victory itself entered the ordinary town menu. |
| Player installs a new ruler | The same cooldown applies and the new government may be reached if entry is legal. | Ruler appointment sets bits including `0x80000`, which skips the approach-to-assault path. The evidence supports a different gate from a flat timer. No runtime day checked. |
| Player withdraws | Same cooldown, actual crew losses and no award. An active truce can reject an assault independently. | The wrapper applies its defeat handling, with the disputed very-low-survivor prison tail below. No runtime day checked. |

To reproduce the PC code distinction, inspect `resources/decomp/all.c:623–701` for player settlement, `247232–247251` for the caller, `170146–170190` and `331499–331514` for independent ships. The isolated offline GOG run displayed version 1.0.2.0 (30927). Each encounter used the Apprentice checkpoint from 22 January 1660 as the starting point.

The GOG test used copies of the same ordinary checkpoint. Scenario setup placed the flagship south of Nevis at `(413.0, 115.2)`, set England standing to −40, local attitude to −12 and the local military-demand field to 2500. The 20-soldier case set the city’s defence tier to one and left its flags and ruler unchanged. The regular approach then opened the assault menu at the docks. The player-victory checkpoint was saved by the game after choosing to keep the incumbent. The following repeat-attack check used its actual campaign date and adjusted the flagship’s position, heading and speed alone.

The autonomous branch staged a real French vessel from Guadeloupe on an attack mission and set the two crowns at war. Nevis began English. The setup raised the military-demand field to 13000 for this branch. The game’s own mission processing produced the recorded ruler change and changed the city flag word from `0x107` to `0x20107`. The subsequent hostile challenge used that post-raid save, reset the approach’s position, speed and heading, and changed only the player’s national standing toward the new ruler in the world state. This pair establishes same-day availability following a real autonomous victory. It leaves the distinct pirate raid and player ruler-transfer branches as code observations.

## #68 · ACT-29 · Near-total defeat investigation

The encounter runs use GOG 1.0.2.0 (30927), with executable SHA-256 beginning `6e88b90e4e2e`. I also launched the supplied Steam executable (`5342209c16ea`) from a read-only installation in a separate offline Wine session, with the seven-crew Nevis checkpoint staged for loading. It stopped at “Failed to find Steam” before the save picker. The two installations have the same English shipping readme. Steam gameplay remains unobserved, so the GOG outcomes apply to that build alone.

The shipping readme at line 294 says an unsuccessful land battle costs crew without imprisonment. Both assault modes in the PC wrapper at `resources/decomp/all.c:590–701` can flow into the same defeat epilogue. It calls prison only when the returned count is below two. The two modes produce their counts differently.

| Encounter | Code evidence | Runtime evidence |
| --- | --- | --- |
| Full land battle, ordinary loss | The return procedure in `168737–168749` sums surviving unit counts multiplied by a scale clamped to 3–20 in `250749–250764`. Any remaining complete unit count gives at least three pirates, and the wrapper skips prison. | The 40-pirate versus 100-soldier Nevis retry on 22 January reached troop placement and the playable grid. It deployed one 18-pirate Officers formation and one 18-pirate Buccaneers formation. Both advanced into contact, then kept skipping turns without firing. English attacks broke the pirates and the game animated both formations withdrawing. The flagship returned to sea on 23 January with 36 crew, matching the total deployed, and no prison transition. |
| Full land battle, all formations destroyed | The prison branch requires zero total counts under the formation scale. The 16 records start at `0x86e9e8`. The formation count initialized at offset two by `0x431d74` is the field summed at `0x439d2a`. The actor-loss and rout paths examined change separate actor state and morale fields. A rout on screen alone cannot prove that this aggregate reaches zero. | The first 35-pirate, 100-soldier fixture crashed in the Wine runtime before combat. It gives no evidence of what a zero-survivor result does. |
| Weak-garrison encounter | The wrapper uses the fencing outcome's returned headcount directly and applies the same less-than-two condition. The rampart routine initializes its live crew at `0x41e6a1`, subtracts crew casualties and clamps to one at `0x41f1a3–0x41f1ef`. The duel resolution tests a one-person crew at `0x421a65`. The result copies the live count at `0x42490c–0x424918` and returns it at `0x424c36`. | At Nevis on 22 January 1660 the sea approach offered attack with seven pirates against twenty soldiers, the minimum for that garrison. Losing without attack inputs returned the flagship to sea on 23 January with six hands and no prison transition. The separate one-pirate, zero-garrison fixture reached the rampart on 22 January. Its guard immediately surrendered without combat input and the game awarded 5,200 pesos. It demonstrated a reachable low-count attack with a victory and left the one-survivor defeat condition unobserved. |
| On the Account withdrawal | The landing resolves casualties below the party size, returns the remainder to the ship and never calls a prison scene. | Verified by the deterministic withdrawal case in `ActionAuditTests`. This exercises the shared loss settlement in the current code. |

Do not use the broad wording of the encyclopedia to claim routine capture. The readme, the rare conditional branch and evidence from an actual result answer three different questions.


## Native verification

The renderer ran with its embedded macOS display and Dummy audio. The 8.60-second Baracoa capture shows three landing bearings, the party ashore with the option to march despite a live fort, the local chart and return to the same harbour survey. This reproduction starts a disposable career and needs no fixture.

```sh
tools/capture /tmp/shore-landing --scene=career --call=baracoa --sail=1 --movie \
  --keys=U@1.4,Down@2.0,Down@2.35,Enter@2.75,Enter@3.35,Enter@3.95,Escape@7.05 \
  --shots=2.9,3.65,5.5,8.2
```

The focused xUnit run passed 44 tests across ActionAuditTests, AssaultTests, CoverTests and RivalEncounterTests. It covered the two shore paths, the prepared boarding exchange, the rehearsal outcomes, the landward attack, both drill victory routes, the assault comparison and the separate player and autonomous cooldown cases.

The follow-through also used a disposable seeded rail fixture. It presents the same rival after a completed exchange and feeds the same fourth-choice key in the older and updated builds. Only the updated sheet accepts that choice and returns the game to sea. The fixture bypasses travel to the rival; the career tests separately verify release, bargaining and capture settlement.

A second native capture opened the tactical rehearsal from the Baracoa survey with synthetic controller input, then added the guide party by pressing Cross. The two inspected board states showed the guide counter appear. Tactical movement and both victory conditions were exercised in the simulation tests.
