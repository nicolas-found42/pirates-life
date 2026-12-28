# Stage 0 playtest

Play the four prototypes and answer one question about each, in [issue #9](https://github.com/nicolas-found42/pirates-life/issues/9). Allow about an hour. Nothing here has been judged by a person yet: the notes below come from tests and simulations.

Double-click `Play.command` in the repository (or run `tools/godot`) and choose **Stage 0 prototypes**, then **Start the playtest**. It takes you through the four prototypes in order, then asks everything on one page. A controller does all of it. Only written notes need the keyboard.

- **Options** (Menu on other controllers, or Esc) pauses. From there you can go on to the next part, or stop and carry on another day.
- The screen names the buttons on your controller, and shows how much is left to play.
- Your answers are saved as `stage-0-answers-….md` in `~/Library/Application Support/Godot/app_userdata/On the Account/`, ready to paste into #9.

| # | Prototype | Play | Question |
|---|---|---|---|
| 1 | Steering with the wind | 10 minutes, all three ships (**Triangle** or **Tab**) | Is it fun with no enemies around? |
| 2 | From travel to battle | 5 fights in each view (**Circle** or **V** swaps them) | Does it feel natural on one sea, or confusing? |
| 3 | One duel | 10 fights in a row, unknown captain | Is it still interesting the tenth time? |
| 4 | Boarding | All eight situations | Does it feel like a fitting end to a fight? |

Figures from every duel and boarding are saved beside your answers, in `duels.csv` and `boardings.csv`. You can also play any prototype on its own from the menu. Then each fight ends by asking if it was dull, fine or fun.

## What to look for

**1. Steering**

- Can you tell where the wind is, and how to go faster, without reading anything?
- Do the three ships feel different? Is beating upwind a puzzle or a chore?

**2. Travel to battle**

- Which view is better, the easing camera or the fade?
- Do you ever lose track of where you are, or which way you were heading?
- Does breaking off take too long?

**3. The duel**

- Can you guess whether the captain is proud or cautious before the report tells you?
- Did you change your approach, or do the same thing every time?
- On which fight did it start to get dull?
- Does the report match what you felt happened?

**4. Boarding**

- Is it too short, too long or about right?
- Did you ever hold men back, and were you glad?
- Are the odds in words enough, or did you want the figures (**Square** or **I**)?

## Starting values

Sailing and fighting start from the 2004 game. [This comparison](../research/2004-handling-and-battle.md) lists its exact numbers, what is still ours, and how simulated fights came out.

**To tune while you play:** press **Create** or **T** in prototypes 1, 2 and 3.

- Changes take effect at once, even in the middle of a fight.
- Sailing and battle changes are kept between sessions, in `feel.json` beside your answers. Those for prototype 2 last until you leave it.
- **L3** or **Backspace** swaps between your values and the starting ones, so you can compare them. Nothing is lost.
- Numbers of guns and crew are in `game/data/ships.json`, and how captains think is in `temperaments.json`.

| Value | Now | In the design |
|---|---|---|
| Travel speed | 2.5 × battle speed. Battle speeds doubled, so ships cross the map as fast as before | About 5 × |
| A day passes | 2.5 s travelling, 180 s in battle | Same |
| Slowing into battle | 1 s | About 1 s |
| Start a chase, or open fire | Within 380 m, or 240 m | Not set |
| Escape | 800 m for 10 s. The duel uses 400 m | 800 m for 10 s |
| Top speed: sloop, brigantine, merchantman | 100, 85, 85 | 100, 94, 74 |
| Turning under full sail: sloop, brigantine, merchantman | 100, 86, 58 | 100, 84, 56 |
| Loading a sloop's 12 guns with a full crew | 6 s | Not set |
| Range: round, chain, grape | 240 m, 120 m, 80 m | Long, medium, short |

## What to watch for

- **Everything is faster and deadlier than before.** Ships move about twice as fast, and five hull hits sink your sloop.
- **A cautious captain often gets away.** Simulated players caught a third to three fifths of them, depending on the plan. Straight downwind a merchantman is faster than you, so cut the corner early, or slow her with chain.
- **Get within 60 m of a ship that is running and she gives up**, as in 2004.
- **Chain from 80 to 120 m is the best plan against a warship.** It won 99% of simulated fights against the brigantine. That follows from the 2004 rules, so it stays. For a harder fight, turn up **Her chance to hit**.
- **Boarding a fresh crew is a gamble.** It worked about 6 times in 10 against a proud merchantman, and 2 in 10 against the brigantine.
- **Boarding with everyone wins most often, and risks your ship.** Is that a real choice, or do you always send everyone?

For a harder fight, play the duel on its own and press **L1** or **Tab** until you meet the ruthless captain in a brigantine. She isn't part of the ten playtest fights.

## Not checked

- The controller was checked with simulated presses. Godot recognises a DualSense, but nobody has played with one yet.
- There is no sound, and every ship and figure is a placeholder.
