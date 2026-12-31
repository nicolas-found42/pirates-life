# On the Account

An original single-player age-of-sail game set in the Caribbean across several historical starting eras, built with Godot and C#.

- [Behavioral compliance, regression checks and local Git hooks](compliance/README.md)
- [Game audit, implementation decisions and remaining checks](docs/research/game-audit.md)
- [Game design document](docs/design/game-design.md)
- [Interface art direction, sources and field guide](docs/design/ui/README.md)
- [Stage 9 guide to the sea chest, gifts and equipment](docs/playtests/stage-9.md)
- [Stage 8 guide to captains, historical events, fame and retirement](docs/playtests/stage-8.md)
- [Stage 7 guide to treasure, wrecks, legends and hideouts](docs/playtests/stage-7.md)
- [Stage 6 guide to the Good Intent, shore contacts, fugitives and disguises](docs/playtests/stage-6.md)
- [Stage 5 guide to rival captains, forts and taking towns](docs/playtests/stage-5.md)
- [Stage 4 guide to officers, fleet orders and fittings](docs/playtests/stage-4.md)
- [Stage 3 guide to nations, rank, work and flags](docs/playtests/stage-3.md)
- [Stage 2 guide to the Caribbean, trade and news](docs/playtests/stage-2.md)
- [Stage 1 playtest guide](docs/playtests/stage-1.md)
- [Stage 0 playtest guide](docs/playtests/stage-0.md)
- [Work in progress](https://github.com/nicolas-found42/pirates-life/issues)

Choose **New career** to sail from Tortuga or a port of your home nation with a sloop, 40 men and 700 pesos. Trade nine goods at the ports active in your era, take prizes, change flagships and divide the plunder. Serve one of four nations at war, take work from governors, merchants and taverns, or raise the black flag and make a name of your own. At sea, press **M** for the chart, **I** to browse known landmarks and **Enter** to set a course. Press **H** to let the pilot steer and **K** to choose a flag. **Try a ship** lets you sail any of the 27 ships without touching a save. The original experiments are under **Prototypes & development trials**.

Visit a tavern to buy equipment, hire an officer, meet a chart dealer or ask which way the silver convoy sailed. Open **Fleet** in port or press **L** at sea. Give a prize a captain to keep it when you divide the plunder. The officer leaves their post on your flagship and can take the prize into battle or sail independently.

Ask about a rival in the tavern or get close enough to recognise their ship. Press **N** at sea for reports, agreements and the last sighting on the chart. Near a crown harbour press **U** to survey the battery, buy plans or prepare an assault. The survey is safe to open. Firing on the town is a separate decision.

Open **Contacts and leads** in Tortuga to investigate the *Good Intent*, meet the mapmaker or ask about a warrant. At sea, press **J** to consult the ship’s papers. You can leave the story alone or keep sailing after any of its three conclusions.

Choose your captain’s specialty and national ties when you start. Read the **Caribbean chronicle** for warnings and salvage leads. The **Captain’s record** tracks seven sources of fame. Divide your plunder to retire early or keep sailing until your captain’s retirement deadline. The **Retirement roll** on the title screen shows your twelve highest scores and each captain’s occupation ashore.

Choose **Treasure and legends** under **Contacts and leads** to compare a torn chart with the coast. Match a landmark, plot a course and press **Enter** when you reach it. Try matching a rival’s cache with just one fragment, or visit the other sellers to assemble the chart. Your first recovery from a regular or rival chart opens the four sea legends. Under **Hideout**, compare four coves and sail to the one you want to claim. Set aside 600 pesos of your own for the camp.

## Platform and language support

- The standalone release requires **macOS 27.3 or later** on Apple silicon (`arm64`).
- **Additional operating systems or architectures:** Not claimed or published as supported until they pass a clean-install and first-career verification on that target.
- **Language coverage:** English only. The game pins invariant English formatting at startup so dates, numbers, menus and logs stay consistently in English even on non-English host profiles, with no partial or mixed-language UI.
- **Safe display recovery:** If a display setting prevents reaching **Options**, launch with `-- --safe-window` (restores a 1280×720 window at ordinary text size) or `-- --safe-mode` (also enables the low-cost graphics preset).

## Play the standalone release

Unzip the download in Finder and open **On the Account.app**. Choose **New career**, then **Set sail**. The app includes its own runtime. You only need Godot and the .NET SDK to build from source.

## Set up for development (macOS, Apple silicon)

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download).
2. Download **Godot 4.8 – .NET** from the [official site](https://godotengine.org/download/macos/) and move `Godot_mono.app` to `/Applications` or `~/Applications`.
3. Clone this repository and run the game:

   ```sh
   tools/godot
   ```

| Command | What it does |
|---|---|
| `Play.command` | Builds and plays the game. Double-click it in Finder |
| `tools/godot` | The same, from a terminal |
| `tools/godot --editor` | Builds and opens the Godot editor |
| `dotnet test --project tests/OnTheAccount.Tests` | Runs the rule tests, without Godot |
| `tools/capture /tmp/sloop --scene=ships --shots=3` | Saves a silent, windowless Metal capture on macOS |
| `tools/capture --stress` | Measures frame times in the storm with at least 12 other ships in sight |
| `tools/blender/build` | Remakes and checks the [models, paintings and textures](docs/art.md) |
| `tools/audio/build` | Remakes every sound and piece of music. See [docs/audio.md](docs/audio.md) |

**"Failed to load .NET runtime"** means Godot was opened directly and .NET is outside the folders it searches. Double-click `Play.command` or run `tools/godot` instead: both find .NET themselves.

To make Godot work however it's opened, tell macOS where .NET is. You only need to do this once:

```sh
sudo mkdir -p /etc/dotnet && dirname "$(readlink -f "$(which dotnet)")" | sudo tee /etc/dotnet/install_location
```

## Standalone Mac build

Install the matching Godot 4.8 stable .NET export templates on the build Mac. If they are outside Godot’s normal template folder, set `GODOT_MAC_TEMPLATE` to their `macos.zip`. Choose an unused output path.

```sh
tools/mac/package "$HOME/Applications/On the Account.app"
tools/mac/verify "$HOME/Applications/On the Account.app"
```

The arm64 bundle carries its own runtime, rules, illustrations and audio. It is signed locally. The verifier checks the signature and the minimum macOS version in the bundle against the export preset. It starts a new career from the title screen in a muted, disposable profile, saves and quits, then opens a copy with an accented filename in a second process. Opening a `.career` document imports a private copy. You can also launch the executable in the bundle with `-- --open-file="/path/to/Captain.career"`.

At sea, **Tab** chooses a target, **F** pursues and **Space** fires. **V** or the right shoulder changes camera. **I** or right-stick click toggles the figures. Direct career-record shortcuts: **F4** for the captain’s log, **F5** for active treasures, **F8** for Pirate-o-pedia and **F11** for the quest log (**Shift+O**, **Shift+T**, **Shift+P** and **Shift+J** on the compact keyboard). Options includes a command keypad, full/compact control previews, a flag and sail fitting room and a reversible low-cost preset.

## Layout

| Folder | Contents |
|---|---|
| `src/OnTheAccount.Sim` | Game rules in plain C#. The build fails if this references Godot |
| `tests/OnTheAccount.Tests` | Tests of those rules, run against the real data files |
| `game` | Godot project: scenes, input, camera and interface |
| `game/data` | Tuning numbers and content, checked when loaded |
| `game/art` | Ship and town models, textures, shore scenes and portraits |
| `game/audio` | Sound and music, made by the scripts in `tools/audio` |
| `docs` | Design, research and agent instructions |
