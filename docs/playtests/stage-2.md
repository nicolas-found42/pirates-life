# Stage 2 playtest

Start a career in Tortuga. The six ports from [Stage 1](stage-1.md) are still there, now part of a [continuous Caribbean survey](../research/2004-chart-and-trade.md). Every harbour has a market. Smaller villages, missions, ruins and reefs are places to find from the water.

## Sail by the chart

| Action | Keyboard | Controller |
|---|---|---|
| Open chart at sea | M | Back / Create |
| Switch between ports and landmarks | I | R3 |
| Turn a page | [ or ] | L1 or R1 |
| Set course | Enter | Cross / A |
| Let the pilot steer or take the helm back | H | Triangle / Y |
| Pause or resume | P | L3 |

Select a port and compare its sailing time with a port the same distance upwind. The estimate accounts for sail damage, tacking and currents. Winter fronts come through the west. June through November brings a higher storm risk. Wind bearings tell you where the wind comes **from**. The blue arrows show where the current takes you.

The landmark view has a local chart and an inset showing where it sits in the Caribbean. The open circle marks a safe place to stop. Choose Formigas Bank and watch the distance fall. The pilot runs at up to five times normal speed in clear water, slows for traffic and shoals and gives the helm back in danger. Arrival pauses the game. Resume to steer. For Panama, Gran Granada or Puerto Príncipe, put in at the landing connected to the inland town.

## Check the market and the news

1. Visit the merchant. Scroll past logwood to cocoa and munitions. Buy several tons and check the next price, cargo space and purse. Selling spare provisions leaves a month's food if you have it.
2. Call at a port again after ships have arrived. Compare the ship and date beside a tavern report with the chart. A new contact rounds prices. Regular contacts give more precise figures. A report over 90 days old is marked as old news. A visit gives you local prices first hand.
3. Look for a ship carrying settlers or a governor. If she reaches her destination, look for the change in the governor's office. A diverted ship cannot deliver her orders to another port. A missed shipment only raises the price of the missing goods once it is overdue.
4. At a closed harbour, check the buyer's offer and the risk of seizure. A trip takes six hours. Customs remembers recent runs, including after a save. Compare the loss of cargo and standing on seizure with payment on delivery.

## Reproduce the checks

Run from the project root. The first three commands need only .NET. The captures use Godot's embedded Metal surface and dummy audio on macOS.

```sh
out=$(mktemp -d)
VOYAGE_LOG="$out/run" dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/capture --stress
tools/capture --stress --ships=20
tools/capture "$out/chart" --movie --scene=career --seed=3 --at=0,0,90 --hour=.35 \
  --keys=M@1.15,pad.DpadDown@2.7,pad.A@3.6 --shots=1,2.4,3.35,4.3
tools/capture "$out/reef" --movie --scene=career --seed=3 --at=0,0,90 --hour=.35 \
  --keys=M@1,pad.RightStick@2,pad.A@3,pad.Y@4 --shots=1.75,2.8,3.7,5,8,12
tools/capture "$out/temple" --movie --scene=career --seed=3 --at=1366.9,-1929.6,257.7 --hour=.35 \
  --keys=Q@.1-.82,M@2,I@3 --shots=.65,1.4,2.8,3.75
tools/capture "$out/market" --movie --scene=career --seed=3 --keys=Enter@1.15 --shots=1,2
```

| Check | What it establishes |
|---|---|
| `AtlasTests` and `MapTests` | Coverage of the 58 terrain fields and all 44 scenario towns. Clearance at four-metre intervals for 3,192 ordered routes between ports and sea exits, plus approaches from Tortuga to all 200 marks. |
| `MapTests` under normal settings | Captains sail all 27 hulls in both directions among the six original ports, 810 voyages. The optional `FULL_SAIL=1` extends this to every pair of ports. |
| `LivingWorldTests` | Two unattended worlds, seeds 3 and 47, from 1 March 1690 to 1 March 1722. Each month checks population, wealth, forts, stock and ship replacement. Each year checks deliveries and the movement of all nine goods. Every town receives cargo within each two-year period. A save taken at year 16 must reproduce the entire final save. |
| `LivingWorldTests` crossing runs | A sloop follows the real pilot under a steady easterly with no traffic or storms. Times count scheduled simulation ticks including passage speed. A live voyage may be interrupted. |
| `LettersTests` and `SaveTests` | Arrival, loss, release, prices, contraband, stale reports, migration from six ports and restoring a running career. |

## Saves

Opening a version 1 save expands the chart in memory. It keeps the company, cargo and original merchants' holdings. A ship at sea moves with the local coast to a safe position. The next write uses version 2. Stage 1 cannot read it. Keep a copy of old saves if you plan to return to Stage 1. The save folder retains only the most recent previous file for each slot.
