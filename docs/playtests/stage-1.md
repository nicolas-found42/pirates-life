# Stage 1 playtest

Start with **New career**. Pick a captain’s name, leave saving on **whenever you like** for the first run and choose **Begin**. You start at Tortuga on 1 March 1690 aboard the sloop Good Intent.

## A first voyage

1. At the merchant, compare prices and check how much room you have. Leave space for prizes and provisions. The tavern offers recruits and news.
2. Pick **Chart**, choose a destination and **Make sail**. Follow the gold mark on the dial. The green shape shows how fast you can go on each heading. The mark guides you around land. You still have the helm.
3. Pick a passing ship and check her flag, guns and crew. Attacking her can close her nation’s ports to you. A go-between at Tortuga can arrange a settlement.
4. Approach or fire to start an engagement. Turn a side towards her. Round shot hits guns and hull, chain tears sails, grape thins the crew. Both sides share a gun crew. Take in sail to turn tight or ride out a storm.
5. Touch hulls to board. Consider the odds and how many men you can spare. A prize needs crew and cargo space. You can leave cargo behind, sell a prize at a shipyard or move your flag to her.
6. Sail between the buoys and put in. Sell the goods, repair damage and check the log. Compare the crew’s expected share with what each man would get. **Divide the plunder** pays everyone off and advances the calendar by four months.
7. Save, leave and continue. Check the date, ship, crew, purse, hold and position. After a defeat, check what you lost and how long it takes to sail again.

## Default controls

| Action | Keyboard | PlayStation | Xbox |
|---|---|---|---|
| Steer | A / D or left / right | Left stick | Left stick |
| Set or reef sail | W / S or up / down | D-pad up / down | D-pad up / down |
| Turn camera, zoom | Q / E, Z / X | Right stick | Right stick |
| Pick a ship | Tab | D-pad right | D-pad right |
| Commit to a chase | F | Square | X |
| Fire | Space | R2 | RT |
| Round, chain, grape in battle | 1, 2, 3 | Square, Triangle, Circle | X, Y, B |
| Put into port | Enter | L1 | LB |
| Chart | M | Create | View |
| Ship’s papers and log | J | D-pad left | D-pad left |
| Figures, pause | I, P | R3, L3 | Right stick press, left stick press |
| Menu | Esc | Options | Menu |
| Change tab or sea trial ship | [ / ] | L1 / R1 | LB / RB |

Use the arrows and Enter, the D-pad and confirm, or the mouse in port. Esc or the controller’s back button closes a sheet. **Options** includes remapping, text size, flag patterns, camera motion, guidance and three volume controls.

The game saves on arrival and periodically at sea. Ordinary careers also have dated manual saves. **One save** updates the same slot. A previous copy is kept for recovery. Finish any fight, boarding scene or prize decision before saving. On macOS the saves are in `~/Library/Application Support/Godot/app_userdata/On the Account/saves/`.

## What to record

Play for an hour on at least two occasions. For [#25](https://github.com/nicolas-found42/pirates-life/issues/25), record the route, the result of three consecutive fights and what changed your approach in each. Note any confusing controls, unreadable warnings, long waits or failure to resume. Would you start another voyage? Decide whether to continue to Stage 2, revise this slice or cut something. The automated voyages and frame test cannot answer those questions.

## Repeatable checks

On macOS, `tools/capture` uses Godot’s embedded Metal layer, dummy audio and a temporary save folder. It opens no host window. The last shot determines when recording ends. The optional movie uses 30 frames per second. Set `CAPTURE_SIZE=2880x1800` for a larger image.

```sh
tools/capture /tmp/ship --scene=ships --ship=ship_of_the_line --movie --keys=E@1-4 --shots=1,3,5
tools/capture /tmp/fight --scene=career --at=0,0,90 --ships=7 --near=190 --hour=0.77 --storm=50 --keys=F@3.5,C@4.4,Space@5.2 --shots=5.6 --options='{"textSize":1.5,"figures":true}'
tools/capture --stress
dotnet test --project tests/OnTheAccount.Tests
```

The stress scene allows three seconds to settle and times the next 15 seconds at 1440 × 900. It fails if the 99th percentile reaches 16.67 ms, fewer than 12 other ships stay in sight, the storm drops below 80% strength or no renderer is active.

The [map builder](../../tools/map/build.py) uses Natural Earth 1:10m land and minor islands, version 5.1.2, in the public domain. It scales the coastline by 194, smooths it, widens Tortuga and narrows Gonâve. Harbours, banks and passages are placed for play. Run `uv run tools/map/build.py` to rebuild the chart. The route tests sail all 30 ordered pairs of ports with every ship.
