# 2004 Autonomous World Simulation (Stage 13)

Research notes reconciled from the original *Sid Meier's Pirates!* (2004) gameplay captures and reference checklist items `WORLD-01`–`WORLD-06`, `WORLD-08`, `WORLD-09`, and `WORLD-11`.

## Summary of Implemented World Voyages

| Checklist ID | Voyage / Event | Trigger | Delivery Outcome | Interception / Failure Outcome |
|---|---|---|---|---|
| `WORLD-01` | Named settler & governor escorts | Mayor (European settlement) or Abbot (Mission) | Raises population/recruits (settlers) or installs new governor + wealth (governor) and completes escort order | Marks escort failed and posts overdue civic news |
| `WORLD-02` | Sugar seedlings (`Consignment.Seedlings`) | Mayor dispatch or autonomous crown shipping | Raises recipient `Port.SugarBonus` (+0.45 t/day), adds sugar stock, lifts wealth & origin prosperity | Production bonus unchanged; overdue seedling news |
| `WORLD-03` | Malaria outbreaks & vital medicines (`Consignment.Medicine`) | Periodic tropical outbreak (`Port.MalariaUntil`) + Abbot/port/autonomous relief | Clears `MalariaUntil`, restores population & recruits | Extends `MalariaUntil` (+45 days), drops population, posts malaria-worsening news |
| `WORLD-04` | Church-sponsored amnesty voyage (`Consignment.Amnesty`) | Abbot at Jesuit Mission | Priest's vessel arrival restores crown standing and clears harbour heat | Standing stays hostile; lost-priest log entry |
| `WORLD-05` | Holy relic transport (`Consignment.Relic`) | Abbot at Mission holding relic or autonomous transfer | Transfers `HasHolyRelic` from origin to destination mission/harbour and raises prosperity | Clears origin relic & in-transit flag; destination receives nothing |
| `WORLD-06` | Commissioned pirate haven raid (`Consignment.PirateRaid`) | Minor Haven Captain or major Haven contact (Tortuga/Nassau) | Independent pirate vessel weakens target city wealth, purse, garrison, fort, and defences | Raider lost; target city spared |
| `WORLD-08` | Autonomous crown invasions (`Consignment.Invasion`) | Periodic wartime dispatch between crowns at war | Weak defenders lose the city via `ChangeRuler`; strong garrisons repel with casualties | Invasion thwarted; flag unchanged |
| `WORLD-09` | Colonial expeditions against Indigenous villages (`Consignment.ColonialExpedition`) | Periodic crown warship dispatch | Converts independent `SettlementKind.Village` into a `SettlementKind.European` crown settlement | Village remains independent |
| `WORLD-11` | Annual multi-stop Treasure Fleet | Every 12 months in April once prior convoy clears | 3–4 Spanish ships with staggered departures sail a multi-stop Spanish Main circuit ending at Havana → Florida Channel | Losing transports reduces silver; active prior fleet blocks concurrent spawn |
