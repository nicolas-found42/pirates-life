# Crowns, escorts and rivals

These changes follow the comparison at `6235bed`. The checks below distinguish the rules exercised by fixtures from the new game screens that surface them. Our currency and the PC game's gold have different purchasing power.

## #115 · Route from a first prize to crown service

- **POL-01 and POL-04.** The governor and Ship's papers → Nations offer the same six-rank reference sheet. It shows each standing threshold, recruiting and trade privileges, repair labour discount and one-time estate grants. The audience quotes a first commission even when it costs zero. A fixture checks fees of 0, 250, 500 and 1,000 pesos by the number of existing commissions for every difficulty, with negative standing refused and positive standing leaving the quote unchanged. This preserves service as the prerequisite. Cash buys the letter only once the service requirement is met.
- **POL-02 and POL-03.** Compare two English ports at standing 72, with one having heat 250. The hot port closes and the cooler port can hold an audience against the same national threshold. Inside, each acceptance earns one rank and has an individual ceremony. A captain may accept the next qualified step at the same audience. The local heat already affects whether the captain can use the audience, and splitting every eligible step across visits would add sailing or repeated menu entry solely to claim a rank already earned.
- **POL-05, POL-45 and POL-46.** A commission can produce a suggested enemy port with a chart destination. It uses reported war and current commission and pardon limits. The investiture and replay use the chosen captain portrait with crown flag and rank marks. A qualifying prize offers a route to an accessible governor without granting a rank. The normal audience still owns the transaction.
- The title, price and estate are shown before accepting. Reappointment does not add another first-award ceremony. After saving between steps and loading, the first estate for a rank remains a one-time award. The wider review did not measure service-voyage counts because rank thresholds were retained.

## #116 · Crown treaties and divided loyalties

- **POL-07 and POL-14.** The nation pages give dated knowledge of an agreement, a reported expiry for a local agreement and the consequences of choosing either crown or waiting out a divided loyalty. The journal distinguishes the date of a royal order, a departure observed at the origin, a report of loss when in that crown's port and the report received after delivery. The existing diplomatic fixtures lose and replace couriers while the war remains in force. The new fixture calls at Havana during an English–French truce while those terms are still unknown there, then at Antigua and learns the expiry. It saves, reloads and passes the expiry in Antigua.
- **POL-15.** Permanent peace, temporary truce and expired truce returning to war already differ in when commissions and lawful prize forgiveness apply. The separate trade agreement affects merchants. Retained this system. A fourth strategic flag would require new cross-crown consequences, and peaceful cooperation against a shared enemy currently remains governed by the actual wars. No defensive treaty category was added.
- **POL-24.** A contract offer identifies the dispatch and says it needs acceptance and departure. The log identifies the ship when the captain sails with it. Autonomous orders continue to depart and take effect independently. A dropped or unaccepted optional offer does not launch that offer's diplomatic voyage. The existing procedure for declaring loyalty or timing out remains authoritative.

## #117 · Promotion benefits across a voyage

- **POL-08.** The rank sheet shows first grants as granted or still available. The rank fixture earns Captain, drops one rank, saves, reloads and recovers it without a second estate. Repeated audiences and service at the final rank have no new grant. Fixed rank milestones give the player a tractable estate goal while further service can earn standing and pay.
- **POL-09 to POL-12.** The tavern shows the recruiting multiplier before the local pool caps it. The merchant names its margin reduction and still quotes the live purse as a limit. The yard quote breaks out discounted labour, gun replacements and days, with fitting discounts and local availability disclosed through the yard work. Keeping spread and liquidity separate means a small merchant still has a realistic limit even for a captain with favorable terms. The price curves remain unchanged.
- The fixture checks formula and rank recovery. No full set of live port transactions at every rank was captured.

## #118 · Offenses, harbour refusals and hunters

