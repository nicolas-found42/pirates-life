# Stage 8 playtest

[Design §§10, 14, 22–25 and 28](../design/game-design.md) ask whether the choices made over a whole career are worth revisiting. Keep two saves. Try sailing a trader who takes the pardon and a raider who refuses it. At the end, compare the people, decisions and missed chances in the two accounts.

## Sign on

Choose **New career**. Pick a name or use **Another name**, then choose gender, one of three portraits, a national tie, specialty, difficulty and saving mode. The six portraits are original. Every captain starts at age 20 in March 1690. Choose **Departure** to start at Tortuga or at the largest home harbour with a shipyard. England offers Barbados, France offers Martinique, Spain offers Havana and the Netherlands offers Curaçao. The first [rival chart seller](stage-7.md#hunt-a-rivals-buried-fortune) moves with you. The selected crown gives +5 standing without a rank or commission. The flag you fly remains your decision.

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

In odd years from 1691, look for a Spanish escort and up to two merchants. They gather in a Spanish port, call at Havana and head into the Florida Channel. Ask at a nearby tavern or watch the ships at sea. Open **Silver convoy report** and plot the reported destination. Sail away and check again. The report keeps its original date and course until another witness updates it.

| Warning | Event and playable consequence |
|---|---|
| 4 June 1692 | On 7 June the Port Royal earthquake damages stores, population and defences. Trading captains favour other harbours while the town recovers. Within 180 days, land ten tons of free provisions once for 400 pesos and standing. Look for the sunken quay in Portland Bight. |
| 24 July 1715 | This year the ships gather at Havana early. Each departing transport can take 6,000 of the fleet’s 12,000 pesos. On 31 July the hurricane scatters the fleet. At Cay Sal Bank, look for silver from ships lost in the storm and the unsimulated part of the fleet. Silver already taken, safely delivered or still aboard a visible ship stays out of the wreck. Open the report, plot the wreck, take bearings, cast the lead and dive. Other crews remove a twelfth of the opening amount every 30 days. Both historical wreck sites close to new dives after 360 days. |
| 6 August 1717 | The royal pardon arrives on 5 September. Read the terms and confirm or refuse at the next safe opportunity. Acceptance calls off English hunters and carries a promise. Refusal can turn a former ally against you. The last day to accept is 5 September 1718. |

The [reference notes](../research/2004-career-and-endings.md) distinguish the historical sources, the inspected PC game and our scenarios.

## Settle the account

**Divide the plunder** previews the captain's quarter. Choose **Retire from the sea** and confirm to take it today. Choosing an ordinary division instead refits the ship for 120 days. Afterward, continue, change difficulty or retire without a second payout. Test both in port and at a hideout. When the crew has done especially well or poorly, try its suggestion to move one difficulty step. The new multiplier applies to future fame.

Progress earns only its increase, at the difficulty in force at the time. Spending money or losing a pact cannot erase earlier points. Try banking 9,000 pesos above the starting purse on Sea Dog. The 7.5 wealth points should remain 7.5 after switching to Terror.

| Source | Base points | Full credit |
|---|---:|---|
| Wealth | 20 | Personal fortune 30,000 pesos over the starting purse |
| Main story | 20 | Five pages and a conclusion to the account |
| Rank | 15 | Highest rank with one crown |
| Rivals | 15 | Resolve encounters with five different historical captains |
| Treasure and legends | 10 | Recover 26 finds across regular charts, rival caches and legend chapters |
| Relationships and officers | 10 | Strongest partnership and three fulfilled officer quests |
| Hideout | 10 | Found a camp and build all five facilities to level three |

At the close of 31 December 1722 the calendar stops at age 52. Finish an active encounter first. The captain takes a final quarter of the company's gold, including money in the hideout. Ashore, saleable prizes and cargo count as well. A captain ending at sea gets no proceeds from unsold goods or ships.

Read the ending, turn the page, inspect **View final fame breakdown** and return to the title. Each captain takes up an occupation based on fame, the strongest source of that fame and the outcome of the account. The coda plays once per visit. Reopening a finished career allows reading the account without replacing a playable backup.

Open **Retirement roll** from the title screen. Select a captain and compare the seven contributions to the final score. Open that completed save again. It should still have one entry. The twelve highest scores appear even if the original saves have since been removed. Back up the `retirement-roll` directory along with your saves to keep those records.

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

The [benchmark](../../tools/benchmark-careers/README.md) alternates raiders and traders. Its endings mode checks the date, age, automatic ending and identical serialization on reload. Seeds 1–18 produced nine refusals and nine acceptances. Six captains earned *A Fortune Made at Sea* and twelve earned *A Quiet Retirement*. These bots skip optional story and treasure routes. They check mechanical variety and completion. Whether players want another voyage needs human playtesting.

Targeted checks live in `CaptainEffectsTests`, `CareerBoundaryTests`, `HistoryTests`, `ConvoyTests`, `RivalCacheTests`, `CareerLegacyTests` and `CareerRollTests`. The migration fixture was saved at Pilot’s Cut in Stage 7. Version 8 reads earlier saves and gives those captains Able Seaman with no new specialty. Existing markets survive migration. Earlier progress receives base fame once. A save already beyond 1722 keeps its original date in the epilogue. Keep an independent copy before upgrading because earlier builds cannot read version 8.
