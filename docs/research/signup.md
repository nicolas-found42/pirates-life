# What a first captain can choose

[Issue #164](https://github.com/nicolas-found42/pirates-life/issues/164) covers CAR-001 through CAR-006 and WLD-107. Keep first-visit access, a separate choice of patron and berth, a persistent portrait and the four difficulty presets. These choices let a new player see the opening costs and choose a challenge before committing a save. The trade-off is more information on the first screen and less of the PC game's staged introduction. The optional papers give the details without adding a mandatory step. This preserves the [career design](../design/game-design.md#22-career-ageing-and-endings) and [earlier implementation](career-audit.md).

## PC evidence and limits

The supplied English GOG 1.0.2.0 (30927) recording of eras and options shows the signup screen at 9.871 seconds. Apprentice, Fencing and 1660 are selected. Five dates run from 1600 to 1680, with the date choices dimmed. The clip alone cannot establish whether any prior save was readable.

In the supplied listing the startup path at `0x471860` reads the slot scan at `0x4b04e0`. Signup at `0x471a40` initializes experience and specialty to zero and the era index to three. It skips option editing without a readable slot and forces era three for Apprentice. The date controls at lines 92890–92930 separately exclude Apprentice. The portrait selector at line 92785 combines specialty and experience, producing 25 possible indices. The starting table at lines 93469–93570 uses town nationality and year. For 1660 England the row gives a Sloop, 40 crew, 8 guns and 100 base gold. Apprentice adds 500.

These are menu observations and static findings. They do not measure an original voyage, every illustration or the PC retirement outcome. The five PC experience levels affect several systems, including division (line 407557). Their titles do not imply a conversion to our four presets.

## Reproduce the current design

Run `tools/compliance check --issue 164` with the [rendered prerequisites](../../compliance/README.md). The [signup checks](../../tools/compliance_lib/signup.py) use synthetic focus and Enter at 30 Hz in isolated, muted 1440 × 900 sessions. The [simulation checks](../../tests/CareerCompliance/SignupCampaign.cs) run in the portable gate. The report retains public UI manifests and full frames. Inspect the images alongside the assertions. A texture name can verify the visible control's selection but cannot detect incorrect pixels inside the asset.

1. **First visit and dates.** Open New career on an empty profile. Before editing the name, check 1690, Gunnery and Able Seaman. Open the era, specialty and difficulty menus. Six dates, five specialties and four presets are immediately available. The 1690 summary places England, Spain and the Netherlands against France in the Nine Years’ War. The seed 7 simulation crosses all 240 English combinations of these choices and both departure options.
2. **Papers and direct departure.** Select Woman, Watch cap, 1660, England and Charm. At each of Bridgetown and Tortuga, compare Read embarkation papers followed by confirmation with Set sail from a second empty directory. Repeat both on Landsman. Check the displayed terms, arrival, saved profile, ruler, English standing of +5 and flagship. Both ports start with a Brigantine, 46 crew, 20 guns, 10 tons of provisions and 1,000 pesos on Able Seaman or 1,500 on Landsman. Tortuga remains pirate controlled. Repeat save and load across all 40 English 1660 combinations in the simulation.
3. **Identity.** Select Cocked hat, Headscarf and Watch cap for each gender. Keep Woman and Watch cap while changing era, patron, specialty and difficulty, checking the new summary each time. On two copies of the same reviewed Barbados save, use Continue → Ship’s papers and Divide → Retire today → Retire and finish the career. Only the second copy receives staged retirement funds. Compare the face in setup, Embarkation papers, Ship’s papers and the epilogue. This exercises one retirement outcome.
4. **Difficulty.** Read all four descriptions before selecting. Compare two discharged sloops over 12 ticks below the load cap, one engaged and the other uninvolved. Fire from 90 units away with fixed positions and still wind. At seeds 1, 3, 6, 12, 9 and 10 compare each ordinary shot to an independent contact control with enemy luck set to one. These cases cover a miss on geometry, a contact miss on every level, each hit threshold and a hit on every level. Check velocity and range too. At Barbados set English standing to −60, choose daylight merchant entry without a bribe, and compare actual arrests at seeds 4 and 12. Repeat the plan under high inspection at night to test the cap. Refuse an unaffordable bribe without advancing time.

### Matched outcomes

For seed 7, English Gunnery, Able Seaman and a home departure, both eras start at Barbados on 1 March. Four of the six major-power relationships change between the two dates. Sugar stock and quotes at the three shared sample markets agree even though starting wealth and merchant funds differ.

| Year | Open ports | Barbados and Havana, each | Gibraltar | Coro |
| --- | ---: | ---: | ---: | ---: |
| 1660 | 52 | 6,270 | 3,040 | Closed |
| 1690 | 53 | 6,600 | 3,200 | 3,200 |

A larger simulation used 2,048 matched shot seeds and 256 daylight approaches. The 1,732 contacts below exclude shots that missed on geometry. Enemy aim changes conversion on contact. The uninvolved sloop stayed at factor one. Exposure changes are percentage points relative to Able Seaman before the 85% cap.

| Preset | Aim and reload | Hits per 1,732 contacts | Pressure step | Daylight exposure | Arrests per 256 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Landsman | 0.80 | 497 | −10 | 49.436% | 116 |
| Able Seaman | 1.00 | 630 | 0 | 59.436% | 138 |
| Sea Dog | 1.16 | 735 | +8 | 67.436% | 161 |
| Terror | 1.32 | 839 | +16 | 75.436% | 175 |

The sampled counts describe this setup. The commit gate uses selected deterministic cases and exact factors. Coverage remains partial for the broader PC comparisons. The UI trials sample specific routes, and neither the complete PC experience formulas nor every combination of rendered choices is replayed.
