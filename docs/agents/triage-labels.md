# Labels

## Triage states

The skills speak in terms of five canonical triage roles. This table maps those roles to the actual label strings used in this repo's issue tracker.

| Label in mattpocock/skills | Label in our tracker | Meaning                                  |
| -------------------------- | -------------------- | ---------------------------------------- |
| `needs-triage`             | `needs-triage`       | Maintainer needs to evaluate this issue  |
| `needs-info`               | `needs-info`         | Waiting on reporter for more information |
| `ready-for-agent`          | `ready-for-agent`    | Fully specified, ready for an AFK agent  |
| `ready-for-human`          | `ready-for-human`    | Requires human implementation            |
| `wontfix`                  | `wontfix`            | Will not be actioned                     |

When a skill mentions a role (e.g. "apply the AFK-ready triage label"), use the corresponding label string from this table.

Every triaged issue carries exactly one state label from this table and exactly one category label: `bug` or `enhancement`.

## Topic labels

Topic labels say which part of the project an issue touches. They are optional, an issue can have several, and they never replace the state or category label.

### Game development

| Label       | Use for                                                    |
| ----------- | ---------------------------------------------------------- |
| `sailing`   | Ship handling, wind, navigation and the sea map            |
| `combat`    | Naval battles, boarding and other fights                   |
| `economy`   | Trade, plunder, prices and upgrades                        |
| `crew`      | Recruiting, morale, pay, officers and mutiny               |
| `world-sim` | Towns, factions, diplomacy and NPC ships                   |
| `quests`    | Missions, story, characters, rivals and treasure hunts     |
| `balance`   | Tuning numbers, difficulty, pacing and progression         |
| `art-audio` | Models, textures, animation, effects, music and sound      |
| `game-ui`   | HUD, menus, maps, input and controls                       |

### General development

| Label         | Use for                                             |
| ------------- | --------------------------------------------------- |
| `refactor`    | Code structure changes that keep behaviour the same |
| `performance` | Frame rate, load times and memory use               |
| `testing`     | Automated tests and test coverage                   |
| `tooling`     | Build, CI, editor tools and developer workflow      |
| `release`     | Packaging, versioning and published builds          |
| `research`    | Investigations and reference work before building   |

## Secondary labels

Secondary labels narrow a topic label down. Each one is named `topic:detail`.

- Always apply a secondary label together with its topic label, so filtering by the topic still finds the issue: `combat` and `combat:boarding`.
- They are optional. If none fits, use the topic label alone.
- An issue can have several, including from different topics.

A fully labelled issue could carry `enhancement`, `ready-for-agent`, `combat` and `combat:boarding`.

### Game development details

| Topic       | Secondary label       | Use for                                            |
| ----------- | --------------------- | -------------------------------------------------- |
| `sailing`   | `sailing:wind`        | Wind, points of sail and weather                   |
| `sailing`   | `sailing:handling`    | Ship speed, turning and feel at the helm           |
| `sailing`   | `sailing:map`         | Sea map, coasts, hazards and travel                |
| `combat`    | `combat:gunnery`      | Cannons, ammunition, aiming and damage             |
| `combat`    | `combat:boarding`     | Boarding, surrender and capturing ships            |
| `combat`    | `combat:enemy-ai`     | How enemy captains fight, chase and flee           |
| `economy`   | `economy:trade`       | Goods, prices and town markets                     |
| `economy`   | `economy:plunder`     | Loot, prizes and dividing the plunder              |
| `economy`   | `economy:upgrades`    | Ship upgrades, repairs and sales                   |
| `crew`      | `crew:recruiting`     | Finding, hiring and losing crew                    |
| `crew`      | `crew:morale`         | Morale, pay, food and mutiny                       |
| `crew`      | `crew:officers`       | Specialists and the bonuses they give              |
| `world-sim` | `world-sim:towns`     | Town growth, wealth, garrisons and services        |
| `world-sim` | `world-sim:factions`  | Nations, wars, reputation and ranks                |
| `world-sim` | `world-sim:npc-ships` | Traffic, routes and what ships carry between towns |
| `quests`    | `quests:missions`     | Governor missions, escorts and bounties            |
| `quests`    | `quests:treasure`     | Treasure maps, lost cities and hidden places       |
| `quests`    | `quests:characters`   | Rivals, villains, contacts and dialogue            |
| `balance`   | `balance:difficulty`  | Difficulty levels and how hard fights are          |
| `balance`   | `balance:pacing`      | Session length, downtime and voyage rhythm         |
| `balance`   | `balance:progression` | Career, fame, ageing and unlocks                   |
| `art-audio` | `art-audio:models`    | Ships, towns, characters, textures and animation   |
| `art-audio` | `art-audio:effects`   | Ocean, weather, smoke, shaders and lighting        |
| `art-audio` | `art-audio:sound`     | Music, ambience and sound effects                  |
| `game-ui`   | `game-ui:hud`         | On-screen information while sailing and fighting   |
| `game-ui`   | `game-ui:menus`       | Port screens, logs, settings and other menus       |
| `game-ui`   | `game-ui:controls`    | Input, key bindings, controllers and camera        |

### General development details

| Topic         | Secondary label          | Use for                                            |
| ------------- | ------------------------ | -------------------------------------------------- |
| `refactor`    | `refactor:architecture`  | Module boundaries, interfaces and data flow        |
| `refactor`    | `refactor:cleanup`       | Dead code, naming and small simplifications        |
| `performance` | `performance:frame-rate` | CPU and GPU time per frame                         |
| `performance` | `performance:loading`    | Load times and memory use                          |
| `testing`     | `testing:unit`           | Tests of one rule or system on its own             |
| `testing`     | `testing:integration`    | Tests of several systems or whole scenes together  |
| `tooling`     | `tooling:build`          | Build scripts and CI                               |
| `tooling`     | `tooling:editor`         | Engine editor tools and developer workflow         |
| `release`     | `release:packaging`      | Exports, installers and store builds               |
| `release`     | `release:versioning`     | Version numbers, changelogs and save compatibility |
| `research`    | `research:design`        | Game design and genre reference                    |
| `research`    | `research:technical`     | Engine, library and feasibility studies            |
