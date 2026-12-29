# Stage 12 playtest

## Dynamic minor settlements on the chart

Start two new careers with different seeds (for example, seed 7 and seed 99). Open the chart (`Chart`) and press `I` for **Landmarks**. Notice that active minor settlements — small European settlements, Jesuit missions, Indigenous villages, and minor pirate havens — appear with their role and leader (`Settlement · Mayor ...`, `Jesuit mission · Abbot ...`, `Indigenous village · Chief ...`, `Pirate haven · Captain ...`) and occupy different coastal locations in each career. Buying a Dutch or Spanish rutter reveals distant active settlements across the chart.

## Visit communities ashore

Sail within 115 metres of an active Jesuit mission and press the port/land key to send a party ashore:

- The **Abbot** personally trades provisions and local goods. Carrying a gold cross or silver reliquary improves bids and discounts church intercession (free with a silver reliquary).
- Ask the Abbot to **intercede** with an angry European crown to restore standing and clear local harbour heat, or tend wounds to halve remaining recovery days.

Sail to a **small European settlement** and meet the **Mayor**:

- Accept local civic work — delivering provisions or cloth to boost the settlement's prosperity and standing, or carrying civic dispatches to the nearest crown harbour.
- Friendly European settlements and minor pirate havens also allow dividing the plunder ashore.

Visit an **Indigenous village** (Chief welcomes carved pendants and ceremonial staffs, offers herbal care and local trade) and a **minor pirate haven** (recruiting and smuggler trade).

## Merchant refusal distinct from harbour closure

Lower standing with a European crown to `-20` (above the `-40` hostile threshold). Sail into one of its harbours: the harbour gates remain open, and the tavern, shipwright, and governor remain accessible, while **The merchant** refuses to trade cargo or cannon. Equip a disguise (`False moustache` or `Theatrical disguise`) to open the counter again. Compare strict and lenient small European settlements under the same strained standing.

## Recover crew-saved property after prison

Carry chest gold, ship fittings, cargo, and a commanded prize, then lose the flagship to a crown patrol and serve or escape captivity. Upon release in port, choose **Reunite with crew's saved property** from the port sheet (even after saving and reloading) to recover what loyal hands hid away. Marooning at sea leaves no prison stash.

### Automated evidence

`SettlementTests` verifies per-career settlement placement variance, save/load persistence, Jesuit mission Abbot trade/Relic/intercession/healing, European settlement Mayor jobs/prosperity/dispatches, Indigenous village Chief welcome and minor haven division, distinct merchant refusal with disguise override, and prison crew-stash recovery vs marooning. See [interactive Caribbean findings](../research/2004-interactive-caribbean.md).
