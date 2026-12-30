# Can a captain pursue the Silver Train?

[Investigation 159](https://github.com/nicolas-found42/pirates-life/issues/159) · WLD-050 · 29 December 2026

**Keep the dated sea convoy.** It gives the captain a named ship, a time and a destination to pursue. The Windows evidence distinguishes a Treasure Fleet destination (event `0x40`) from a Silver Train location (`0x41`). The two location formats for the train survive, but the checked campaign paths yielded no producer for that row. An independent overland route, departure schedule, interaction and reward remain unverified. Nothing here establishes a reason to add one or to award treasure.

## 1. Who creates a report?

The supplied English GOG Windows installation reports 1.0.2.0, build 30927. The packed Steam executable has the same version resource. The [pinned files](../../compliance/reference/pc.json) include both executables, the mapped image and the listing. Addresses below use image base `0x400000`. Comparisons with the installed GOG executable cover the cited instructions and strings. The runtime results apply only to GOG. They do not assume identical code across distributions.

The journal appender at `0x43a970` (listing lines 326268–326310) takes the event byte and three arguments. Each 28-byte row at `0x862d10` contains the event at +0, first argument at +4, world tick at +16 and **captain's** coordinates at +20 and +24. For both silver events the first argument is a city index. Looking up the name at `0x8dbd08 + 12 × index` says nothing about the position of a train.

| Display | Direct caller sites and observed data flow |
| --- | --- |
| Dated journal `0x43b8e0` → `0x700a14` (5158–5164) | `0x43cb07` renders a recent or single row. `0x43d170` renders a row of the full journal. The Ship's Log menu at `0x4b2359` uses mask `0xff`. The chart's recent-event path at `0x447ce5` requires bit `0x20`, excluding both silver types from this overlay. Other chart layers are separate. |
| Narrative report `0x43aa10` → `0x701550` (412688–412692) | `0x407247` at tavern entry reads the latest row, stepping past a trailing town visit (`0x23`). The greeting varies with event type. `0x40ce20` and `0x40d1ae` in a governor's audience select recent rows by national-interest flags. All three read the saved city argument. |

### Check the writers

`tools/compliance revalidate` reports every direct call address grouped by raw event under `reachability.findings.WLD-050.direct_call_sites_by_raw_type`. The 64 relative references resolve to calls in the GOG disassembly. No direct jump or absolute appender pointer surfaced in the inspected text. In 18 calls other instructions intervene between the final literal push and the call. A scan limited to the preceding 20 bytes would even miss the type at `0x45e018`.

- At `0x45ed87`, the low byte of the register is a condition result plus `0x21`. The outcomes are `0x21` and `0x22`.
- At `0x460f0b`, the two incoming branches push `0x11` at `0x460ea2` or `0x13` at `0x460f09`. The neighboring calls at `0x460eb9` and `0x460ede` push `0x10` and `0x12`.
- None of the reviewed arguments produces `0x41` or `0xc1`. A reader can clear the high bit at `0x43cac6` or `0x43d142`. This matters when checking an imported row. The save transfer at `0x4014a0` copies existing rows, initialization at `0x471ae1` clears them and the capacity shift at `0x43aa05` moves them. Flag updates at lines 169998–170023, 253216–253231 and 253492–253507 affect bytes +1 and +2.

The sea control has a specific writer at `0x4088f4`. Visit the barmaid (choice `0x202`) with the visit's conversation bit 2 and town flag `0x2000` clear. A random topic can take case 3. It needs an active destination at `0x722a08`, a previous row other than `0x40`, and a distance below 115 between the port and destination. The distance is the larger absolute coordinate difference plus half the smaller, rounded down. The game writes `0x40` with that destination, then marks convoy hulls with `0x20000` (406430–406559). At the next qualifying berth the code adds 1,000 ticks and clears that flag (331589–331600). This is a docking delay. It does not establish visibility on the chart.

## 2. Dated PC trials

The tests used a private Wine prefix, a muted hidden window, synthetic input and the unmodified English GOG executable. Compare the tavern, Captain's Log (F4) and chart (F6) from Check Status. Leave without asking in the control. For the other path choose the barmaid and record what she actually says. A different random topic is a separate observation. Check the saved rows independently of what fits on the chart.

The [earlier voyage](world-audit.md#114--map-33--original-treasure-fleet-investigation) gives a calendar control. In the Incognito Journeyman saves, 11 and 24 January 1660 (ticks 2,119 and 4,641) have one journal row, no silver report and no active fleet destination. The February scheduler at `0x460480` can start an inactive fleet. On 12 and 24 February, slots 28, 31 and 32 head for Caracas. Slot 28 moves from (426.098, 52.500) to (402.913, 55.498) in map units. The saved destination is Caracas on both dates with no silver report yet. The ships can move before a captain hears about them.

### Before the shipment at Guadeloupe

Load the Incognito Journeyman Guadeloupe checkpoint twice (1 January 1660, SHA-256 `18abd4d0d96c75fb32fef2b1e799fcf4b8c2c1c8f053e36bb79dd9833dd2a27b`). Both arrivals were at tick 153. Both logs initially showed a town visit. On 9 January, leaving the tavern without asking kept that single row (save tick 1,676). Asking the barmaid yielded a carpenter tip for the English sloop Royal James. Space opened a map naming that ship with a dashed Antigua–Trinidad route. F4 then showed an English smuggler bound for Trinidad. The save at tick 1,680 contains the additional event `0x42` at tick 1,653. Here the first argument is nationality 1 and the **second** is city 41 decimal. Neither is event `0x41`.

The ship in slot 96 sailed toward Trinidad in both saves, at (419.300, 108.570) without asking and (419.301, 108.690) after asking. The regular F6 view around Guadeloupe did not show an independent inland route. The fleet was inactive. An earlier pilot also entered the governor's audience and was excluded from this comparison.

The paired runs used a 3024 × 1964 game window. Part of the inset title fell above the visible frame. A third load at 1600 × 1200 drew the complete heading identifying an English sloop headed for Trinidad. This time the random tip mentioned gold aboard Royal James. The comparison verifies the inset's framing and route only. It does not substitute the gold tip for the carpenter observation.

### Active shipment at Puerto Cabello

Load the same 18 April 1660 approach twice (tick 21,451, SHA-256 `637f44dc03e173b0997d2dd0f2240629a839bf57384114270b327161328ea551`). Let the ship dock without steering. The arrival autosaves are two ticks apart. The conversation is randomized. The positive visit drew the fleet topic on the first attempt.

| Observation | Enter tavern and leave | Speak to the barmaid |
| --- | --- | --- |
| Arrival on 18 April | Tick 21,517 | Tick 21,519 |
| Log before the conversation | Guadeloupe and Puerto Cabello visits | Same two visits |
| Tavern and log afterward | No new report | Barmaid names Rio de la Hacha. The returning tavern narration repeats the destination. F4 adds an April Treasure Fleet entry. |
| Quick save on 26 April | Tick 23,044, two `0x23` rows | Tick 23,048, third row `0x40`, city 30 (Rio de la Hacha), written at tick 23,019 |
| Convoy flags in slots 28 and 32 | Both `0x11400` | Both `0x31400` |
| F6 around Puerto Cabello | No train or route line | No additional target or route line in this viewport |

Both saves retain the Puerto Cabello–Rio de la Hacha voyage. On the news branch the two vessels move from (333.724, 64.354) and (330.890, 64.491) to (328.415, 66.163) and (327.888, 67.712). The four-tick difference between outgoing saves precludes a precise timing comparison. The report row itself points back to the captain's location at Puerto Cabello. Neither save has a train row, flagged or unflagged. This visit verifies the news flag on the hulls. It ends before the next docking delay or a prize. No payout was tested.

After reloading each outgoing save, we zoomed out once on F6. Both views cover the water between Puerto Cabello and Curaçao and reach the vicinity of Rio de la Hacha. Neither showed a labeled convoy track or independent train marker. The sampled view after acknowledging the barmaid's news showed the tavern recap. A second, 1600 × 1200 run from the original April approach reproduced the fleet tip with the complete acknowledgment visible. Space returned to the same tavern recap. The stills cannot exclude a transient frame between samples.

## 3. What the current captain can act on

In On the Account, use seed 7, two ready Spanish merchants and a warship in Santiago de Cuba. Advance across the April gathering and enter port. These fixtures stage the starting state. The simulation assembles the convoy and the game handles the inputs.

| Action | Observed result |
| --- | --- |
| Open the chronicle on 4 April 1691 before asking | Seasonal information, no saved convoy report. The tavern offers shipping news. |
| Ask which way the silver fleet sailed | A report dated today names the Santiago source, three ships, La Muralla Real off Santiago and Havana as the next stop. |
| Plot for Havana, accept, make sail and press Tab | The chart focuses Havana, the sailing HUD keeps the course, and the targeted escort is La Muralla Real on the Santiago–Havana leg. The interaction ended at identification. |
| Reload on 12 April | The report retains 4 April, warns that it is eight days old and stale, and still offers a course to Havana. |
| Compare two simulation saves with and without asking | Only the informed save has the dated testimony. One day later the same ship IDs sail toward Havana at the same positions on both branches. |

The control supports retaining a sourced lead that goes stale under [design §14](../design/game-design.md#14-living-world) and the [existing convoy decision](world-audit.md#113--map-31-map-32-and-map-34--silver-convoy). A chart course to a reported harbor provides no independent inland target. The April assembly window and unchanged sailing schedule remain deliberate current behavior for this test. The separate PC docking-delay comparison belongs to WLD-048. No campaign rules change here.

### Repeat and interpret

Run `tools/compliance validate` and `tools/compliance check --issue 159`. The two portable observations and four rendered observations test current behavior. Their PC expectations stay unknown. The partial result is intentional because the executable checks alone cannot settle reachability.

On a [prepared private host](stock-replay.md), run `tools/compliance revalidate` for the call inventory and `tools/compliance stock` for the pinned January control. For paired Incognito Journeyman saves, the following reads the active journal up to the cursor at `0x85a100` using the build's serializer (165394–165551). It keeps the raw event byte, city and report tick separate from the fleet's current destination. Never count synthetic parser fixtures as PC observations.

```sh
PYTHONPATH=tools/compliance_lib python3 - control.pirates_savegame news.pirates_savegame <<'PY'
import sys
from pathlib import Path
from stock import parse_save
for path in map(Path, sys.argv[1:]):
    state = parse_save(path.read_bytes())
    print(path.name, state["date"], state["ticks"], state["fleetDestination"],
          state["journalCount"], state["silverReports"])
PY
```

**Remaining test.** Trace journal writes during another untreated career spanning the February launch and changes of destination. Confirm the trace catches the barmaid's `0x40` at return address `0x4088f9`. Record the event and city arguments, tick and caller for any fresh `0x41` or `0xc1`. Compare the complete journal before and after each visit to detect stores outside the normal appender. For a genuine new row, follow the city across a date change and attempt contact independently of the fleet. Only such evidence would justify treating the location string as a separate opportunity.
