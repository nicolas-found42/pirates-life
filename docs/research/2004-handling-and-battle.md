# Handling and battle: the 2004 numbers

The prototypes sail and fight by the rules and numbers of *Sid Meier's Pirates!* (2004). They were read out of the maintainer's own copy of the game, so tuning can begin from something familiar. This page lists the numbers, what we do with them, and what is still ours.

Everything here is for the **Adventurer** difficulty, the middle of five. Lower and higher levels change enemy speed, aim and luck.

**How sure this is:** the ship table agrees with the [manual's](https://store.steampowered.com/manual/3920) roster for crew, guns and cargo on all 27 ships. The rest was read from the program's code and has not been timed against the game running.

## Worth knowing if you grew up with it

- **Round shot hits guns twice as often as the hull.** It is the way to disarm a ship as much as to sink her.
- **There is no bonus for raking or for close range.** Crossing her bow only keeps you out of her guns.
- **Straight downwind a merchantman outruns a sloop.** Across the wind the sloop is about 40% faster.
- **Reduced sail gains every ship only about a tenth in turning.** It turns in far less room because it goes slower. A ship starting a turn feels a bigger gain.
- **You get help.** At Adventurer, only 3 in 8 of her balls that reach you do any harm. The rest are spent.
- **A running ship gives up** when you come within about 60 m with no shots in the air.

## Units

| 2004 | Here |
|---|---|
| 1 unit of distance | 0.04 m, from the lengths of the ship models |
| 1 tick | 31 ms, about 32 a second |
| 1 knot in the table below | 1.613 m/s, then × 1.25 for every ship and × 1.5 under full sail |

## Ships

Size sets how much hull and sail she has and how long her sails take to change. Handling sets how slowly she turns and gathers speed. "Tier" is the first, second and third ship of each class.

| Class | Size | Handling, by tier | Crew | Guns | Cargo |
|---|---|---|---|---|---|
| Pinnace | 3 | 2, 2, 2 | 50, 60, 80 | 8, 10, 12 | 20, 25, 30 |
| **Sloop** | 4 | 4, 4, 4 | **75**, 100, 125 | **12**, 16, 20 | **40**, 50, 60 |
| **Brigantine** | 6 | 5, 6, 6 | **125**, 150, 200 | **20**, 24, 32 | **60**, 70, 80 |
| Barque | 5 | 6, 6, 6 | 75, 100, 125 | 12, 16, 16 | 60, 70, 80 |
| Fluyt | 6 | 8, 9, 10 | 50, 75, 100 | 8, 12, 16 | 80, 100, 120 |
| **Merchantman** | 8 | 10, 10, 10 | **125**, 125, 150 | **16**, 20, 20 | **100**, 120, 140 |
| Frigate | 8 | 7, 7, 8 | 200, 250, 300 | 32, 40, 48 | 80, 90, 100 |
| Combat galleon | 8 | 7, 7, 8 | 160, 200, 250 | 24, 32, 40 | 80, 90, 100 |
| Merchant galleon | 8 | 12, 12, 12 | 100, 150, 200 | 20, 32, 40 | 120, 130, 140 |

The three in bold are in the prototypes. All ships need twice their size in men.

### Speed on each heading, in table knots

Degrees off the wind. Below 0 she is driven back and her bow falls away. Between headings the speed is blended, except at the edge of the wind.

| Class | 11° | 34° | 56° | 79° | 101° | 124° | 146° | 169° |
|---|---|---|---|---|---|---|---|---|
| Pinnace | 2 | 4 | 5 | 7 | 8 | 7 | 6 | 4 |
| **Sloop** | −1 | 3 | 4 | 6 | 7 | 7 | 6 | 5 |
| **Brigantine** | −1 | 2 | 4 | 5 | 6 | 6 | 6 | 6 |
| Barque | −1 | 2 | 3 | 4 | 6 | 6 | 5 | 5 |
| Fluyt | −1 | −1 | 2 | 3 | 4 | 5 | 6 | 6 |
| **Merchantman** | −1 | 2 | 3 | 4 | 5 | 6 | 6 | 6 |
| Frigate | −1 | 2 | 3 | 5 | 6 | 7 | 7 | 7 |
| Combat galleon | −1 | 1 | 2 | 4 | 5 | 6 | 6 | 6 |
| Merchant galleon | −1 | −1 | 2 | 3 | 4 | 5 | 6 | 6 |

### Sailing rules

H is handling.

| Rule | 2004 |
|---|---|
| Wind of W, where 12 is ordinary and 4 to 20 is the range | Speed × (1 + (W ÷ 12 − 1) × H ÷ 14) |
| Damage | All sails gone costs 75% of speed. A hull about to sink costs 25% |
| Turning | A turn of 20° a second costs half the speed. 40° would cost all of it |
| Gathering speed | Closes 1/(16 H) of the gap each tick: 2 s for a sloop, 5 s for a merchantman |
| Turning rate at full helm, in degrees a second | 16.1 × (table knots under way + 3) ÷ (H + 1). Reduced sail adds half, less any sail damage |
| Steady turn, full then reduced sail | Sloop 25 and 28. Brigantine 22 and 24. Merchantman 15 and 16 |
| Pointed at the wind | Bow falls away at 10° a second. Putting the helm over turns her 3 × faster |
| Changing sail with a full crew | Setting: sloop 1.6 s, merchantman 2 s. Reducing: a quarter of that. Nobody loads meanwhile |

## Guns

| | Round | Chain | Grape |
|---|---|---|---|
| Range | 240 m | 120 m | 80 m |
| Speed of the ball | 52 m/s | 39 m/s | 39 m/s |
| Out of 5 hits, how many harm: nothing | 0 | 1 | 1 |
| sails | 1 | 3 | 1 |
| crew | 1 | 1 | 3 |
| guns | 2 | 0 | 0 |
| hull | 1 | 0 | 0 |

| Rule | 2004 |
|---|---|
| Loading | 6 s with 4 men to a gun, for any number of guns. Fewer men take longer |
| Guns ready part way | Total × (share of the time)². Halfway through, a quarter are ready |
| Broadside | Half of what is ready |
| Aiming | Only within 10° of straight out. The error is then up to 5° |
| Not aimed | Up to 25° ÷ (morale × (1.5 − hull damage)) either way |
| How often she aims | Merchants 3 balls in 10, warships 5 in 10 |
| Hull damage from a hit | 1 + up to 150 ÷ size, out of 100. About 5 hull hits sink a sloop, 8 a brigantine and 10 a merchantman |
| Sail damage from a hit | 1 + up to 100 ÷ size, out of 100. Half that under reduced sail |
| Men lost to a hit | 1 to 3, and 1 more for every 16 aboard |

## Her captain

She compares sails, men × morale, and guns she has the men to fire. "Worse" is below two thirds of yours for sails and guns, and below half for men. "Better" is the same the other way round.

| Her sails | Her men | Guns worse | Guns even | Guns better |
|---|---|---|---|---|
| Worse | Worse | **Strikes** | Fights | Fights |
| Worse | Even or better | Boards | Fights | Fights |
| Even | Worse | Runs | Fights | Fights |
| Even | Even | Boards | Fights | Fights |
| Even | Better | Boards | Boards | Fights |
| Better | Worse | Runs | Fights | Fights |
| Better | Even | Boards | Boards | Fights |
| Better | Better | Boards | Boards | Boards |

Her choice of shot follows from that:

| She means to | Shot |
|---|---|
| Fight | Round or chain by lot. An undamaged ship gets chain 55% of the time. The worse your sails are than your hull, the more chain, and the other way round |
| Board | Grape |
| Run | Chain |

- Chain becomes grape once your sails are gone. Anything that would fall short becomes round.
- You start with chain and grape. An ordinary merchant has neither, and a warship has an even chance of each. Without grape she uses chain, and without chain she uses round.

She also strikes when her last sail goes. Your crew has a morale of 4, a merchant's 1 and a warship's 3. Ordinary merchants carry a third to two thirds of the crew they have room for, and half to all of it when their home port is on its guard.

If you touch a crew that counts for less than a fifth of yours, men × morale, she may give up without a fight. At a tenth she does so half the time.

## What is ours

- **How captains steer.** The table above is theirs, but the steering that carries it out is ours.
- **Proud and cautious.** The brigantine's ruthless captain uses the table as it is. A proud one thinks her guns worse only below half of yours, and a cautious one unless she has nearly a third more. The guns she waits for and the distance she keeps are also ours.
- **Boarding.** Our choices replace the sword fight. Morale carries over: a merchant crew fights at 5/8 of its numbers, against 7/8 for a warship and all of yours.
- **Travel pace, gusts and islands**, which only matter outside a battle.
- **The wind** stays between 0.7 and 1.3 of ordinary, where 2004 goes from 0.33 to 1.67.

## Not copied yet

- Escape gets easier the longer nobody fires, and at night. Ours is a fixed 400 m, where the 2004 chase starts
- The other four difficulty levels, a second enemy ship and all ship upgrades
- Guns firing one after another. Ours go together
- A dismasted ship answering her helm more slowly, and enemies loading 2% more slowly
- Men and cargo to pick out of the water
- The other 24 ships

## How the balance came out

Simulated players fought each opponent 200 times in a sloop, giving up after 5 minutes. They steer steadily but don't read a fight as you would.

| Plan | Proud merchantman | Cautious merchantman | Ruthless brigantine |
|---|---|---|---|
| Round shot from close by | 97%, prize 70 | 60%, prize 56 | 45%, prize 14 |
| Round shot from her bow or stern | 85%, prize 68 | 54%, prize 52 | 38%, prize 19 |
| Chain only, then collect her | 95%, prize 81 | 34%, prize 32 | 99%, prize 84 |
| Chain, grape, board | 83%, prize 77 | 35%, prize 34 | 76%, prize 67 |
| Board at once | 65%, prize 65 | 60%, prize 60 | 19%, prize 19 |

"Prize" is the average share of her worth you keep, counting lost fights as nothing.

- **Adventurer is forgiving.** Most plans take a proud merchantman, because so few of her balls count.
- **The cautious merchantman is the hard one**, because she runs and often gets away.
- **Chain alone beats anyone who stands and fights, and we keep it that way.** The 2004 rules make it strong: sails wear out fast, and her last sail going ends the fight. The one part that is ours is the distance she keeps. The ruthless captain likes 90 m, within reach of chain. If she kept 130 m, chain alone would win 27%.
