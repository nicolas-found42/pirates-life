# Stage 15 Playtest — Adventure and Relationships

## Automated Verification

- `AdventureRelationshipsTests` verifies:
  1. `QUEST-07`: Four Lost Cities seeded on unique ashore landmarks; local village chiefs, mission abbots, and independent port leaders each supply at most one piece per city (free with artifact/relic, 150 pesos otherwise); complete maps appear on chart courses, allow landing and discovery, credit chest/fame/ceremony, and persist across save/reload.
  2. `LOVE-04`: Colonel Mendoza kidnaps a courted sweetheart aboard *La Venganza*, locks shore partner actions until rescued, governor supplies the sailing lead (`From → To`), interception and capture at sea frees the sweetheart, credits crisis help/Word/standing/gold, logs a rescue ceremony, and unlocks marriage across save/reload.
  3. `LOVE-05` & `ART-03`: Marriage and crown promotion record dedicated `CeremonyRecord` entries with named officiants and full ceremony text, opening `WeddingCeremonySheet` and `PromotionCeremonySheet` with persistent replay entries.
  4. Legacy pre-Stage-15 saves upgrade cleanly with all four Lost Cities, and tampered kidnapping or incomplete discovered lost-city saves are rejected on load.