- **POL-16 and POL-17.** A capture with a crown victim logs the local port and heat before and after, or that no port was in range. The national changes retain the existing signals for lawful reward, permit breaches, pardon breaking and diminishing standing. Ally penalties now have a journal entry rather than a silent change.
- **POL-18 and POL-19.** The cover sheet and governor refer to the same harbour report, which distinguishes entry, trade and white truce, and shows actual standing, heat and the rank-sensitive cutoff. A division is still elapsed world time rather than a reset. Politics does not grant forgiveness because the crew received its share.
- **POL-20 and POL-21.** A hostile captain can compare the posted bounty and the offered fine where available, including previous payments and the standing settlement target. Hunter reports explain the age requirement, a truce, a pending dispatch interval and any confirmed hunters. A dispatch watched at its origin records the ship and the search area. Physical vessel selection remains dependent on the last sighting, size, strength, current orders and dispatch caps.
- City-heat tests cover admission and rank effects. More original-versus-current offense and fine screenshots across both coastal and open-water positions would make a systematic balance comparison possible.

## #119 · Escort credit

**POL-25.** The brief states the independent route, distance needed in company, required company at arrival, reduced fraction and different responsibility when the ship is lost or taken by the player. Orders show the absolute date, base standing and metres guarded. The arrival report preserves measured metres even for a reduced reward. A late arrival cannot earn credit before the daily expiry check catches it. The four convoy fixture variants cover guarded or unguarded and present or absent at destination, with a save and reload during passage in all variants. The destination remains reachable on the vessel's way regardless of player detours. This preserves temporal consistency with the rest of the traffic world.

## #120 · PC escort attackers

**POL-26.** In the local reference decompilation, `resources/decomp/all.c:415039-415254` (`FUN_0044eb10`) obtains a fresh record for the voyage. At 415176–415191 it conditionally repeats fresh record allocation for attackers. Each added record receives the original voyage ship index. Location eligibility is checked near its destination, and a failed slot allocation skips that attacker. For difficulty indices 0–4, the inclusive loop bound is integer division by two, giving 1, 1, 2, 2 or 3 attempts when the parameter guard permits. At 2185–2223 the governor constructs the dispatch first and sets a flag only when the player chooses to escort. At 246964 and 247002 other departure types pass explicit attacker parameters. The governor call decompiles with only three parameters while the callee has five. Do not treat its guessed argument display as proof that every governor dispatch attempts the full count.

Current jobs use `SendRaiders` in `Career.Missions.cs`. The escort fixture verifies selected raiders already exist and point at the target ship ID, are at war with its flag, sail for its destination and clear that link when the job ends. Current selection attempts one or two depending on cargo or terms, subject to available hostile traffic. That remains the intended design. The static check did not involve executing the original game. A live retry needs a clean PC capture at two difficulties, a save before accepting an eligible governor order, a record of departure and destination, and the first contact time and attacker count. That would check whether this call site follows the allocation branch.

## #121 · Named rival availability

**POL-31, POL-32 and POL-37.** Nine Rivals shows separate states for future arrival, due but waiting for a ship, active with or without a report, and terminal outcomes. It gives the maximum completion still attainable in this career, including credit already received. The entry and dossier distinguish settlement through terms or battle and historical-rival fame. Historical fame already persists recorded milestones and caps after five. It does not require a particular close-combat outcome. Retain autonomous attrition so an offscreen encounter still matters. The seed fixture checks a later arrival and checks a retired named rival closes a slot without awarding the player credit. Previously settled rivals retain their stored fame credit through status changes. No human pursuit completion rate is inferred from the audit sample, and no artificial respawn or invulnerability was added.

## #122 · The Top Ten

- **POL-33 to POL-36.** The table gives the score weights, gold and name tie order, present fortune and separately accumulated player plunder. Passing held money between personal funds and chest leaves the ranking unchanged in the fixture. Explains selection from active historical rivals and the fallback rows and links to Nine Rivals. Actual captured-ship counts and successful city raids by a named captain have recorded events. Unseen opponent rank, cache and romance figures are marked estimates. Fallback entries display the projected score separately.
- **POL-40 and POL-42.** A rival available for parley can acknowledge a higher player standing on the table, without changing existing grudge, respect, fear or pact fields. The recruitment fixture changes cash enough to alter the player's ordinal while holding other factors fixed. The existing willingness remains the same. Current word, pay and crown-rank signals continue to govern recruits, so cash alone does not amplify recruitment through the leaderboard.
- An NPC city count follows the arrival of a named rival carrying an existing raid dispatch, not a new autonomous raid schedule.

