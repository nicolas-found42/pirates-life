# Interactive Caribbean settlements and captivity recovery

## Reference observations

During the 29 December 2026 GOG playthrough of *Sid Meier's Pirates!* (2004), visiting the Spanish Settlement of San Jose (`own-04-sanjose-services-and-continue.mov`) confirmed that small European settlements present a dedicated **Mayor** menu offering civic escort/dispatch work (`Rio de la Hacha`), local trading, and **Divide the Plunder** ashore without major-city crown promotions. Combined with the 150-item audit of `opedia.txt` and `all.c`, six Stage 12 gaps were established:

| Checklist ID | Behavior | Stage 12 implementation |
|---|---|---|
| `LAND-03` | Minor settlement locations vary each career | `Career.DrawSettlements(seed)` selects 34 active minor settlements (16 European settlements across 4 crowns, 6 Jesuit missions, 6 Indigenous villages, 6 minor pirate havens) from the 140 landmark candidates on an isolated RNG stream, persisted in `CareerState.Settlements`. |
| `LAND-04` | Visitable small villages, missions, settlements, and havens | `NearbySettlement` / `VisitSettlement` / `SettlementSheet` allow non-combat shore party visits from sea and surface active settlements on `ChartSheet` and `CareerHud`. |
| `PORT-07` | Visitable Jesuit missions and abbots | `SettlementKind.Mission` opens Abbot trading (provisions + staple, `Gear.Relic` bid bonus), wound tending, harbour news, and `AbbotIntercede(nation)` to improve strained/hostile crown standing and clear local harbour heat. |
| `PORT-08` | Small European settlements with a mayor and distinct jobs | `SettlementKind.European` opens a dedicated Mayor menu with supply deliveries (`SupplyProvisions`, `SupplyCloth`) that lift settlement prosperity and crown standing, plus civic dispatches (`MayorDispatch`) settled on arrival at the target harbour. |
| `PORT-11` | Distinguish merchant refusal from harbour closure | `Career.MerchantRefusal(port)` blocks cargo and cannon trading under strained standing (`<= -15`) or coastal heat (`>= 10`) while keeping the harbour, tavern, governor, and shipwright open; disguises, rank, treaties, or lenient small settlements overcome refusal. |
| `PORT-03` | Recover property saved by the crew after prison | `StashCrewProperty` saves a loyalty- and difficulty-scaled share of chest gold, fittings, cargo, and up to one prize during crown imprisonment (not marooning), persisted in `CareerState.CrewStash` and claimed in port via `RecoverCrewStash()`. |

See [Stage 12 playtest](../playtests/stage-12.md) for verification scenarios and `SettlementTests`.
