# Stage 15 Research — Adventure and Relationships

Summary of mechanics from *Sid Meier’s Pirates!* (2004) reconciled for Stage 15 (`QUEST-07`, `LOVE-04`, `LOVE-05`, `ART-03`).

## Checklist Mapping

| Item | Original 2004 Behaviour | Stage 15 Implementation |
|---|---|---|
| `QUEST-07` | Native chiefs and local informants supply lost-city map pieces in a separate quest track (Cíbola, El Dorado, Lost Aztec City, Lost Incan City). | Dedicated 4-city `LostCity` registry (`AdventureState.cs`, `Career.Adventure.cs`) with 4 distinct map pieces per city gathered from indigenous village chiefs, Jesuit mission abbots, and independent indigenous port leaders (`Kalinago`, `Miskitu`). Free with `Gear.Artifact` / `Gear.Relic`, otherwise 150 pesos; each informant contributes at most one fragment per city. Completing all four fragments plots the approach on `ChartSheet` and unlocks landing to claim the city. |
| `LOVE-04` | Colonel Mendoza kidnaps a courted sweetheart; her governor gives a sailing lead (`From → To`); intercepting Mendoza at sea rescues and reunites her. | `KidnappingCase` spawns Colonel Mendoza aboard the real Spanish fast galleon *La Venganza* sailing between ports (protected from NPC hijacking and continuing onward if unintercepted). `GovernorSheet` reveals his route lead, `PursuitLead` plots it on `ChartSheet`, and capturing/defeating *La Venganza* frees the sweetheart, awards gold/Word/standing, satisfies crisis help, and logs a reunion ceremony. |
| `LOVE-05` | Marriage presents a dedicated wedding ceremony scene with a named officiant rather than an inline status flag change. | `ChoosePartner(..., "marry")` records a `CeremonyKind.Wedding` record officiated by the nearest Jesuit Mission Abbot (or chapel priest) and opens `WeddingCeremonySheet`, replayable afterward from `PartnerSheet`, `LegacySheet`, and `EpilogueSheet`. |
| `ART-03` | Governor promotions play an investiture scene that can be replayed later in the career. | `AcceptHonour()` records a `CeremonyKind.Promotion` record officiated by the granting governor and opens `PromotionCeremonySheet`. `CeremonyReplaySheet` lists all recorded promotion, wedding, rescue, and discovery ceremonies for clickable replay from `GovernorSheet`, `LegacySheet`, and `EpilogueSheet`. |
