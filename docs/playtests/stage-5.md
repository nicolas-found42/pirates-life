# Stage 5 playtest

The [Stage 5 milestone](../design/game-design.md#28-build-order) asks whether rival captains produce stories nobody scripted. Follow one captain through a few voyages. Write down where you heard each report, when it was true and which choice it changed. Start another career and compare what happened to that person.

## Meet a rival

1. Start at Tortuga. Ask the tavern for news of a captain. Visit the harbour pilots for a second source. An officer aboard or a prisoner with a connection to the captain can also help. One clue suggests a tactic. Two independent sources identify the temperament.
2. Open **Rivals** in the ship's papers, or press **N** at sea. Select a name and follow its dated report to the chart. Look for the diamond. The ship can move on before you get there. A close sighting updates the report. A new rumour can add news of an alliance, quarrel, prize, refit or loss.
3. Approach a captain in the same harbour or within speaking distance at sea. Offer friendship for 180 pesos. In port, invite an eligible ally to sail alongside for 60 days. Try attacking another pirate while they are with you. Break the agreement and check your Word and the captain's response. Some captains will refuse a deal.
4. Bring a named enemy to surrender or win a boarding. **Strike**, **Bluff** and **Bargain** use the [five temperaments](../design/game-design.md#named-enemies-the-face-off). Win two exchanges. Your opponent adapts if you repeat a move. A missed strike risks a wound. Try taking a prisoner, killing the captain or making terms. Escape and a deal leave the other ship with its cargo.

The [cast notes](../research/rival-captains.md) distinguish the historical sources for twelve entries from the choices made for this game. Ten captains start on existing pirate ships. Eight fictional captains fill the early years. A vacancy can bring in an arriving historical captain or a new fictional one. Each captain pays for crew and repairs and chooses a goal every 30 days. A pursuit needs a lead on the player.

## Take a town

1. Sail near a crown harbour. Press **U** or **B** on a controller outside combat. Inspect the anchorage, shoals, battery arc and crew you can spare from sailing. The attack confirmation starts on **Back**. Find plans with a nearby pilot, or intercept reinforcements, relief stores and payroll. A missing shipment matters when it was due. Successful deliveries and time restore readiness.
2. Start the bombardment. Put the battery on your broadside and use round shot. Check the range, whether land screens your ship and whether you are in a blind spot. The guns also fire on exposed allies. Break off and save. Returning should preserve the damage to the works. The battery cannot be boarded or kept as a prize.
3. Once the battery falls silent, sail between the buoys. Reopen the survey and send a landing party. You need at least 18 hands beyond the crews needed to sail home. Assign the walls, then the treasury. Everyone else guards the retreat. Review the split before committing. Answer the relief column, barricade or surrender offer. Try withdrawing with a strong guard and a weak one.
4. **Plunder** takes money and stores. **Ransom** leaves the goods alone. **Change the ruler** requires survivors equal to at least 1½ times the original garrison and a willing crown at war with the old ruler. Each crown keeps one harbour to receive orders and pay outstanding rewards. Check the governor, flags, standing, old blockade and new port of payment after saving and reloading.

## Reproduce the checks

Run from the root of the checkout. The capture commands use an embedded Metal surface and dummy audio on macOS.

```sh
dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/capture /tmp/harbour --scene=career --seed=7 --call=baracoa --sail=1 --hour=0.45 --keys=U@3.6 --shots=3,4.6
tools/capture /tmp/flank --scene=career --seed=3 --at=-295,659,166 --hour=.29 --rich=1 --keys=U@2.5,Enter@3.5,Enter@4.6,Up@5.4,Enter@6.3,X@6.9-7.75,Space@8.2 --shots=4,5.9,7.9,9.9
tools/capture --stress --ships=20
```

[RivalTests](../../tests/OnTheAccount.Tests/RivalTests.cs) and [LivingWorldTests](../../tests/OnTheAccount.Tests/LivingWorldTests.cs) run 32 calendar years. Each repeats the second half from a saved career and compares the complete save. [RivalHuntTests](../../tests/OnTheAccount.Tests/RivalHuntTests.cs) supplies the player encounters missing from an unattended world. [BatteryTests](../../tests/OnTheAccount.Tests/BatteryTests.cs) covers the 47 crown approaches. [AssaultTests](../../tests/OnTheAccount.Tests/AssaultTests.cs) and [ConquestTests](../../tests/OnTheAccount.Tests/ConquestTests.cs) cover the landing and its consequences.

On the Stage 5 runs, Henry Every took command of the *Fancy* in January 1692 in both careers. In seed 11, the *Speedwell* took him off Havana on 2 April that year. In seed 29, he took a prize off Campeche in June. He sold its cargo for 1,291 pesos in the Florida Keys, spent 804 pesos on repairs and made an agreement with Laurens de Graaf in November. The crews and events came from the traffic simulation. The tests leave those outcomes free to change as the game evolves.

Save version 5 reads versions 1–4. Keep a copy before opening an older career if you plan to go back. Stage 4 cannot read a version 5 save. The automated runs establish repeatability. Try the game on a physical controller and record whether the clues, blind spots and consequences are clear in play.
