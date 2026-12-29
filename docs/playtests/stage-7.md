# Stage 7 playtest

[Design §§20–21 and 28](../design/game-design.md) ask for a reason to keep earning gold late in a career. Try using your first cache to fund a storehouse, then decide how much of your share you would spend on building and defending the cove. This guide includes puzzle solutions. Keep a separate copy of an older career before saving over it. The Stage 7 release writes version 7. The rival caches below arrived in [Stage 8](stage-8.md), which also reads older saves and writes version 8.

## Follow a torn chart

Open **Contacts and leads → Treasure and legends** in Tortuga. At sea start with **J → Ships → Contacts and leads**. Two charts are free. The other four cost 200–500 pesos each. Compare the coastline and compass direction with the three lettered marks. Press **I** or the right stick to see exact bearings.

1. On seed 7, **The cooper’s wages** points 062° from Rochelois Bank to Boarded Shack. Choose the mark and plot a course. Make sail and press **H** to hand the helm to the pilot. Watch for the approach and press **Enter** beside the landmark. If a port shares the anchorage, pick the shore party.
2. Take six hands beyond the sailing crew. Follow **Sailors’ cairn → Reed ford → Twin stones**. Watch the marker, hours and provisions. On a second attempt try a wrong turn, leave the expedition, save and return. The spent route should stay crossed out. Time the search from landing to recovery against the five-minute design target.
3. Check that the crew chest grew by 1,800 pesos and the captain’s purse stayed put. Reopening the find must pay nothing.
4. In a separate seed 7 start, buy **Salt in the strongbox**. Try the ink line at 299°. Ask the pilot in port to check it and try 185° toward Skull Rock. Reload and check that the corrected line survives. On another seed, compare the sites.

## Hunt a rival’s buried fortune

In a seed 7 start at Tortuga, go to **The Turned Turtle → Meet a chart dealer → Laurens de Graaf’s cache**. Buy the coastline for 90 pesos. The sketch shows one quarter. You can try a match now. A wrong choice costs six hours and stays crossed out after a reload.

For the whole chart, collect the remaining pieces from Santo Domingo, Petit-Goâve and Léogâne. The four sellers charge 570 pesos altogether. You can also buy the bearing at a hideout tavern or claim it after bringing the rival to terms. New names enter the list as their years arrive.

Match **C · Santa Laura**, plot the anchorage and land. Choose **Sailors’ cairn → Low stone bridge → Lime kiln**. The crew receives 5,600 pesos once. Check the rival’s grudge and reopen the journal. All four legends should be open even if this is your first find.

## Recover a wreck and solve a legend

Use **The lost packet** to practise. Bring four spare hands. Take bearings, choose a station in the reported arc, and cast the lead. Each of those jobs takes six hours. Check depth and bottom together before committing the divers for twelve hours. On seed 23 at Hogsty Reef, station 3 is 058°, six fathoms over gravel. Recovery adds 2,600 pesos to the chest. Try leaving and reloading after a cast. Check the sounding book again after a squall or a rival interrupts the search.

The first recovery opens four legends. Each has five finds alternating between shore and sea. Check that each unlocks just the next chart. On **The Bell Beneath the Tide**, revisit the finds before answering. The note stops when the diver plugs the pipe. That observation earns the 5,000-peso settlement once. See whether the final account leaves room for doubt.

## Make a home for the fleet

Choose **Hideout** under **Contacts and leads**. Compare shelter, trade, secrecy and the voyage to each cove. In the seed 7 run above, sail from Boarded Shack to **Pilot’s Cut**. Press **Enter** at the anchorage. Claim the cove for 600 personal pesos and seven days. Try building the storehouse before dividing the loot. With only 100 pesos left you cannot afford it. Divide for a 450-peso share, build for 380 pesos over three days and check that 170 remain.

| Building | First level in pesos | What to check |
| --- | ---: | --- |
| Dock | 520 | Repair the flagship and berth a spare ship before division. Retrieve it after the crew returns. |
| Storehouse | 380 | Deposit goods and gold. Compare morale and the forecast before and after. Divide at a port or the cove and look for a single payout. |
| Tavern | 340 | Recruit the willing hands, check the limit, hear a report and check its date. |
| Lookout | 280 | Look for passing ships. Each level adds three days of raid warning. |
| Battery | 650 | Assign a captain to guard the cove, check the defence estimate and recall the ship. |

Level two costs four times the first price and level three costs nine times as much. Building takes three, six and nine days respectively. Founding and all 15 upgrades cost **30,980 personal pesos and 97 days**. At capacity expect three berths, 48 tons of goods and 12,000 pesos of undivided gold.

Watch exposure as ships call, building supplies arrive, prisoners talk or officers betray you. At 65% or more, look for a nearby hostile vessel or rival. Compare returning to defend, evacuating stores and leaving the battery and guards to fight alone. After a loss, recover the remaining stores and rebuild. Empty the old cove and resolve any raid before moving. Buildings stay behind.

## Reproduce the checks

```sh
dotnet test --project tests/OnTheAccount.Tests --filter-class OnTheAccount.Tests.TreasureTests
dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/capture /tmp/treasure --scene=career --seed=7 --keys=pad.DpadDown@2.4,pad.DpadDown@2.7,pad.DpadDown@3,pad.DpadDown@3.3,pad.DpadDown@3.6,pad.DpadDown@3.9,pad.DpadDown@4.2,pad.DpadDown@4.5,pad.A@5,pad.DpadDown@5.8,pad.DpadDown@6.1,pad.DpadDown@6.4,pad.A@6.9,pad.A@7.6,pad.A@8.5,pad.A@9.4,pad.A@10.5 --shots=2.5,5.6,7.4,8.2,9.1,10.2,11.2
tools/capture --stress --ships=20
```

The seed 7 voyage test uses the starting ship, wind, supplies and purse. It sails both legs with helm and sail commands. The legend test arranges arrivals, supplies and weather. The full construction test supplies funds and places the ship at the cove. Raid tests arrange hostile vessels. The migration test loads a Stage 6 career, checks the story, courtship and warrant, then compares two replays after 500 ticks. Captures inject button presses. Discovery time, long-term balance and physical controller comfort need human playtesting.
