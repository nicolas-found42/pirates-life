# Equipment, learning and reference audit

Audit baseline `6235bed`. Use a new test career or a copy of a save for the scenarios below. Our gear is personal property that follows the captain. Fittings stay with the ship.

| Issue and finding | Current choice | Player check |
| --- | --- | --- |
| #60 · KIT-37 | Every ship page reads its nominal speed in metres per second, the unit used by our model. The caption states the ordinary breeze and battle-pace assumptions. | From the title open Pirate-o-pedia → Ship Classes → War canoe. Read 24.2 m/s. Try a ship shows live speed instead. |
| #95 · KIT-01–04 | The deck cutlass and guarded hanger affect Strike. The pocket flintlock and officer’s pistol affect only the opening Strike. The armor line has a separate chance to absorb an otherwise wounding blow. The outfit line helps Strike after changing approach. These act through the existing rival and Subscriber face-offs, leaving group boarding and proof-based outcomes intact. | Equip each tier through a travelling merchant. Start a face-off and read each choice. Use Bargain, then Strike. The jacket applies on that Strike and the pistol no longer applies. Accepting a deal without striking neither uses the opening shot nor consumes equipment. |
| #96 · KIT-05–06 | Ordinary public welcomes start with one courtesy point and more formal ports start with zero. Either footwear adds its tier in points. A welcome takes two points. Basic headwear opens ordinary welcomes and dress headwear also opens formal ones. Rank, work and repeat visits still earn a local introduction. | Compare the public welcome at a port below 150 garrison and at a formal port at or above 150. The new route establishes Acquaintance without moving favor, letter or trust progress. |
| #97 · KIT-07–09 | A stable four-category monthly rotation applies to major taverns and European or pirate minor taverns. A fully owned category leaves its slot empty. Major prices remain fixed across difficulty. Minor traders charge 10% extra and the displayed quote is the amount paid. Charts remain separate. | In a minor tavern buy the first tier and then the upgrade. Reload and inspect the Sea Chest. The upgraded tier persists and both already exercised offers are stale. |
| #98 · KIT-10, 15, 17, 18 | Gift text states what leaves the chest and the necklace’s Word effect. A contact whose confidence preference is public asks for fine jewelry, with the original personal gift still available. Disguise benefits and merchant cover limits appear at the decision. Indigenous and mission services explain when better trade terms or fee reductions apply. | Compare the gift preview with the updated chest. Visit a village, independent port and mission with and without the relevant item. A waived clue fee does not consume the item. In a closed harbour use merchant cover and compare its quoted premium and quantity cap. |
| #99 · KIT-11–14, 16 | Documented strengths are the maintained balance. Relative to each base amount, lookout grows 20% per tier before local visibility, the barometer adds five points of normalized safe storm radius per tier, a musical instrument reduces the negative share term by 15% per tier, and medicine raises wound recovery 25% per tier without changing retirement. Tiers of the rutter change chart visibility. | Equip the glass or its upgrade and compare the lookout horizon at matching times. Use the rutter against the same distant settlements. Test a gross storm crossing with the same pace and sails, then compare a pass just inside its edge. Use the same wound and officer assignment before equipping medicine. |
| #100 · KIT-19–21 | Independent per-item losses resolve before sea captivity. The choice shows retained gear, any loss and the actual attempt duration and chance. A town lock opens on a different timetable, displayed in the arrest scene. Signals retain the time and chance rule without time-of-day simulation. | Save before division or naval defeat. Compare the outcome log against the preceding inventory and the first capture choices. If a tool disappears the screen offers ordinary escape, waiting, or building a boat as appropriate. |
| #101 · KIT-22 | Ship’s papers → Ships now opens the Sea Chest directly. Each owned tier has a rule summary and a link to its own article. | From sailing open Ship's papers, inspect an empty or loaded chest and return. Repeat at 150% text with keyboard and controller. |
| #102 · KIT-23–30, 36 | The book adds entire sections for gear, jobs, fittings, ranks and services, seamanship and field guides. It describes our playable boarding, assault, cover and courtship. Port entries separate fixed background data from local observations or a dated report. Points-of-sail plots come from the actual ship curves. In-page lookups and a back stack keep a reference chain traversable. | Open a hull at the title, inspect its plot and a same-family link. From a port, open that port’s encyclopedia entry and compare the live section with its starting description. Compare a known shipping-letter port with a place for which the captain has no report. No hidden settlement location is added by the service directory. |
| #103 · KIT-32 | Five PC bonus records and their art are present. Normal player access and reset-vs-completed unlock conditions remain unknown. | Follow the local record positions below. A runtime confirmation must start from separate clean and completed profiles and document the input and visible result. |
| #104 · KIT-33–35 | New dismissible coaching appears at a first boarding, settlement and relationship meeting. Replay first-voyage lessons resets the learned list. Standalone prototype choices give keyboard and controller instructions and start a separate scene. | Turn prompts off, open a contact and confirm the underlying choices still work. Re-enable with Replay first-voyage lessons and check the prompt. Run the boarding and ship exercises twice from the practice menu and compare the pre-existing career save. |

