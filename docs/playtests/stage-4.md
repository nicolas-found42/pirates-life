# Stage 4 playtest

Start a new career at Tortuga. Sign Mary Blake at the Turned Turtle for 90 pesos. Open **Fleet** in port or press **L** at sea. On a controller, press **D-pad left** and choose **Fleet**. In a battle with captained prizes, the same direction opens orders directly. Turn pages with **[** and **]** or the shoulder buttons.

## Who stays aboard

| Officer | Tavern location | What the flagship gains |
|---|---|---|
| Mary Blake, quartermaster | Tortuga | Steadier morale and more for the goods and prizes sold at division |
| Inés Vidal, navigator | Santiago de Cuba | Faster passages, finer route estimates and early storm warnings |
| Antoine Rivet, master gunner | Petit-Goâve | Faster reloads |
| Theo Brandt, boatswain | Port-de-Paix | Faster sail changes and stronger boardings |
| Elena Ferrón, carpenter | Baracoa | Hull repairs at sea, up to 90% |
| Ruth Bell, surgeon | Port Royal | Fewer deaths and faster recovery from wounds |

[Stage 10](stage-10.md) separates hull and sail repairs and adds three choices for the same six places. Look for Anne Holt, cooper, in Tortuga, Jeanne Lacroix, cook, in Port-de-Paix and Marie Quill, sailmaker, in Petit-Goâve.

On **Officers**, promise to help Mary. Ask about the missing shares in Port Royal. Return to Tortuga and pay the widows. Check Mary's skill and loyalty. At the next port, check whether a shipmate has brought word of work. Keeping or breaking a contract matters to the officers aboard.

Watch for a quarrel between cautious and reckless officers. Read both sides before choosing. Heavy losses, hunger, broken promises and poor pay can provoke a warning. The warning tells you what will happen and when. You can pay a private bonus, improve a division or finish a promise in time. A warned officer may lead a mutiny and make off with an uncommanded prize. A loyal shipmate can shorten captivity or bring help when you are marooned.

## Give up a specialist to gain a captain

1. Keep a captured ship. In port open **Fleet**, choose **Ships** and manage the prize. Transfer hands and give Mary command. You can have six ships including the flagship and any on independent voyages.
2. Look at the causes of morale and Mary's post. Her bonus leaves the flagship even while her ship follows. Call her back in port to restore it.
3. With Mary in command again, inspect **Divide the plunder**. The officers and ships they captain stay. Other prizes are sold. Your share remains a quarter.
4. Take a captained prize into a fight. Up to three allies can fight beside you. **Attack** names a target. **Screen** puts a ship between you and the enemy. **Board** weakens a ship and closes to take it. **Withdraw** sends the captain clear. Try withdrawing a reckless captain while under fire.
5. At the shipwright, compare the clean hull, light sails, strong frames, fine powder, extra hammocks and swivel guns. Each yard offers a selection and suggests other ports for the rest. Pay from your own fortune. Move your flag and check that each hull kept its fittings.

## Send a ship out on her own

Select **Ships at work** in port, choose a captained prize, then a task and a destination. Check the chart as she sails. Her hold and hands are unavailable to your flagship. Her crew still has shares in the plunder.

| Job | What to look for |
|---|---|
| Trade | Freight leaves the origin. The receiving merchant pays for what the port can afford. Collect your fee when you meet again. |
| Raid | An actual merchant can be taken. Check Fear and the victim nation's standing. A patrol can damage your ship. |
| Scout | Reunite to collect a dated port report and any sightings. Compare them with your orders and chart. |
| Guard | Follow the route out and back. The guard can break up an ambush within reach. |

To recall a ship, get within 80 metres out of battle. Meet her on her homeward passage or at the indicated port. She must land any remaining freight first. If she is disabled, look for her on the chart and get alongside with spare hands before 60 days have passed. Losing the ship costs you her captain too.

## Check the decision

Save with a named officer and a prize. Play once with the officer aboard, then again with that officer in command. Record which bonus you missed, whether you changed course to reach a ship in distress and why. Would you risk the flagship to get that officer back? The answer is the player check for [Stage 4](../design/game-design.md#28-build-order).

The simulation tests exercise all six goals, warnings and betrayal, order selection and contact, missions, crew accounting, division, upgrades, aid, losses and save continuity. Run them from the repository root.

```sh
dotnet build game/OnTheAccount.csproj
dotnet test --project tests/OnTheAccount.Tests
tools/capture --stress --ships=20
```

Saves from Stages 1 to 3 open with no officers or fittings. A new write uses version 4. Keep a separate copy of older careers if you plan to return to an earlier build.
