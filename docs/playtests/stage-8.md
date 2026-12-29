# Stage 8 playtest

[Design §§10, 14, 22–25 and 28](../design/game-design.md) ask whether the choices made over a whole career are worth revisiting. Keep two saves. Try sailing a trader who takes the pardon and a raider who refuses it. At the end, compare the people, decisions and missed chances in the two accounts.

## Sign on

Choose **New career**. Pick a name or use **Another name**, then choose gender, one of three portraits, a national tie, specialty, difficulty and saving mode. The six portraits are original. Every captain starts at age 20 in Tortuga in March 1690. The selected crown gives +5 standing without a rank or commission. The flag you fly remains your decision.

| Specialty | What to try |
|---|---|
| Gunnery | Lead a moving target at the edge of the aiming window and time the next broadside. |
| Navigation | Compare passage estimates and sail the same route in the same wind. |
| Medicine | Inspect the hands saved after a boarding and the captain's recovery time. A surgeon can help too. |
| Charm | Check recruitment, the price of a gift and the merchant's buy price. Immediate resale still costs money. |
| Cunning | Try passing a watch, bluffing in a face-off and following a clue inland. |

Open **Captain’s record** near the bottom of the port list, or use **J → Ships** at sea. Landsman, Able Seaman, Sea Dog and Terror award ×0.75, ×1, ×1.25 and ×1.5. Enemy aim, reloading, boarding strength and several encounter odds change too. Difficulty is locked while a fight or choice scene is unresolved.

## Follow the news

Open **Caribbean chronicle** in port or in the ship’s papers. A witness in a relevant tavern can point you to the latest local story for 30 days. Earlier reports remain readable. The date belongs to the report, even if you first hear about it later.

| Warning | Event and playable consequence |
|---|---|
| 4 June 1692 | On 7 June the Port Royal earthquake damages stores, population and defences. Trading captains favour other harbours while the town recovers. Within 180 days, land ten tons of free provisions once for 400 pesos and standing. Look for the sunken quay in Portland Bight. |
| 24 July 1715 | An available Spanish escort can leave Havana. On 31 July the fleet wrecks off Florida. The game places displaced silver at Cay Sal Bank. Open the report, plot the wreck, take bearings, cast the lead and dive. Rival crews reduce 12,000 pesos by 1,000 every 30 days. Both historical wreck sites close to new dives after 360 days. |
| 6 August 1717 | The royal pardon arrives on 5 September. Read the terms and confirm or refuse at the next safe opportunity. Acceptance calls off English hunters and carries a promise. Refusal can turn a former ally against you. The last day to accept is 5 September 1718. |

The [reference notes](../research/2004-career-and-endings.md) distinguish the historical sources, the inspected PC game and our scenarios.

## Settle the account

**Divide the plunder** previews the captain's quarter. Choose **Retire from the sea** and confirm to take it today. Choosing an ordinary division instead refits the ship for 120 days. Afterward, continue, change difficulty or retire without a second payout. Test both in port and at a hideout.

Progress earns only its increase, at the difficulty in force at the time. Spending money or losing a pact cannot erase earlier points. Try banking 9,000 pesos above the starting purse on Sea Dog. The 7.5 wealth points should remain 7.5 after switching to Terror.

| Source | Base points | Full credit |
|---|---:|---|
| Wealth | 20 | Personal fortune 30,000 pesos over the starting purse |
| Main story | 20 | Five pages and a conclusion to the account |
| Rank | 15 | Highest rank with one crown |
| Rivals | 15 | Resolve encounters with five different historical captains |
| Treasure and legends | 10 | Finish the regular charts and all four legends |
| Relationships and officers | 10 | Strongest partnership and three fulfilled officer quests |
| Hideout | 10 | Found a camp and build all five facilities to level three |

At the close of 31 December 1722 the calendar stops at age 52. Finish an active encounter first. The captain takes a final quarter of the company's gold, including money in the hideout. Ashore, saleable prizes and cargo count as well. A captain ending at sea gets no proceeds from unsold goods or ships.

Read the ending, turn the page, inspect **View final fame breakdown** and return to the title. The coda plays once per visit. Reopening a finished career allows reading the account without replacing a playable backup.

## Reproduce the checks

From the repository root, use a fresh directory for the completed careers.

```sh
dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/audio/build coda_epilogue
tools/capture --stress --ships=20
saves=$(mktemp -d)
dotnet run -c Release --project tools/benchmark-careers -- endings 18 18 "$saves"
tools/capture /tmp/retirement --scene=career --saves="$saves" --open=15 \
  --keys=pad.A@4.55,pad.DpadDown@5.55,pad.A@6.1 --shots=3.9,5.3,6.95
```

The [benchmark](../../tools/benchmark-careers/README.md) alternates raiders and traders. Its endings mode checks the date, age, automatic ending and identical serialization on reload. Seeds 1–18 produced nine refusals and nine acceptances. Seven captains earned *A Fortune Made at Sea* and eleven earned *A Quiet Retirement*. These bots skip optional story and treasure routes. They check mechanical variety and completion. Whether players want another voyage needs human playtesting.

Targeted checks live in `CaptainEffectsTests`, `CareerBoundaryTests`, `HistoryTests` and `CareerLegacyTests`. The migration fixture was saved at Pilot’s Cut in Stage 7. Version 8 reads earlier saves and gives those captains Able Seaman with no new specialty. Existing markets survive migration. Earlier progress receives base fame once. A save already beyond 1722 keeps its original date in the epilogue. Keep an independent copy before upgrading because earlier builds cannot read version 8.