## Acquisition comparison

Prices below isolate the price rule from the rewards curve. The reference code clamps a city rating to 1–100, computes `M = (floor(rating / 10) + 5) × (difficulty index + 2)`, then charges `50 × M` for basic and `150 × M` for upgrade. These are controlled ratings, not observed offers at named ports. See `resources/decomp/all.c` around lines 3192 and 407032.

| Matched price test inputs | Basic | Upgrade |
| --- | ---: | ---: |
| PC rating 20, Apprentice | 700 gold | 2,100 gold |
| PC rating 20, Swashbuckler | 2,100 gold | 6,300 gold |
| PC rating 50, Apprentice | 1,000 gold | 3,000 gold |
| PC rating 50, Swashbuckler | 3,000 gold | 9,000 gold |
| Our major port, spyglass, Landsman or Terror | 240 pesos | 720 pesos |
| Our minor port, spyglass, Landsman or Terror | 264 pesos | 792 pesos |

For a controlled 1,200-unit first chest before other adjustments, the original shares at 5% and 50% are 60 and 600. Our 25% share is 300 on either difficulty before allocating protected savings. This is a normalized reward comparison, not live first-voyage earnings or an exchange rate. A recorded pair of matched voyages under controlled trade and prize workloads remains to be collected. Predictable equipment prices support planning against our time and morale costs. A settlement surcharge marks the convenience of buying along the way.

## Original practice and hidden references

The original encyclopedia menu is reachable through the normal sailing interface. See the local macOS capture `playthrough-batch3a/05-f8.jpg` and the pause menu registration at `resources/decomp/all.c:336568–336580`. Rendering entry at `004cb470` consumes existing article content. The audit located these records in the pre-category part of the English source text. A search for direct bonus name or asset use in the decompiled listing did not establish an unlock handler. A general F8 index capture does not identify the five records.

| English record heading line | Related archive asset |
| ---: | --- |
| 7 | Pak7.FPK / pedia_bonus3.dds |
| 11 | Pak6.FPK / pedia_bonus.dds |
| 15 | Pak7.FPK / pedia_bonus2.dds |
| 19 | Pak6.FPK / pedia_bonus4.dds |
| 23 | Pak2.FPK / pedia_bonus5.dds |

The shipped English readme notes a correction to dance-help flash timing (line 741) and a difficulty-based ratings change (line 748). The local listing has standalone naval practice flow around lines 8798–8825 and 418320–418327, and the fencing setup around lines 3382 and 166604–166753. Those paths establish separate practice concepts in the executable. A stock installed route to a repeatable stand-alone dance, sword or naval exercise remains unverified. Our reachable relationship lesson teaches interaction rather than timing because the current design deliberately uses conversations, work and letters.

## Evidence commands

Run the focused equipment checks after restoring the test project.

```sh
dotnet test --no-restore --project tests/OnTheAccount.Tests -- \
  --filter-class '*EquipmentAuditTests' --filter-class '*EquipmentTests' \
  --filter-class '*ShoreGearTests'
```

The test set checks equipment purchase, deterministic stock, effects, conditions, loss ordering, article generation and legacy inventory validation. In a 1440 × 900 embedded build, the title reached a 195-entry guide and the War canoe and Mail runner pages both rendered their 24.2 m/s nominal values and individual wind plots. The prototype menu opened a fresh boarding exercise, Escape returned to its menu, and relaunch recovered the same opening exercise. A physical-controller pass and the full set of route and outfit comparisons remain to be played through.