## #123 · Rival reports and prize expectations

**POL-38, POL-39, POL-43 and POL-44.** The dossier names the live hull class, home haven, dated last report and reported destination separately. A minor haven can direct the player to its nearby major pirate port or offer local reports on captains based there. No position or cargo amount is fabricated for a captain whose presence has not been confirmed. Fresh intelligence near a ship updates its rounded onboard gold independently of shore wealth. Our current named hull arrangements remain as authored. The spoils sheet explains that a rival's banked fortune stays ashore, including after the captain has been captured and their ship association cleared. No additional fame bounty is added to the award. Representative presentation and sim checks do not establish fight-balance parity across all nine rival hulls.

## Verification

- The native build of `game/OnTheAccount.csproj` passed during integration.
- The focused run of PoliticsAuditTests, NationTests, MissionTests and RivalEncounterTests passed 84 checks.
- The comparison checks are source and simulation tests unless a rendered capture is identified. The PC allocation findings are static evidence with the live call-site limit stated above.
- To reproduce the rendered Montserrat audience and rank pages in the native capture runner, start at the merchant in the port service grid, move right twice to Governor, and press Enter for the audience, rank reference, then senior ranks.

  ```sh
  tools/capture /tmp/ota-crown-ranks --scene=career --call=montserrat \
    --keys=Right@2.5,Right@2.9,Enter@3.4,Enter@4.4,Enter@5.7 --shots=3.8,5.2,6.6
  ```

## Acceptance follow-up

- The live commission comparison interrupted after the first grant, resumed at the same audience or returned to another English governor, and observed matching estate and ceremony records. The matched British commission fixture includes the last known enemy and the no-target state after peace.
- The rank privilege comparison holds standing, pool and locally quoted stock constant across uncommissioned through the senior ranks. The rank effects separate labour from purchased cannon, the originally quoted fitting from its installation availability, and merchant spread from spendable cash.
- The offence fixture records −5 on engagement, −6 more on capture and −9 more for sinking a still-fighting opponent. Capture or fighting loss adds 45 heat within 1,500 m of the relevant crown port. The equivalent offshore encounter applies the national loss with zero local heat. A pardon breach adds 30 standing loss. Taking a prize and later scuttling it after putting its crew in the boats leaves the original capture liability in effect.
- Equal refit and normal elapsed time produce equal standing and heat from a common save. The nation page describes fresh sighting, no ship available, cooldown, patrol capacity and truce conditions separately. The Havana and Santiago branches equip equal crews and cannon, and select the physical vessel closest to the recent sighting. The no-hull UI rehearsal shows the 3,900-peso bounty and 3,281-peso fine as separate figures at −65 standing.
- The escort checkpoint starts 850 of 1,000 metres guarded with one metre left. Fresh and reloaded arrival give the same pay, standing and distance report. The late copy gives an explicit failed arrival. A diplomatic escort has no outgoing terms at acceptance, attaches terms to the named ship at departure, and applies them only when that ship arrives.
- A 1694 start-date probe holds the prior historical roster fixed across two saves, with and without a hull for Kidd. It exercises the waiting-for-hull status and then active status. Rival retirement, loss and outside capture close uncredited slots, while an earlier alliance persists as credited. A separate autonomous capture and raid updates independent ledger columns and persists under retirement.
- The rival match uses Rackham's Sloop, Brasiliano's Brig and Teach's Large frigate, configured with 12, 24 and 40 guns. Each boundary runs capturable opponents at the same difficulty with matched ship and captain state. Holding onboard gold at 420 and adding 10,000 ashore leaves all three capture awards at 420. A separate tavern fixture reduces the estimate from 450 to 100 after banking while retaining home and reporting Nassau as the new destination.
