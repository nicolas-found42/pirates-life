# Stage 13 Playtest — Autonomous World Simulation

## Scope Covered
- `WORLD-01`: Named settler and governor civic escorts offered by Mayors and Abbots (`SettlementSheet`) and tracked in Ship's Papers (`Orders`).
- `WORLD-02`: Sugar seedling dispatches (`Consignment.Seedlings`) boosting daily sugar production (`Port.SugarBonus`) and prosperity on delivery.
- `WORLD-03`: Local malaria outbreaks (`Port.MalariaUntil`) surfaced on Port, Governor, and Caribbean Chronicle sheets with vital medicine voyages (`Consignment.Medicine`) and worsening news on vessel loss.
- `WORLD-04`: Jesuit Mission church-sponsored amnesty voyages (`Consignment.Amnesty`) restoring crown standing and clearing harbour heat upon the priest's arrival.
- `WORLD-05`: Holy relic transports (`Consignment.Relic`) shifting `HasHolyRelic` flags across missions/ports on delivery or clearing on loss.
- `WORLD-06`: Commissioned pirate haven raids (`Consignment.PirateRaid`) from both minor Pirate Havens and major Haven contacts (Tortuga/Nassau) striking crown cities independently.
- `WORLD-08`: Autonomous wartime crown invasions (`Consignment.Invasion`) capable of flipping weak ports via `ChangeRuler`.
- `WORLD-09`: Colonial expeditions (`Consignment.ColonialExpedition`) converting Indigenous villages into crown settlements on arrival.
- `WORLD-11`: Annual multi-stop Spanish Treasure Fleet (3–4 ships, staggered departures, shared Spanish Main route table, prior-fleet spawn blocking).

## Automated & Visual Verification
- Full `dotnet test` suite including all 9 new `AutonomousWorldTests` tests (delivery, interception/failure, and save/load validation).
- Clean Godot C# build (`dotnet build game/OnTheAccount.csproj`) with zero warnings and errors.
- Before/After `3024×1964` Godot screenshots verified via `tools/capture` showing Tortuga's Haven Contact sheet (with **Commission a pirate raid** targets and costs) and updated Caribbean Chronicle.
