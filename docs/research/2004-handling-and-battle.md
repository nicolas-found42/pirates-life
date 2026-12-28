# Handling and battle: 2004, ours before, ours now

The prototypes now start from how *Sid Meier's Pirates!* (2004) sails and fights, so tuning can begin from something familiar. This page lists what was copied, what is a guess and what is still missing.

Sources: the [2004 manual](https://store.steampowered.com/manual/3920), [Sashanan's strategy guide](https://gamefaqs.gamespot.com/pc/915017-sid-meiers-pirates/faqs/34143), the [fan wiki on naval combat](https://sidmeierspirates.fandom.com/wiki/Naval_Combat), and the reference text inside the maintainer's own copy, which agrees with them.

## How they differ

| | 2004 | Ours before | Ours now |
|---|---|---|---|
| **Loading** | Gun by gun. One crew serves both sides, so firing either side empties all | Each side loaded separately in 9 s | As 2004 |
| **Broadside** | Half of what is loaded. You may fire early; enemies wait for a full load | A full side or nothing | As 2004 |
| **Changing shot** | At once, even when loaded | At the next load | As 2004 |
| **Aiming** | Guns fire nearly straight out, so you aim with the helm | Guns aimed themselves within a 38° arc | As 2004 |
| **Ranges** | Chain ½ and grape ¼ of round shot | 330, 230 and 130 m | 320, 160 and 80 m |
| **Damage** | Each ball harms one thing: hull, sails, a gun or crew | Every ball harmed several | As 2004 |
| **Close range** | No known bonus | × 1.6 | None |
| **Raking** | Does more | × 1.8 | × 1.5 |
| **Reduced sail** | Big ships turn much tighter and sloops hardly change. Sails take less damage | Every ship turned 1.4 × faster | As 2004 |
| **Changing sail** | Takes time, and loading stops | Instant | 2.5 s, and loading stops |
| **No sails left** | Dead in the water, and usually strikes | Kept 40% of speed and patched sails | Creeps at 12%. An enemy strikes |
| **Hull damage** | Sources disagree on whether it slows a ship | Slowed below 30% | No effect until she sinks. There is a slider |
| **Hulls touch** | Boarding | Ships slid apart | Boarding, using our boarding scene. A crew outnumbered 3 to 1 gives up |
| **She strikes** | You sail up and take her | Yours at once, at any distance | As 2004 |
| **Upwind** | A sloop makes slow way. A merchantman stalls | Nobody moved | As 2004 |
| **Merchantman's speed** | Slow | 84% of a sloop's | 68% |
| **Best plan** | Chain, then grape, then board | Made deliberately weaker than others | As 2004 |

## What is a guess

The 2004 game doesn't publish its exact speeds, turning rates, loading times or damage. They sit in a program file that is encrypted, and it was left alone. These values are ours, chosen until simulated fights behaved like the descriptions:

- every speed, turning rate and wind curve
- 0.5 s to load a gun, 6.5° of spread and 10° of aiming help
- hits needed to sink or dismast each ship, and men lost to a grape hit
- how each captain weighs up a fight

## Not copied yet

- Men and cargo to pick out of the water
- A second enemy ship, ship upgrades, crew morale in battle and difficulty levels
- Switching shot halfway through a broadside
- The small gains and losses of speed when turning through the wind
- Sword fights, which our boarding choices replace on purpose

## How the balance came out

Simulated players fought each opponent 60 times in a sloop. They steer well and never panic, so expect to do worse.

| Plan | Proud merchantman | Cautious merchantman | Ruthless brigantine |
|---|---|---|---|
| Chain, grape, board | 96%, prize 87 | 98%, prize 88 | 25%, prize 22 |
| Chain only, then collect her | 100%, prize 85 | 100%, prize 85 | 98%, prize 84 |
| Round shot from a distance | 100%, prize 34 | 96%, prize 56 | 95%, prize 10 |
| Board at once | 70%, prize 70 | 75%, prize 75 | 0% |

"Prize" is the average share of her worth you keep, counting lost fights as nothing.

**Chain shot alone is probably too strong.** It beats even the brigantine, because she strikes as soon as her last sail goes. If it feels that way in play, raise **Her hits to dismast** first.
