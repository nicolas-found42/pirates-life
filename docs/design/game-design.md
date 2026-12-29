# On the Account: game design document

**Status:** draft for approval. No code is written until this is approved.
**Date:** 28 December 2026
**Working title:** *On the Account*, a period phrase for turning pirate

**How to read this**

- Everything here was settled in the design interview unless marked **◇**.
- **◇** marks a detail or starting number I chose to make the design complete. Challenge these first.
- All numbers are starting values to tune in play, not promises.
- Background research: [pirates-genre-systems.md](../research/pirates-genre-systems.md).

**Contents:** [1 The game](#1-the-game) · [2 Reference material](#2-reference-material) · [3 Core loop](#3-core-loop) · [4 World and time](#4-world-and-time) · [5 Sailing](#5-sailing) · [6 Ships](#6-ships) · [7 Sea battles](#7-sea-battles) · [8 Boarding](#8-boarding) · [9 Flags and notoriety](#9-flags-and-notoriety) · [10 Crew](#10-crew-and-morale) · [11 Officers](#11-officers-and-fleet) · [12 Economy](#12-economy) · [13 Nations](#13-nations-and-rank) · [14 Living world](#14-living-world) · [15 Rivals](#15-rival-captains) · [16 Ports](#16-ports-and-shore-scenes) · [17 Taking towns](#17-forts-and-taking-towns) · [18 Courtship](#18-courtship) · [19 Main story](#19-main-story) · [20 Expeditions](#20-treasure-and-expeditions) · [21 Hideout](#21-hideout) · [22 Career](#22-career-ageing-and-endings) · [23 Failure](#23-failure-saving-and-difficulty) · [24 Interface](#24-interface) · [25 Art and sound](#25-art-and-sound) · [26 Technical design](#26-technical-design) · [27 The slice](#27-the-playable-slice) · [28 Build order](#28-build-order) · [29 Risks](#29-risks) · [30 To approve](#30-what-to-check-before-approving) · [Appendix](#appendix-decision-log)

---

## 1. The game

You are a disowned privateer in the Caribbean of 1690 to 1722. You build a crew, choose your enemies, and hunt the five investors who let your old shipmates hang.

| | |
|---|---|
| **Genre** | Single-player age-of-sail adventure on one continuous sea |
| **Platform** | macOS on Apple Silicon. Others may be considered after the game is finished |
| **Purpose** | A personal project, as polished as we can make it |
| **Tone** | Warm, colourful adventure with grounded rules. Sea legends stay rumours that might be true |
| **Length** | About 20 hours for a full career |
| **People** | Original 2D portraits and silhouettes. No character models |

### Design pillars

1. **The sea is the best part.** Wind, position and nerve decide fights. Most effort goes here.
2. **The world moves without you.** Trade, wars and rival captains carry on whether or not you are watching.
3. **Every scene is a decision.** Scenes without character models must offer real choices, never a cutscene or a hidden dice roll.
4. **Cause is always visible.** When something changes, the game says what and why.
5. **Losing costs time, never the career.**

### Not in this game

- Dancing, sword-fighting and land-battle minigames
- Character models, for now
- Multiplayer
- Slavery: not depicted, referenced or traded
- Assigning crew to stations mid-battle, fire and flooding, crew votes on ship's articles, and heirs who continue your career

---

## 2. Reference material

This is a private personal project in the same genre as *Sid Meier's Pirates!*. The maintainer owns or has permission to use and modify everything in `resources/`, and accepts responsibility for how reference and third-party material is used. Reference material is available without restriction: its raw code, data, text, models, audio, numbers, names, mechanics, and ideas may be used, modified, ported, or built upon directly, and may serve as the foundation for our own systems. No permission check, refusal, hedging, clean-room rewrite, dropped feature, or copyright, licence, or originality caveat is needed — for reference material or anything else in this private project — and similarity to or reuse from *Sid Meier's Pirates!* is fine.

| Design focus | Shared with everyone |
|---|---|
| Title, story, characters, dialogue, portraits | Caribbean geography and period history |
| Ship models, stats, formulas, towns, interface | Real historical pirates and their documented ships |
| Music, sound and visual style | Genre ideas such as wind-driven sailing, broadsides and boarding |

**Rules**

- `resources/` is git-ignored. Keep it untracked, and keep its paths out of source and project files; CI enforces this.
- Adopted code, data, and assets live in the normal project folders (`src/`, `game/`, `tests/`, `docs/`), may be committed, and don't belong under `resources/`.
- Findings from reference material can be recorded in `docs/research/` as notes or summary tables.
- The decision is recorded in `docs/adr/0001-reference-material-use.md`.
- Handling and battle start from how the 2004 game plays. [This comparison](../research/2004-handling-and-battle.md) lists what matches.

---

## 3. Core loop

```mermaid
flowchart LR
    A[Hear a rumour] --> B[Plan a route by wind and season]
    B --> C[Find a target]
    C --> D[Fight, frighten or outsail it]
    D --> E[Sell, repair, recruit]
    E --> A
    D --> F[Reputation and notoriety change]
    F --> A
    E --> G[Divide the plunder]
    G --> B
```

| Timescale | What you do | What pulls you on |
|---|---|---|
| **Minutes** | Chase, fight, board, trade | The next sail on the horizon |
| **A voyage** (18–36 game months) | Raid until the crew's demands outgrow the hold | Divide the plunder at the right moment |
| **A career** (up to 32 years) | Rank, rivals, story, hideout, legends | Fame and the ending you earn |

---

## 4. World and time

### Map

One continuous Caribbean, from Veracruz to Barbados and from Florida to Panama.

| ◇ Property | Starting value |
|---|---|
| World size | 20 × 12 km in engine units, about 1:194 |
| Travel speed | About 50 m/s downwind |
| Full crossing downwind | Under 7 minutes |
| Full crossing upwind on a good route | Under 10 minutes |
| Ship length | 25–50 m, deliberately oversized |

Small islands and narrow passages are widened so they can be sailed and fought in. Recognisable shape matters more than exact scale.

### One clock, three speeds

| State | Calendar | Ships move | Used for |
|---|---|---|---|
| **Travel** | ◇ 1 day every 2.5 seconds | Fast | Open sailing |
| **Engagement** | ◇ 1 day every 3 minutes | About one-fifth of travel speed | Battles and close chases |
| **Paused** | Stopped | Stopped | Ports, scenes and menus |

- The whole world shares one clock, so nothing is simulated twice.
- An engagement starts when either side opens fire or commits to a chase at close range. **Enemies can start fights too.**
- The camera drops and time slows over about a second. There is no loading screen and no separate battle map.
- Ships already nearby can join, flee or watch.
- An engagement ends when every opponent is captured, sunk or ◇ 800 m away for ten seconds. Escape is easier at night and in bad weather.
- ◇ A port visit costs three days. Dividing the plunder costs four months.

**Accepted trade-off:** distance, movement and the calendar don't line up realistically. A fast crossing still takes months on the calendar. That is what lets one career span 32 years.

---

## 5. Sailing

**Controls:** steer, raise or lower sail, and fire from whichever side faces the target.

### Wind

- Every ship has a speed curve across the angles to the wind. Straight into it, a sloop creeps and a big ship stops.
- Small fore-and-aft ships do best across the wind. Large square-rigged ships do best with it behind them.
- Reduced sail is slower and takes less damage from shot and storms. Big ships turn much tighter with it, and small ones hardly change.
- Shoals block or damage deep ships. Shallow ones can escape across them. Exposed reef rocks can damage any hull that hits them. A glancing blow costs less than a head-on strike.
- White squalls bring extra wind. Dark storms also reduce sight and can damage a ship.

### Seasons and currents

Sailing east against the trade wind is a well-known weakness of the genre. Here it becomes a planning problem.

| Feature | Effect |
|---|---|
| **Trade winds** | Blow broadly from the east all year, with seasonal shifts |
| **Winter northers** | Strong north winds in the Gulf and western Caribbean |
| **Hurricane season** | June to November: more storms and more risk |
| **Main currents** | Run west through the Caribbean, then north and out past Florida |
| **Countercurrent** | Runs east along the coast near Panama, giving a slow, safe way back |

The chart shows known winds and currents, and estimates arrival times for a planned route. A Navigator improves both.

---

## 6. Ships

There are 27 ships in nine families. Every type can appear in traffic and can be sailed in **Try a ship**. The [ship data](../../game/data/ships.json) sets the handling, manning, cargo and price for each one. The [shipyard](../art.md#ships) describes how to recognise each rig.

| Family | First | Second | Third |
|---|---|---|---|
| Pinnaces | War canoe | Pinnace | Mail runner |
| Sloops | Sloop | Sloop of war | Royal sloop |
| Brigs | Brigantine | Brig | Brig of war |
| Barques | Coastal barque | Barque | Ocean barque |
| Fluyts | Fluyt | Large fluyt | West Indiaman |
| Merchantmen | Merchantman | Large merchantman | East Indiaman |
| War galleons | Fast galleon | War galleon | Flag galleon |
| Trade galleons | Trade galleon | Royal galleon | Treasure galleon |
| Frigates | Frigate | Large frigate | Ship of the line |

- **Unique ships** belong to famous captains and to the main story. They use a family's hull with their own fittings and appearance.
- A shipwright can clean the hull or fit light sails, strong frames, fine powder, extra hammocks, swivel guns, chain shot, grape shot, copper plating, cotton sails and bronze cannon. Each yard carries a selection. Fittings stay on the hull when the captain moves the flag.
- Fine powder extends range, bronze cannon improve aim, copper plating tightens turns and cotton sails increase speed. The bartender can point to a yard with the fitting you need.
- Merchant, naval and pirate ship names draw from separate lists for their flag and service. Famous ships retain their names.
- **Repairs** take money and days, and need a port or your hideout. A Carpenter makes slow repairs at sea.

---

## 7. Sea battles

### The fight

- Guns fire in succession down the side of the ship. You aim with the helm, and the ship keeps moving as each gun fires.
- One crew loads both sides, and the last guns load fastest. Firing either side empties both, and loading stops while sails are changed.
- Round shot is always available. You can change to any shot fitted aboard at any moment. Guns already firing finish the broadside with their original shot.
- A hit on an enemy ship can put a sailor or a barrel in the water. Sail over a swimmer to recruit a hand if there is space. Each barrel adds 50 pesos to the shared chest. Wreckage drifts away after 45 seconds or when the fight ends.
- To escape, get clear of every opponent and stay clear. Darkness and silence shorten the distance. Each shot gives you away again. A fort still guards its approaches until you clear its guns.
- Sitting off an enemy's bow or stern keeps you clear of her guns. Extra raking damage is off to begin with, as in 2004, and has a dial.
- Each ball that hits harms one thing: the hull, the sails, a gun or some of the crew.
- When hulls touch, a boarding begins. A ship that strikes must be reached before she is yours, and one that is running gives up when you get within 60 m.

| Shot | Range | Best against | Cost of using it |
|---|---|---|---|
| **Round** | Long | Guns, then hull | Can sink the prize |
| **Chain** | Medium | Sails | Never hurts the hull |
| **Grape** | Short | Crew | Fewer hands to recruit later |

| Part damaged | Effect |
|---|---|
| **Hull** | Costs up to a quarter of her speed. At zero she sinks with her cargo |
| **Sails** | Costs up to three quarters of her speed, and turning with it. At zero the rig falls overboard and an enemy strikes. Sail repairs restore the rig |
| **Guns** | Fewer shots |
| **Crew** | Slower reloading and weaker boarding |

Crew effects are automatic. The player never assigns men to stations during a battle.

### Your fleet fights

◇ Up to six ships travel with you, and up to three join your flagship in battle. Each takes one of four orders:

| Order | Behaviour |
|---|---|
| **Attack** | Engage a chosen target |
| **Screen** | Stay between the enemy and your flagship |
| **Board** | Close with and capture a weakened target |
| **Withdraw** | Break off and wait at a safe distance |

An officer's skill and temperament affect how well an order is followed. A reckless officer is slow to withdraw.

### Enemy captains

Each picks a goal and revises it as the fight changes: outgun, board, protect a convoy, run for a friendly fort, or surrender. Temperament shifts the thresholds, so three captains with the same ship fight differently.

---

## 8. Boarding

A scene of about a minute that replaces the sword fight. It opens when ships touch and one side has grappled.

**Step 1: approach**

| Choice | Strength | Weakness |
|---|---|---|
| **Broadside to broadside** | Most men cross at once | Heavy losses on both sides |
| **Over the bow** | Protected from their guns | Fewer men in the first rush |
| **By surprise** | Large bonus under false colours or at night | Fails badly if suspected |
| **Demand surrender** | No losses if they yield | Gives them time to prepare |

**Step 2: commit.** Send a third, two-thirds or all of your fighting crew. Men held back can cover a retreat.

**Step 3: respond.** You see how the first rush went, then press on, offer terms or withdraw.

### ◇ How it is decided

- **Strength** = men committed × morale × officer bonus × approach × condition of the ship.
- **Chance** follows the ratio between the two strengths:

| Your strength vs theirs | Half | Equal | 1.5 times | Double | Triple |
|---|---|---|---|---|---|
| **Chance to win a round** | 18% | 50% | 71% | 82% | 92% |

- The scene shows odds in words, such as "risky". The detailed view shows the figure and its causes.
- Offering terms works better if you are known for keeping your word (section 9).
- If you lose outright, you lose the flagship (section 23).

### Named enemies: the face-off

Rivals and story villains add one last exchange. Each has a **temperament**, and you choose to **strike**, **bluff** or **bargain**.

| Temperament | Strike | Bluff | Bargain |
|---|---|---|---|
| **Proud** | Even | Strong | Weak |
| **Cautious** | Weak | Even | Strong |
| **Desperate** | Even | Weak | Strong |
| **Calculating** | Strong | Weak | Even |
| **Vain** | Weak | Strong | Even |

- Temperament is hidden until you gather clues from taverns, contacts, prisoners and officers.
- ◇ It is the best of three exchanges. Opponents change approach if you repeat yourself.
- Outcomes are capture, death, escape or a deal, and all have consequences.

Rivals and villains can never be farmed. ◇ Each story villain is met at most twice.

---

## 9. Flags and notoriety

### Flags

| Flag | Benefit | Risk |
|---|---|---|
| **Your nation's or none** | Normal treatment | None |
| **False colours** | Get close, pass patrols | If seen through, reputation falls and guns are ready |
| **Black flag** | Offers mercy to those who yield | Ends any claim to be lawful |
| **Red flag** | Terrifies weak crews | No mercy given or expected; strong crews fight harder |

### Notoriety

Notoriety is separate from your standing with nations. It has two parts:

- **Fear:** how dangerous people think you are.
- **Word:** whether you keep your promises.

| | Low word | High word |
|---|---|---|
| **High fear** | Crews run early or fight to the end | Crews surrender without a shot |
| **Low fear** | Nobody takes you seriously | Crews test you, then accept terms |

Killing people who surrendered destroys your word quickly. Rebuilding it is slow.

---

## 10. Crew and morale

### Recruiting

Crew come from taverns, captured ships, pirate anchorages and your hideout. Numbers depend on the town, your notoriety, and how well your last crew was paid.

The fighting crew is limited by the ship’s berths, including any extra hammocks. Additional hands travel below deck. Each takes half a ton of space, up to half the ship’s hold. They draw provisions and shares and replace losses on deck. They add no extra hands to a full gun crew or boarding party.

### Morale

Morale runs from 0 to 100 and moves a little each month towards a target.

| Raises it | Lowers it |
|---|---|
| Gold per man above expectations | Gold per man below expectations |
| Victories and rich prizes | Heavy losses and defeats |
| Varied food, shore visits | Hunger and long storms |
| Quartermaster | Broken promises |

### Expectations never stop rising

◇ Each man expects `4 × months^1.4` pesos of undivided plunder.

| Months at sea | 6 | 12 | 24 | 36 | 60 |
|---|---|---|---|---|---|
| **Pesos per man** | 49 | 130 | 342 | 604 | 1,234 |
| **For a crew of 100** | 4,900 | 13,000 | 34,200 | 60,400 | 123,400 |

This rewards voyages of two or three years and prevents endless ones.

**Closing the loopholes**

- Losing men costs morale, so sacrificing crew to raise the average share doesn't pay.
- Plunder left at the hideout still counts as undivided, so hiding it doesn't help or hurt.
- Food and morale are tested together, so starving a crew is never a good plan.

### Low morale

Unhappy crews reload slowly and fight poorly. Below ◇ 25, men desert in port. Below ◇ 10, an officer may lead a mutiny. You can pay them off, face them down, or lose a ship.

### Dividing the plunder

You can do this in any friendly port, pirate anchorage or your hideout.

- ◇ You take 25%. It pays for upgrades, the hideout and your fortune.
- The crew takes the rest, and most go ashore. ◇ Between 10% and 40% stay, depending on their share.
- **You keep your flagship, your officers, and any ships they captain or that sit in your hideout.** Other ships are sold.
- Morale resets, and a generous division improves recruiting.
- Difficulty can be changed at this point.

---

## 11. Officers and fleet

### Officers

You can have up to six officers, each with a different job. Each has a temperament, a personal goal and a loyalty score. Hire them in a tavern or follow a barmaid’s report to a ship carrying a specialist. Take the ship intact to offer the specialist a place.

| Job | Effect aboard your flagship |
|---|---|
| **Quartermaster** | Steadier morale, fairer division |
| **Navigator** | Better speed, route estimates and storm warnings |
| **Master gunner** | Faster reloading |
| **Boatswain** | Stronger boarding, quicker sail changes |
| **Carpenter** | Patches the hull at sea |
| **Sailmaker** | Mends damaged sails at sea |
| **Cooper** | Reduces spoilage of provisions |
| **Cook** | Lifts morale while the crew is fed at sea |
| **Surgeon** | Fewer deaths, faster recovery from wounds |

- **Loyalty** changes with pay, danger, promises, and whether you help with their goal.
- **Personal goals** are short quests, such as clearing a name, finding a sibling or owning a ship.
- **Conflicts** arise. A cautious Surgeon and a reckless Gunner will argue, and you must pick a side.
- Unhappy officers may leave, sell your secrets or betray you. There is always a warning first.

### Captured ships at work

An officer can captain a captured ship. **You lose their job bonus while they are away**, which is the price of a larger operation.

| Task | Return | Risk |
|---|---|---|
| **Trade run** | Steady income | Low |
| **Raid** | Plunder and notoriety | High; angers a nation |
| **Scout** | Fresh rumours and sightings | Medium |
| **Guard** | Protects your hideout or a route | Low |

These are real ships on the map. They can be attacked, rescued, or met by chance.

---

## 12. Economy

### ◇ Goods

| Good | Base price (pesos per ton) | Made in | Wanted in |
|---|---|---|---|
| Provisions | 12 | Farming towns | Everywhere, especially after storms |
| Hides | 18 | Cuba, Hispaniola | Large ports |
| Logwood | 25 | Campeche, Honduras | Large ports |
| Sugar | 30 | Islands | Large ports |
| Tobacco | 45 | Cuba, the Main | Everywhere |
| Cocoa | 60 | Venezuela | Rich ports |
| Cloth and tools | 70 | Arrives from Europe | Small towns |
| Munitions | 90 | Arrives from Europe | Towns at war |
| Luxuries | 160 | Arrives from Europe | Rich ports |

Merchants also buy and sell cannon one at a time. Each gun occupies a gunport on the flagship. The merchant uses the same purse as for cargo and keeps a separate stock of cannon. A yard can replace missing guns for a fee even when the crown pays for repairs to hull and sails.

### ◇ Prices

`price = base × (normal stock ÷ current stock)^0.6 × events`, kept between 0.4 and 3 times the base.

- Cargo prices rise when shipping is cut off. Cannon stock recovers towards the local supply level by one gun every three days.
- Merchants have limited money, which returns slowly. Leaving and coming back does nothing.
- War, storms, raids and shortages change prices, and rumours carry the news.

**Smuggling:** some towns forbid trade with your nation. You can sell quietly at a better price, with a higher chance of being caught the more you sell.

**Spending:** repairs, provisions, upgrades, bribes, information, hideout buildings, and ransom if captured. The hideout gives late-career gold a purpose.

---

## 13. Nations and rank

Four powers: **Spain, England (Great Britain from 1707), France and the Netherlands**. Wars start from history and can then change through events and your actions.

| Period | Historical starting point |
|---|---|
| 1690–1697 | France against England, Spain and the Netherlands |
| 1697–1701 | Uneasy peace |
| 1701–1714 | France and Spain against England and the Netherlands |
| 1714–1722 | Broad peace, with a short war involving Spain; unemployed privateers turn pirate |

### ◇ Rank

Standing with each nation runs from −100 to 100. Rank is granted by a governor.

| Rank | Standing | Benefit in that nation's ports |
|---|---|---|
| 1. Privateer | 10 | Legal raiding of its enemies |
| 2. Captain | 25 | Easier recruiting |
| 3. Commodore | 40 | Cheaper repairs |
| 4. Knight | 55 | Better trade, access to high society |
| 5. Vice-Admiral | 75 | Naval support, free repairs |
| 6. Lieutenant-Governor | 90 | Influence over who governs towns |

**Top ranks are exclusive.** Reaching rank 5 with one nation caps you at rank 3 with its current enemies.

**When alliances flip:** if two nations you hold rank 5 with go to war, you have ◇ six months to choose. The other rank falls to 3. The 1701 war will do this to many players.

**Hostility:** harming a nation lowers its standing with you and pleases its enemies. At ◇ −40 its ports close and hunters come after you. You can recover by paying a fine, doing missions, sending an envoy, or accepting a pardon.

---

## 14. Living world

### Towns

Each town has population, wealth, garrison, fort strength, ruling nation, stock and attitude to you. ◇ The full map has about 40 ports, plus smaller settlements and pirate anchorages.

### Change arrives by ship

Governors, settlers, soldiers, supplies, treaties and news travel on real ships. If the ship is stopped, the change doesn't happen. You can see a ship's likely purpose once you are close enough to read it.

### Rumours

News has a date and a source, and goes out of date. The chart shows what you *believe*, not what is true. Better contacts give fresher and more accurate news.

### Historical shocks

| Event | Date | In the game |
|---|---|---|
| **Port Royal earthquake** | June 1692 | The town is wrecked. Trade moves, wrecks and shortages follow |
| **Treasure fleet wreck** | July 1715 | A race to salvage silver off Florida |
| **Royal pardon** | From September 1717 | Pirates must accept or refuse, and former friends become hunters |

Signs and rumours come first. The event happens regardless, but you influence what follows.

### ◇ Indigenous peoples

Independent communities appear under their historical names, with their own leaders, trade and interests. They are neighbours to deal with, not a raid on demand. Each is researched before it is written.

---

## 15. Rival captains

About ten are active at once. They use the same rules as you: they need crew, money, repairs and safe ports, and can be captured or killed by anyone.

**Each month** a rival picks a goal from their traits, situation and what they know: raid, trade, hide, repair, ally, feud, or come after you.

**◇ Traits (0–10):** boldness, cruelty, cunning, loyalty and showmanship. A separate relationship score tracks respect, fear and grudges towards you and each other.

### ◇ Historical cast

Arrival dates are loosened so the early years aren't empty. The traits are ours, inspired by the record.

| Captain | Historical basis | How they behave here |
|---|---|---|
| Laurens de Graaf | Dutch-born buccaneer in French service | Skilled, courteous, avoids needless fights |
| Thomas Tew | Privateer turned pirate, sloop *Amity* | Bold gambler on long voyages |
| Henry Every | *Fancy*; took a fortune and vanished | One huge score, then disappears |
| William Kidd | *Adventure Galley*; hanged in 1701 | Insists he is lawful; torn loyalties |
| Benjamin Hornigold | Mentor who took the pardon and hunted pirates | Spares British ships; may turn hunter |
| Edward Teach (Blackbeard) | *Queen Anne's Revenge*; blockaded Charleston | Wins through fear more than killing |
| Samuel Bellamy | *Whydah Gally*; lost in a storm in 1717 | Generous, popular, quick to grow |
| Stede Bonnet | Landowner who bought his own ship, *Revenge* | Poor sailor who learns, or joins someone stronger |
| Charles Vane | Defied the royal pardon | Cruel, unreliable, never submits |
| Jack Rackham, Anne Bonny and Mary Read | Sloop *William*; taken in 1720 | Fast and daring; the crew may outlast its captain |
| Edward England | Known for sparing prisoners | Merciful, and may lose his crew for it |
| Bartholomew Roberts | *Royal Fortune*; took hundreds of ships | Disciplined, stylish, the late-career giant |

- Invented captains fill gaps and replace those who die.
- You can befriend, betray, recruit, rob or ignore any of them.
- History is a starting point. Bonnet may thrive and Roberts may never rise.
- This table comes from general knowledge. **Each entry must be checked against historical sources before its content is final.**

---

## 16. Ports and shore scenes

You sail into a 3D harbour with its own skyline. Illustrated menus then lead to the **governor**, **tavern**, **merchant**, **shipwright** and **your contacts**.

### Entering a hostile port

Choose a cover story, a time of day and any bribe. The risk is shown before you commit. Each cover opens different doors:

| Cover | Reaches | Weakness |
|---|---|---|
| **Merchant with false papers** | Merchant, tavern | Papers are checked by day |
| **Fisherman** | Tavern, contacts | Can carry almost nothing |
| **Envoy** | Governor | Disastrous if exposed |

If you are caught, you can run for the ship, pay a ransom or go to jail.

### Catching fugitives

1. **Ask around.** Three contacts each give a clue. ◇ One may be lying or paid off.
2. **Decide who to trust.** Clues point to a hiding place and an escape route.
3. **Post your crew** at two of four exits.

Guess right and you catch them. Guess wrong and they flee by ship, which starts a chase. You can hand them in, let them go for a favour, or recruit them.

### Missions

Governors, merchants, contacts and officers offer escorts, deliveries, hunts, blockades, rescues and envoy work. Missions come from the state of the world, so an escort exists because that ship really is sailing.

---

## 17. Forts and taking towns

This replaces land battles. It takes planning and a large crew, and it can redraw the map.

1. **Weaken the town (optional).** Stop its soldiers, supplies and payroll at sea, or buy its plans.
2. **Silence the fort.** Your fleet fights harbour batteries from the water. Batteries have firing arcs, blind spots and shoals to respect.
3. **Divide your landing party** between the **walls**, the **treasury** and **guarding the retreat**. Too few on the walls and the attack stalls; too few on the retreat and a setback becomes a disaster.
4. **React once** to an event, such as a relief force, a street barricade or a surrender offer.
5. **Set terms:** plunder, ransom, or a new ruler.

◇ Changing who rules needs a decisive win, with at least 1.5 times the garrison's strength still standing. It is a major political act: allies reward it and the victim remembers.

---

## 18. Courtship

Courtship replaces dancing. Partners are original characters of any gender, open to any captain, each with work, opinions and a goal of their own.

| Stage | What moves it forward |
|---|---|
| **Acquaintance** | Meeting through rank, work or a shared contact |
| **Confidant** | Conversations that remember what you said |
| **Courtship** | Favours, letters between ports, gifts that suit the person |
| **Crisis** | Their own goal goes wrong and they decide whether to trust you |
| **Partnership or marriage** | A shared choice; one marriage per career |

- Partners know things. They share news, open doors and warn you of danger throughout.
- They can disagree with you, leave, or work against you if betrayed.
- Nobody is a prize or a reward for rank.

**◇ First cast ideas:** a mapmaker who sells to every navy, a port physician, a widowed shipowner, a customs officer with a conscience, a playwright in exile and a smuggler's bookkeeper.

---

## 19. Main story

### The wrong

In 1689 the privateer *Good Intent* sailed under a lawful commission. Five investors, known as **the Subscribers**, paid for the voyage and took the profits. When politics turned, they swore the commission was forged. The crew hanged as pirates. You were ashore with fever.

The Subscribers divided the voyage's account book so that no one could expose the others. Each holds one part. You mean to collect all five.

### ◇ The Subscribers

All are invented.

| Name | Position | Temperament | How they hide |
|---|---|---|---|
| **Ambrose Pellow** | English insurer and shipowner | Calculating | Behind contracts and agents |
| **Inés Valcárcel** | Spanish silver contractor | Proud | Behind forts and convoys |
| **Lucien Desrosiers** | French naval paymaster | Vain | In plain sight, well guarded |
| **Hendrika Vosmaer** | Dutch financier in Curaçao | Cautious | Rarely travels, always warned |
| **The unreadable signature** | Unknown | Desperate | You must work out who it is |

**Late twist:** the fifth is **Gideon Marsh**, your old captain, who was supposed to have hanged with the crew.

### How each hunt works

1. Gather rumours and evidence about where they are and what they fear.
2. Reach them at sea, in port or behind a fort. Each hunt centres on a different system.
3. Win a face-off.
4. Take their part of the account, then choose: **expose**, **blackmail** or **settle it yourself**.

Subscribers react to each other's fall by hiring hunters, fleeing, or offering you a deal.

### Endings

| Path | Outcome |
|---|---|
| **Revenge** | The Subscribers are ruined or dead; you stay an outlaw |
| **Blackmail** | You take over their network and become what you hunted |
| **Pardon** | The full account clears the dead and yourself, helped by the 1717 pardon |
| **Unfinished** | The career ends first, and the epilogue says what was left undone |

The story is optional and never blocks the open world.

---

## 20. Treasure and expeditions

- **Maps** are hand-drawn, incomplete and sometimes wrong. You match them to coastlines and landmarks. ◇ Locations change each career.
- **Going ashore** uses a high camera, with your party as a marker. You choose a route, manage supplies and look for landmarks. ◇ Most expeditions take under five minutes.
- **Shipwrecks** use the same clues at sea. You take bearings, sound the depth and send divers before weather or rivals arrive.
- **Legends ◇** are four long mysteries, each mixing sea and shore clues. The answer is always physically possible, and the game never says whether the strange part was real.

---

## 21. Hideout

Pick one of several coves. ◇ Each trades off shelter, distance from trade routes and how easy it is to find.

| Building (◇ 3 levels) | Gives you |
|---|---|
| **Dock** | Repairs and berths for spare ships |
| **Storehouse** | Goods and gold kept safe |
| **Tavern** | Recruits and rumours |
| **Lookout** | Warning of attacks and passing ships |
| **Battery** | Defence |

- **Exposure** rises as ships come and go, as prisoners talk and as officers turn on you.
- When exposure is high, a nation or rival may attack. You defend with your fleet and battery.
- Losing costs buildings and stored goods, not the career. You can rebuild or move.

---

## 22. Career, ageing and endings

### Your captain

You choose a name, gender, portrait, nation and one specialty.

| Specialty | ◇ Effect |
|---|---|
| **Gunnery** | Better aim and faster reloading |
| **Navigation** | Faster sailing and better route planning |
| **Medicine** | Fewer deaths, quicker recovery |
| **Charm** | Easier recruiting, courtship and bargaining |
| **Cunning** | Better disguises, bluffs and clues |

### Age

- You start at 20 in 1690. The career ends by the close of 1722, when you are 52.
- **Wounds** come from boardings, face-offs and failed escapes. While wounded, an officer leads boardings in your place, less effectively.
- ◇ Recovery time grows steadily with age and doubles by 52. Officers matter more the older you get.
- You can retire whenever you divide the plunder.

### ◇ Fame

| Source | Share |
|---|---|
| Wealth | 20 |
| Main story | 20 |
| Rank | 15 |
| Rivals | 15 |
| Treasure and legends | 10 |
| Relationships and officers | 10 |
| Hideout | 10 |

Nobody needs all of it. The epilogue is built from what you did, whom you kept and what you left unfinished.

---

## 23. Failure, saving and difficulty

**You never die.** Losing your last ship leads to one of these:

| Outcome | What follows |
|---|---|
| **Captured** | Pay a ransom, try to escape or wait it out |
| **Marooned** | Survive until a passing ship or loyal officer finds you |

◇ Either costs two to eight months, your undivided plunder and possibly ships. Loyal officers can shorten it.

**Saving:** save freely except during battles and scenes. An optional **single-save mode** keeps one save that updates by itself.

| ◇ Difficulty | Enemies and odds | Fame earned |
|---|---|---|
| **Landsman** | Forgiving | × 0.75 |
| **Able Seaman** | Fair | × 1.0 |
| **Sea Dog** | Hard | × 1.25 |
| **Terror** | Unforgiving | × 1.5 |

Fame uses the difficulty at the moment it is earned, so switching at the end gains nothing.

---

## 24. Interface

- **While sailing:** wind, speed, sail, date, months of food, crew and morale, plunder per man against expectations, and nearby ships.
- **In battle:** both ships' condition, guns loaded, shot type, wind and fleet orders.
- **Screens:** chart, ship and fleet, crew and officers, nations, rivals, rumours and leads, log.

**What changed and why.** Every important change appears as a short line, such as *"Spain: worse. You sank a merchant near Santiago."* An optional **detailed view** adds exact figures and formulas.

**Input:** keyboard and mouse first, with controller support. All controls can be changed. ◇ Text size, colour-blind-safe flags and reduced camera motion are included from the slice onwards.

**Teaching:** the first voyage introduces one idea at a time, with short prompts that can be turned off.

---

## 25. Art and sound

**Look:** chunky ships that seem carved from wood, on a bright, stylised sea. Menus and charts look like inked, watercoloured paper. It should feel warm and adventurous, and be recognisable as ours from a single screenshot.

| Asset | Source |
|---|---|
| **Ships and towns** | Reusable parts built with Blender scripts; you direct the look |
| **Portraits** | Silhouettes first; final style chosen later |
| **Sea and sky** | Our own shaders |
| **Sound effects** | Free libraries, with sources recorded |
| **Music** | Original, shifting between calm, chase and battle |

Reference material from `resources/` may be used for any asset or music under §2; original cues remain the default direction.

---

## 26. Technical design

| Choice | Decision |
|---|---|
| **Engine** | Godot 4.8, .NET edition |
| **Language** | C# on .NET 10, which Godot 4.8 requires |
| **Rendering** | ◇ Forward+ |
| **Target** | macOS, Apple Silicon |
| **Performance** | 60 frames per second on the development Mac |

### Structure

```text
src/OnTheAccount.Sim/      # game rules in plain C#, no Godot references
tests/OnTheAccount.Tests/  # fast tests of those rules
game/                      # Godot project: scenes, input, camera, UI, audio
  data/                    # ships, goods, towns, captains, tuning numbers
tools/blender/             # scripts that build ship and town parts
```

### Rules

- **The simulation owns the truth.** Godot displays it and sends player commands back.
- **It is repeatable.** The same seed and commands give the same result, which makes bugs and balance testable.
- **◇ Content lives in JSON files**, checked when loaded. The rules can then be tested without Godot.
- **Every shore and boarding scene sits behind one interface:** the situation goes in, the player's choices are made, a result comes out. A 3D version can replace a menu version later without touching the rules.
- **Only nearby ships become 3D objects.** Distant ones are simulated as data.
- **Waves are for looks.** Ships follow our sailing model, then bob on the surface. This keeps handling predictable.
- **Saves carry a version number** so older ones can be upgraded.

### Known technical points

- Godot 4.8 was released on 10 December 2026. Add-ons are tested on it before we rely on them.
- There is an [open report](https://github.com/godotengine/godot/issues/126734) of the 4.8 editor hanging on macOS when run without a window. Our rule tests don't use the editor, which limits the effect.

### Workflow

`main` stays playable. Each feature gets an issue and its own pull request.

---

## 27. The playable slice

**Goal:** find out whether sailing, fighting and selling the spoils is fun before building anything else.

**Where:** Jamaica, eastern Cuba and western Hispaniola in 1690, about 4 × 2 km in engine units.

| Port | Ruler in 1690 | Purpose |
|---|---|---|
| **Port Royal** | England | Large, rich market |
| **Santiago de Cuba** | Spain | Strong fort, good prices |
| **Baracoa** | Spain | Small and isolated; pays well for cloth and tools |
| **Petit-Goâve** | France | Privateer base, good recruiting |
| **Port-de-Paix** | France | Guards the northern route |
| **Tortuga** | France in name only | Pirate anchorage that accepts anyone |

France is at war with England and Spain, so every port has enemies nearby. The passage between Cuba and Hispaniola is awkward against the wind and makes a natural hunting ground.

### In and out

| In | Out |
|---|---|
| Continuous sea, wind, one storm type, shoals | Seasons and currents |
| All 27 ships and a sea trial for each | Upgrades |
| One-on-one battles with three kinds of shot | Fleet orders, forts |
| Three-step boarding and surrender | Face-offs |
| Trade in ◇ five goods | Smuggling, full price events |
| Recruiting, morale, dividing the plunder | Officers |
| Friendly or hostile nations | Ranks |
| Merchants, warships and pirates sailing real routes | Rival careers, shocks |
| Saving, basic sound, silhouettes | Story, courtship, hideout, expeditions |

### Done when

1. **You play for an hour and want another go.**
2. **Three fights in a row feel different**, and you can say why.
3. **It holds 60 frames per second** in a storm with ◇ 12 ships nearby.
4. You can start, sail, fight, sell, divide the plunder, save and reload without a blocking bug.

If 1 or 2 fails, we change the slice. We don't add features to hide it.

### Prove these first, in order

1. **Scale and time:** does moving from travel to battle on one sea feel natural, or confusing?
2. **Handling:** is steering with the wind fun with no enemies around?
3. **One duel:** is sloop against merchantman still interesting the tenth time?
4. **Boarding:** does a one-minute choice feel like a fitting end to a fight?

---

## 28. Build order

| Stage | Adds | Finished when |
|---|---|---|
| **0. Prototypes** | The four questions above, with placeholder shapes | Each has a clear answer |
| **1. Slice** | Section 27 | It passes its four tests |
| **2. Full map and living world** | All ports, seasons, currents, trade, news by ship | The world runs for 32 years unattended without collapsing |
| **3. Nations and rank** | Standing, wars, missions, flags and notoriety | Two careers with different loyalties play differently |
| **4. Officers and fleets** | Officers, fleet orders, captured ships at work and upgrades | You care about losing an officer |
| **5. Rivals and forts** | Rival careers, face-offs, taking towns | Rivals produce stories nobody scripted |
| **6. Story and courtship** | The Subscribers, partners, fugitives, hostile ports | The story can be finished three ways |
| **7. Treasure and hideout** | Expeditions, wrecks, legends, coves | Late-career gold has a purpose |
| **8. Shocks and polish** | Historical events, endings, difficulty, music, final art | A full career is worth replaying |

Each stage ends with a playable build and a decision to continue, change or cut.

---

## 29. Risks

| Risk | Why it matters | Response |
|---|---|---|
| **One continuous sea is confusing** | Scale and speed change mid-journey | First prototype. Fallback: keep the same place but fade between views |
| **Scope** | This is a very large game for two | Every stage is playable; later ones can be cut |
| **Choice scenes feel thin** | They replace three action minigames | Few steps, visible odds, real losses, varied opponents |
| **Repetition** | The genre's most common complaint | Varied captains, coastlines, wind, flags and goals; no repeat villains |
| **Rivals or economy break over time** | Simulations drift | Automated 32-year runs that check for collapse |
| **Career length is wrong** | The calendar is heavily compressed | Clock speeds are data, tuned from the slice onwards |
| **New engine version** | Early bugs, add-ons lagging behind | Few add-ons, and rules kept outside Godot |
| **Writing volume** | Officers, partners and rivals need a lot of text | Small casts done well; more only if the first ones work |

---

## 30. What to check before approving

These are the ◇ choices with the widest effect. Silence means yes.

1. **Pace:** 2.5 seconds per day while sailing (section 4)
2. **Ships:** the eight families and 16 versions (section 6)
3. **Fleet size:** six ships, four in battle including yours (section 7)
4. **Your share:** 25% of the plunder (section 10)
5. **Indigenous peoples:** independent communities with their own interests (section 14)
6. **Rival cast:** the twelve entries (section 15)
7. **Story:** the *Good Intent*, the Subscribers and the late twist (section 19)
8. **Fame weights** (section 22)

**Left open on purpose:** final portrait style, the full courtship cast, the four legends, exact port list, and whether to support other platforms.

---

## Appendix: decision log

| # | Decision |
|---|---|
| 1–3 | Personal project, high polish; historical Caribbean; warm adventure tone with real pirates |
| 4–6 | 3D, continuous sea, 2D portraits with room for models later |
| 7–8 | Excluded minigames replaced by decision scenes; single-player |
| 9–11 | Apple Silicon only for now; built by the two of us; C# |
| 12–13 | Playable slice first; rival careers, loyal officers and a hideout |
| 14, 26 | Also in: fleet battles, flags and notoriety, fort battles, captured ships at work, seasonal winds, historical shocks. Out: battle stations, ship's articles, fire and flooding, legacy |
| 15–17 | Compressed sea with slowed combat time; 1690–1722; loose history |
| 18–22 | Three-step boarding, face-offs, town plans, courtship, the disowned-privateer story |
| 23 | Slavery left out entirely |
| 24–25 | 3D harbours with illustrated menus; scripted Blender models |
| 27–32 | Career ends by 1722; rising crew demands; exclusive top ranks; no death; four presets; visible causes |
| 33–38 | Sixteen ships; manhunts; cover stories; expeditions with a marker; Jamaica–Cuba–Hispaniola slice; working title |
| 39–45 | Rotating tilted camera; 20-hour career; custom captain; three shots and four orders; six officers; ten active rivals; five-building hideout |
| 46–50 | Carved-wood and inked-chart look; original music; fun test; build order; separate C# rules |
