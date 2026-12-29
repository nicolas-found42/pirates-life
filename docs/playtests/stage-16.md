# Stage 16 Playtest — Historical Career Progression

## Automated Verification

- `HistoricalCareerTests` verifies:
  1. `START-01`: Selecting `1600`, `1660`, and `1690` eras sets the opening calendar year, initial crown wars/alliances, era port sovereignty (e.g. Spanish Port Royal & Curaçao in 1600, English Port Royal & Dutch Curaçao in 1660), frontier port scale, era-aware home port selection, and save/load round-trip.
  2. `START-02`: Starting ship, crew, guns, and gold vary across nations within one era and across eras for one nation, and `Difficulty.Landsman` adds exactly +500 pesos.
  3. `CROWN-01` & `CROWN-03`: Successive promotions award land grants in 50-acre increments (50/100/150/250/500 = 1,050 acres per crown, non-farmable on demotion/re-promotion), and ship fittings are discounted at Knight (25%) and Vice-Admiral (50%) and free (0 pesos) at Lieutenant-Governor even with 0 spendable fortune.
  4. `END-02` & `END-06`: Dividing locks 75% of the captain’s share into unspendable `ProtectedSavings` that cannot be spent on fittings or goods, and holding 500 acres produces a strictly higher retirement score than 0 acres at equal savings.
  5. `END-09` & validation: Retiring in Port Royal vs Tortuga records distinct explicit `Residence` and non-empty `Companions`, persists through save/load, and save validation rejects corrupted `ProtectedSavings > Fortune` or non-50-acre grants.
