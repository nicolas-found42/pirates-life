# Nations, work and notoriety: the 2004 rules

The December 2026 audit read how *Sid Meier's Pirates!* (2004) handles standing, wars, ranks, errands, pursuit and surrender. This page lists what it found and what Stage 3 does with it. Numbers in brackets are lines of the local `decomp/all.c`. Addresses use image base `0x400000`. Difficulty (D) runs from 0 to 4.

**How sure this is:** the rules were read from the program. None was timed against the game running. The figures marked *simulated* come from running a decompiled rule many times on its own.

## Worth knowing if you grew up with it

- **There is no choice of flag, no false colours and no reputation for mercy.** Fame is only a score. No battle or chase code reads it. Our flags, Fear and Word are new.
- **Nobody starts a battle with you.** Hunters close in and fire on the sailing map. Only your own attack opens a fight.
- **Turning down an escort changes nothing.** The ship sails anyway, and you still gain or lose standing.
- **Ranks from two nations at war never clash.** Our limit on the top ranks is new.
- **Nobody ever collects the price on your head.** It is a rumour, the price of a letter and the size of a bribe.

## Standing

| Rule | 2004 | Here |
|---|---|---|
| Scale | One hidden whole number a nation, from 0. A Duke needs 48 | −100 to 100, shown, with the last reason |
| Offending a nation (`0x404ff0`) | Loses the amount, and the same again while it still likes you. Its enemies gain, its treaty partners lose | The same shape |
| Capturing a ship [253354] | Counts only near a town | Counts at once |
| Fading | Never. Dividing the plunder halves ill will | Fades slowly towards 0, but in service never below half of what your rank needed |
| Trouble at one town (`0x85bf7e`) | +100 for each capture near it. Fades by about a sixth a month | Heat for each port, fading at the same rate. It can shut one harbour before the nation turns |

## Wars

The original starts one treaty and four attempts at a war, then changes a random pair with a 25% chance each month [7442]. *Simulated*: about one war begins and one ends each year, and nations are almost never at peace. The era you choose has no effect that we found.

We start from history and let a ship carry each change across. The idea of ships that carry politics is the original's: ultimatums, peace offers, new governors, settlers and pardons all sail, and can be stopped [169937].

## Ranks

| Rank | Points | Perk |
|---|---|---|
| 1 Letter of Marque | – | – |
| 2 Captain | 3 | Easier recruiting |
| 3 Major | 6 | Half-price repairs |
| 4 Colonel | 11 | Merchants have half as much money again |
| 5 Admiral | 16 | Half-price upgrades |
| 6 Baron | 23 | Recruiting again |
| 7 Count | 30 | Free repairs |
| 8 Marquis | 39 | Merchants' money again |
| 9 Duke | 48 | Free upgrades |

- Any governor grants them, in person, one a visit [1172]. Ours also come in person and one step at a time, but you can be given all you have earned at once.
- Rank *r* needs standing plus the town's own opinion of (r + 1)² ÷ 2 + r.
- A letter costs 0, 250, 500 or 1,000 gold when 0, 1, 2 or 3 rivals already rank you. We use the same prices.
- Points beyond a promotion become land, at 50 acres each. We have no land yet.

## Work

| Giver | Work |
|---|---|
| Governor | Escort a peace offer or an ultimatum |
| Governor's daughter | Catch a criminal, for 1,000 to 5,000 gold |
| Settlement | Bring a new governor, or sugar plants |
| Mission | Escort settlers, or a priest who carries your pardon |
| Haven or native village | Escort a raid |

- Hunters wait at the destination, ⌊D ÷ 2⌋ + 1 of them. They are made from nothing. Ours are real ships of a real enemy, sent to the same place.
- The escorted ship steers at you, and leaves after five days without progress. Ours sails her own route and waits for you.
- Success is +1 standing, or +2 for some. Losing her costs −1, even when you had no part in it. There is no time limit.
- Nothing there matches our blockade, rescue, freight or supply work.

## Who comes after you

A town sends a hunter when you are within ((heat ÷ 50) − standing) × (D + 2) ÷ 4 of it, one at a time [253384]. She gives up at twice that distance, or when your own hull is badly hurt. We use the same idea with ships that exist: at most three from a nation, chosen to match you and sent to where you were last seen.

## When ships give up

A ship weighs sails, crew and guns, each as worse, even or better, and looks up a plan (`0x478730`). She strikes at once only when all three are worse. A ship that runs also strikes when you are within about 60 m with no shot in the air. On contact she yields with chance 1 − k ÷ (your crew × morale ÷ hers), where k is 4 to 6. Pirates never yield.

We keep all of that and add one roll when you first come within hailing range:

> chance = quarter × (1 − 5 ÷ (dread × flag × odds))

*Dread* comes from Fear. *Quarter* comes from your flag and your Word. We tried raising only the menace, and ships ran more and surrendered no more often. In 400 trials a setting, a sloop with a full name for both took 66% of weak merchants without a shot under the black flag, against 6% before Stage 3. With high Fear and low Word it was 23%, and half of them ran.

False colours build suspicion each second, by distance, whether your bows are on her, and what she is. Coming up from the side works on about two merchants in three and two warships in five. These were measured with the numbers proposed during the audit. The shipped values are in `game/data/career.json`.
