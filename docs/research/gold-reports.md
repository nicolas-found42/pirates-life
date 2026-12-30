# Does gold news change a town's market?

[Investigation 163](https://github.com/nicolas-found42/pirates-life/issues/163) · SYT-048 · 30 December 2026

**The gold trigger and payoff remain unresolved in English Windows GOG 1.0.2.0 (30927).**
The journal and tavern can describe an existing gold row. None of the reviewed calls supplied that row and none of 52 distinct stock save states contained it. The two events we could follow answer different questions. Guadeloupe lost prosperity before the captain read anything. A separate immigration story about St. Kitts appeared in the journal and tavern and survived a restart. Reading it left Guadeloupe's visible market unchanged during the docked comparison.

Keep the current dated reports and market changes. The evidence supports no new gold event, windfall on reading, or change to the balance of trade. A newly observed stock writer would reopen that decision.

## 1. Follow both formats back to the journal

Use the [pinned files](../../compliance/reference/pc.json) with image base `0x400000`. The appender at `0x43a970` stores a type byte, city at row offset 4 and tick at offset `0x10` in a 28-byte record. For event `0x0c`, both selector tables return index 8 at offset `0x0c - 3`. Each case indexes the city table at `0x8dbd08` with a 12-byte stride.

| Reader | Selector / jump table | Case → push → English format | When the captain sees a row |
| --- | --- | --- | --- |
| Journal `0x43b8e0` | `0x43c95c` / `0x43c8ac` | `0x43bb02` → `0x43bb1e` → `0x700aa0` | The full log at `0x4b2359` uses mask `0xff` through `0x43cde0` and `0x43d170`. Month and year come from the saved tick. The short chart annotation requires bit `0x20`, excluding this type. |
| Narrative `0x43aa10` | `0x43b81c` / `0x43b76c` | `0x43ac2e` → `0x43ac4a` → `0x7015fc` | Tavern entry at `0x407247` reads the latest row after skipping one trailing town entry (`0x23`). Types `0x20–0x3f` change the preface. Both paths reach the reader. Governor calls at `0x40ce20` and `0x40d1ae` inspect recent rows with the appropriate faction flags. |

The type and city reads are at listing lines 4747–4752 and 412472–412475. Neither formatter creates the row. Three checks narrow the possible sources.

* **Direct calls.** All 64 direct references to the appender decode as calls. The argument for `0x45e018` is 23 bytes back. A 20-byte window alone would miss it. At `0x45ed87` the low byte is `0x21` or `0x22`. Two predecessors of `0x460f0b` supply `0x11` or `0x13`. No reviewed argument supplies `0x0c` or `0x8c`. The latter matters because `0x43cac6` and `0x43d142` can clear the high bit.
* **Other writes.** Loading at `0x4014a0` can restore existing rows and the cursor. Initializing and shifting the journal clear or copy rows. The reviewed neighboring writes affect faction masks. Neither binary contained an absolute pointer to the appender or either reader. Decoded direct operands and these aliases cannot exclude every indirect write. Injecting a row into a save would only test display.
* **Town sources.** The monthly consumer at `0x460aa0` requires a positive pending type, a nonzero random remainder modulo five and ship index −1. Cases 3, 4, 5, 6 and 8 can dispatch. Type 12 takes the range exit at `0x460ad9` and clears at `0x460be0`. The bartender's pending-event replies at `0x44c700` cover 3–11. The ship selector at `0x4600d0` emits purposes 3, 5, 6, 7, 9 or 10. No type-12 journal call emerged from the dispatch resolver at `0x44d2e0`. A hull or treasure-ship identifier of 12 is a separate field.

## 2. Separate the market event from reading about it

Use a private copy of the 1 January 1660 Guadeloupe save for Incognito, Journeyman, SHA-256 `18abd4d0d96c75fb32fef2b1e799fcf4b8c2c1c8f053e36bb79dd9833dd2a27b`. The tests used Wine, a hidden muted 1600 × 1200 guest and synthetic input. Exploratory travel used intermittent 16× clock scaling and ordinary steering. Relaunch at the comparison checkpoints with the stock clock. All ticks below are from saves. The docked screenshots establish the visit and visible values without sampling the tick of each frame.

### Economic control

From Guadeloupe sail via Nevis, Montserrat and Antigua to Lolita. Speak with the mayor on March 31 and inspect his announced route. Follow the governor transport to Guadeloupe without attacking. On April 7, dispatch 20 links Lolita (116) to Guadeloupe (13) on ship 33. By April 20 the ship has taken damage in combat. Reload the approach near Montserrat at tick 21990, retain the westward heading and quicksave near Nevis without docking or reading reports.

| April 25, 1660 | Governor ship | Guadeloupe prosperity | Raw purse | Six stored prices | Montserrat prosperity / purse / prices |
| --- | --- | ---: | ---: | --- | --- |
| Tick 22891 | Damage 870, opponent cleared | 79 | 2630 | 5 / 12 / 7 / 13 / 6 / 2 | 84 / 1866 / 3 / 18 / 8 / 10 / 4 / 2 |
| Tick 22939 | Dispatch gone | 39 | 2630 | 4 / 9 / 6 / 10 / 4 / 2 | 84 / 1866 / 3 / 18 / 8 / 10 / 4 / 2 |

Guadeloupe's raw stocks stayed at 39 / 9 / 30 / 9 / 34 / 0. Montserrat's population and stocks also matched across the two saves. Montserrat is a same-save comparator. There was no second merchant visit during these 48 ticks. The eight journal records matched, including their dates. No governor loss or gold entry appeared. The April 26 save at tick 23003 retained the lower prosperity.

This fits the damage path at `0x46b084` through `0x46b773` and ship removal at `0x414c00`. At damage 1000 it passes reason 2 to the dispatch resolver. Governor failure halves prosperity, refreshes prices and reports only reasons 0 or 3 (listing lines 170088–170092 and 170528–170529). The caller was inferred from the route and snapshots. No live breakpoint confirmed it. The governor success branch, which credits 1000 to the purse, was outside this trial.

### Reporting and restart controls

1. In a separate April 24 Guadeloupe visit (arrival save tick 22699), ship 33 is still active. Open Merchant, speak to the bartender and barmaid, inspect the log and return to Merchant without trading. The two Merchant images matched byte for byte. They showed 876 gold, 111 tons and prices 5 / 12 / 7 / 14 / 6 / 2 in food, luxuries, goods, spice, sugar and cannon order. The April 24 spice quote differs from the following day's stored value.
2. In the sailing branch, dispatch 11 carried immigrants from New London to St. Kitts (38) aboard ship 32. From tick 23003 to 23916 the dispatch resolved and population went from 19 to 29. Row nine records April 27, tick 23242, type `0x03`, city 38 and favorable mask 2. The dispatch increments population by ten, calls `0x44d755` and marks the faction at `0x44d764`. The monthly call at `0x460b6f` lacks that faction mark.
3. On May 5 in Guadeloupe (tick 24780, save SHA-256 `620dca28d7bea6083e664ce87960f1916836d8112c975019490fbe793fc5e352`), open Merchant, check the Captain's Log and enter the tavern. Both identify St. Kitts immigration. Restart and load the identical arrival save. Check Merchant, read the two reports again and revisit Merchant. The initial, reloaded and final Merchant frames matched byte for byte at 806 gold, 111 tons and 4 / 9 / 6 / 10 / 4 / 2. Only successful Merchant captures count. The later saved prosperity of 40 and raw purse of 2420 span travel and a calendar change. They cannot isolate a consequence of reading.

The two save censuses covered 58 files with 52 distinct hashes, 26 from this investigation and 26 earlier. Neither active type occurred. This bounds the result to the sampled saves and traced code. It cannot exclude a transient row, another career, edition or unexplored precondition.

## 3. What On the Account covers

[MarketNews](../../tests/ContentCompliance/MarketNews.cs) docks seed 21 at Havana and forks one serialized approach with unrelated traffic removed. The courier starts at the destination. Normal delivery or loss resolves the event. [The checks](../../tools/compliance_lib/market_news.py) compare day 3, day 3.5 and day 5.5, including the same Santiago market across branches.

| March 4, 1690 at day 3.5 | Governor wealth | Merchant purse | Sugar stock in tons | Buy / sell | Visible result |
| --- | ---: | ---: | ---: | --- | --- |
| Neutral | 6600 | 6600 | 124.83 | 33.50 / 29.34 | No courier news |
| Governor delivered | 6850 | 6600 | 124.83 | 33.50 / 29.34 | Governor Álvarez, arrival headline and dated port entry |
| Seedlings delivered | 6820 | 6600 | 130.83 | 32.57 / 28.53 | Production +0.45 t/day, headline and dated trade entry |
| Governor lost | 6600 | 6600 | 124.83 | 33.50 / 29.34 | Loss pending until day 5 |

The loss leaves the incumbent in office and produces a local headline when overdue. By day 5.5 wealth is 5943.30 and the purse is 6594.53 after the daily update. In this staged loss there is no courier journal entry. The current delay, ten-percent loss rule and price response differ from the original governor control. A letter describes its origin at departure. The captain's local report reflects the port now. Reading twice and reloading preserve the measured state. These are controls for independent economic changes and dated reports. Neither supplies a PC gold expectation.

Run `tools/compliance revalidate` with the private files for both switches, writers and town gates. Run `tools/compliance check --issue 163` for current behavior. In the rendered runs choose Continue → Merchant → Sugar, return to Governor, then open Ship’s log twice from pause. Save the seedling career through the pause menu and continue its dated slot in a fresh process. Compare both headlines, dated log, wealth, stock, quotes, ports, company, Notebook and clock. These use synthetic input with dummy audio. The private save comparison and PC play remain separate from CI.

**Next discriminating test.** In fresh stock careers monitor the first argument at `0x43a970` for `0x03` as a positive control and for `0x0c` or `0x8c`. Snapshot active rows to catch other writes. On a natural hit, identify the caller, city and eligibility condition. Compare prosperity, purse, stocks, prices and journal at that town and a second port immediately before the write, after the write before reading, after reading at the same time, and after restart. Until then a gold-specific opportunity remains unverified.
