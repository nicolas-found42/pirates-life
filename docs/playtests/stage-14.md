# Stage 14 Playtest — Pirate Competition

## Scope Covered
- `RIVAL-01`: Live Top Ten Pirates standings (`Career.TopTenPirates()`) comparing player vs nine competing captains across gold, ships taken, cities sacked, ranks, treasures, and romances, with live notoriety rank surfaced in tavern intelligence.
- `RIVAL-02`: Added Henry Morgan, François l’Olonnais, Roc Brasiliano, and Jean Lafitte to `game/data/career.json` (with `classicNine`, `historicalEra`, and automatic legacy 12→16 cache migration).
- `RIVAL-03`: Nine individual named rival defeat slots (`Pirates Defeated: X / 9`) in `RivalsSheet`, `PapersSheet`, and `LegacySheet`.
- `RIVAL-04`: Rounded estimated gold carried aboard in rival tavern leads, barmaid leads, and rival dossiers.
- `RIVAL-05`: Separate last sighting and reported travel destination in rival intelligence, dossiers, and chart route overlays.

## Automated & Visual Verification
- Full `dotnet test` suite including `PirateCompetitionTests`, `RivalTests`, `RivalHabitsTests`, `RivalEncounterTests`, and `RivalCacheTests`.
- Clean Godot C# build (`dotnet build game/OnTheAccount.csproj`) with zero warnings and errors.
- Before/After `3024×1964` Godot screenshots and After video of `RivalsSheet` (Top Ten Pirates & Nine Rivals `0/9` tabs) opened from Ship's Papers in Tortuga.
