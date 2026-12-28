# Stage 0 playtest

Play the four prototypes and answer one question about each, in [issue #9](https://github.com/nicolas-found42/pirates-life/issues/9). Allow about an hour. Nothing here has been judged by a person yet: the notes below come from tests and simulations.

Double-click `Play.command` in the repository (or run `tools/godot`) and choose **Start the playtest**. It takes you through the four prototypes in order, then asks everything on one page. A controller does all of it. Only written notes need the keyboard.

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

These are the numbers the prototypes use now. **Create** or **T** opens sliders for prototypes 1 and 2. The rest are in `game/data`.

| Value | Now | In the design |
|---|---|---|
| Travel speed | 5 × battle speed | About 5 × |
| A day passes | 2.5 s travelling, 180 s in battle | Same |
| Slowing into battle | 1 s | About 1 s |
| Start a chase, or open fire | Within 380 m, or 320 m | Not set |
| Escape | 800 m for 10 s. The duel uses 450 m | 800 m for 10 s |
| Top speed: sloop, brigantine, merchantman | 100, 94, 84 | 100, 94, 74 |
| Turning: sloop, brigantine, merchantman | 100, 60, 30 | 100, 84, 56 |
| Reload with a full crew | 9 s round and chain, 8 s grape | Not set |
| Range: round, chain, grape | 330 m, 230 m, 130 m | Long, medium, short |
| Close-range and raking bonus | × 1.6 and × 1.8 | "Far more" |

Two values differ from the design on purpose. With the design's turning figures the ships felt too alike in tests, so the gap is wider. With its speed figures nobody could outrun a sloop, so the merchantman is faster.

## What the simulations suggest

- **Standing off with round shot is a strong, safe way to win duels.** It won 99% of fights against the proud captain and 79% against the cautious one. If it feels too easy, long-range damage should drop.
- **Chain then grape is never the best plan.** It won 67% and 61%.
- **Breaking off a fight is slow at battle pace.** With good sailing it usually takes 52 s from a merchantman and 68 s from a brigantine.
- **Boarding with everyone wins most often, and risks your ship.** In "A tired crew" it won 70% of the time, against about a quarter for plans that kept the ship safe. Is that a real choice, or do you always send everyone?

The simulated players steer well and never panic, so expect your own results to be worse.

## Not checked

- The controller was checked with simulated presses. Godot recognises a DualSense, but nobody has played with one yet.
- There is no sound, and every ship and figure is a placeholder.
