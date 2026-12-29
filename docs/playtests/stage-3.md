# Stage 3 playtest

Four nations now remember what you do for them and to them. Wars start and end when a ship brings the news. Governors, merchants and taverns have work about real ships, shortages and losses. What you fly and how you treat people changes who runs, who fights and who gives up.

[Stage 1](stage-1.md) covers sailing and fighting. [Stage 2](stage-2.md) covers the chart and trade.

## New controls

| Action | Keyboard | Controller |
|---|---|---|
| Choose a flag | K | L2 |
| Ship's papers, now with Orders and a fuller Nations page | J | D-pad left |
| Turn a page of the papers | [ or ] | L1 or R1 |
| Show the numbers behind a choice | I | R3 |

A ★ marks work: on a door in port, on a ship, and on the chart. A ▲ marks a ship that is after you.

## Serve somebody

1. Call on the governor at Port Royal. He tells you who is at war and what he needs done.
2. With 10 standing he grants a letter of marque. It is free unless another nation already ranks you. Ranks come one step at a time, and only in person. The sheet says how much standing the next one needs.
3. Raid only his enemies. The panel beside a ship says when attacking her would break your word to somebody.
4. Take an escort. The offer gives a distance to keep from the ship. Stay within that range for more than half the distance she sails and see her into port from sea. The Orders page shows the share you have guarded so far. If you wait at the destination or miss her arrival, you earn only 40% of the pay and standing. If raiders take her, you have failed.
5. Reach Vice-Admiral with one nation and its enemies will not raise you above Commodore. If two nations that both trust you that much go to war, you have six months to declare for one.

| Rank | Standing | What it brings |
|---|---|---|
| Privateer | 10 | Lawful raids on its enemies |
| Captain | 25 | More men sign on |
| Commodore | 40 | Repairs at three quarters of the price |
| Knight | 55 | Better prices and fresher letters |
| Vice-Admiral | 75 | A warship at your call, free repairs |
| Lieutenant-Governor | 90 | A say in who governs its towns |

## Take the work

| Work | How it is done |
|---|---|
| **Escort** | Keep a merchant or a messenger company to her port |
| **Freight** | Carry somebody's cargo. Land all of it |
| **Supply** | Bring a short town what it lacks |
| **Envoy** | Carry a messenger under a white flag, even into a closed port |
| **Hunt** | Take or sink one named ship |
| **Intercept** | Stop a ship before she arrives. If you let her go, she keeps her orders and the job stays open. |
| **Blockade** | Keep station off an enemy port for 20 days |
| **Rescue** | Reach the beach before time runs out. Once the survivors are aboard, the countdown shows how long you have to bring them home. |

Call at any port of the nation you did it for to be paid. Work for the brethren is paid at any haven. You can hold three pieces of work at once. The Orders page sets a course for any of them, or gives one up. Giving up costs some of your Word.

## Choose a flag

| Flag | What it does |
|---|---|
| **Your own** | Fools nobody and warns nobody |
| **A nation's** | Its friends let you close, until somebody looks twice. A bar shows how near they are to seeing through it. Warships look harder. Keep your bows off them |
| **Black** | Offers mercy. Ships that fear you *and* believe you strike without a shot. You are no longer lawful |
| **Red** | No mercy. Weak crews break, strong ones fight harder, and nobody will ransom you |

**Fear** and **Word** are on the flag sheet and the Nations page. Fear fades and Word mends, both slowly. Sparing a ship, keeping terms and finishing work build your Word. Killing people who gave up ruins it.

Try this: chase the same kind of merchant under your own colours, then under the black flag. Then break terms with a prize and see how the next one behaves.

## Make an enemy, and make it up

At −40 a nation closes its ports and sends ships to find you, three at most. One stretch of coast can also shut its gates sooner, if you keep raiding off it. That passes in a month or two.

| Way back | Terms |
|---|---|
| **Fine** | Paid to its governor, or through a haven for more. Dearer the worse things are, and each time |
| **Work** | Anyone who will still deal with you may have some |
| **Envoy** | Hire one in another nation's port. He only helps if his ship arrives |
| **Pardon** | Offered by a nation at war, if your Word is good enough. Leave its ships alone for a year. Break the promise and it costs you standing and a good deal of your Word, and there is no second pardon for four years |

## Reproduce the checks

Run from the project root. The first two commands need only .NET.

```sh
out=$(mktemp -d)
dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/capture --stress --ships=20
tools/capture "$out/flags" --movie --scene=career --seed=3 --at=0,0,90 --ships=3 --near=200 --hour=.4 --renown=85,85 \
  --keys=pad.DpadRight@1.2,pad.TriggerLeft+@2.2,pad.DpadDown@3,pad.DpadDown@3.3,pad.DpadDown@3.6,pad.DpadDown@3.9,pad.A@4.5,pad.X@6 --shots=2,4.2,5.4,8
tools/capture "$out/governor" --scene=career --seed=3 --call=portRoyal --standing=england:30 --rank=england:1 \
  --keys=Down@1.2,Down@1.4,Down@1.6,Enter@1.9 --shots=1,3
tools/capture "$out/orders" --scene=career --seed=3 --call=portRoyal --take=escort --sail=1 --standing=england:30,france:-60 --rank=england:1 --hour=.4 \
  --keys=J@2,BracketRight@3,BracketRight@3.4,BracketRight@4.6 --shots=1.6,4.2,5.5
```

| Check | What it establishes |
|---|---|
| `LoyaltyTests` | An English privateer, a French one and a pirate play six years in the same world, on two seeds. They must rob different nations, take work from different people and have different ports closed to them. |
| `NationTests` | A treaty waits through four intercepted couriers and a reload. New royal orders replace older ones still in transit. Ranks, the limit on enemies, the six months to choose, hunters, fines, envoys and pardons. |
| `RenownTests` | Flags, Fear and Word. The chance of surrender on screen matches 300 trials. |
| `MissionTests` | Every offer concerns something that is really there. Each kind of work can be finished, paid for and failed. |
| `LivingWorldTests` | Two worlds run unattended from 1690 to 1722, and a save from year 16 must reproduce the final one exactly. |
| `SaveTests` | A genuine Stage 2 save opens and goes on. Careers in service replay exactly after a reload. |

The computer captains in `LoyaltyTests` finish only some of the work they take. They get distracted by prizes. `MissionTests` checks each kind on its own.

## Saves

Stage 1 and 2 careers open as they are, with your standing kept and no rank. Fear and Word start where a new career's do. The next write uses version 3, which Stage 2 cannot read. Keep a copy if you plan to go back.
