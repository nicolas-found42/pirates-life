# 2004 Pirate Competition & Top Ten Standings (Stage 14)

Research notes reconciled from the original *Sid Meier's Pirates!* (2004) `F7` Top 10 Pirates capture (`own-04` / `coverage.md`) and checklist items `RIVAL-01` through `RIVAL-05`.

## Implemented Features

| Checklist ID | Feature | Implementation |
|---|---|---|
| `RIVAL-01` | Live Top Ten pirate standings | `Career.TopTenPirates()` ranks the player against nine competing captains live across gold, ships captured, cities sacked, crown ranks, treasures found, and romances. Displayed in the new **Top Ten Pirates** tab of `RivalsSheet` and referenced in `PapersSheet`, `LegacySheet`, and tavern leads. |
| `RIVAL-02` | Four absent historical rivals | Added **Henry Morgan** (*Oxford*, 1660–1688), **François l’Olonnais** (*L’Étoile*, 1660–1668), **Roc Brasiliano** (*Roque*, 1654–1671), and **Jean Lafitte** (*Pride*, 1805–1823; historically outside the 1690–1722 calendar, documented via `HistoricalEra` and included in the classic 9 roster). Pre-Stage-14 saves with 12 rival caches upgrade cleanly to 16 caches via `UpgradeRivalCaches()`. |
| `RIVAL-03` | Nine-rival defeat progress (`X/9`) | `Career.NineRivalsProgress()` provides nine individual named slots for the classic 2004 roster (`morgan`, `teach`, `kidd`, `lafitte`, `roberts`, `lolonnais`, `brasiliano`, `rackham`, `bonnet`) with a running `PiratesDefeatedCount / 9` total in `RivalsSheet`, `PapersSheet`, and `LegacySheet`. |
| `RIVAL-04` | Estimated gold in rival leads & dossiers | `Career.EstimateRivalGold(Rival)` computes a rounded estimate of rival gold aboard and attaches it to `RivalIntel.EstimatedGold`, `BarmaidLead.EstimatedGold`, barmaid pirate rumours, and the rival dossier. |
| `RIVAL-05` | Rival destination separate from last sighting | `RivalIntel.ReportedDestination` and `RivalChartReport.Destination` track a rival's intended port separately from their last sighted coordinates (`At`), rendered with distinct sighting/destination lines in `RivalsSheet` and a dashed course vector + `→ Destination` marker in `ChartSheet`. |
