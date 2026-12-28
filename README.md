# On the Account

An original single-player age-of-sail game set in the Caribbean of 1690 to 1722, built with Godot and C#.

- [Game design document](docs/design/game-design.md)
- [Stage 0 playtest guide](docs/playtests/stage-0.md)
- [Work in progress](https://github.com/nicolas-found42/pirates-life/issues)

## Set up (macOS, Apple Silicon)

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
| `tools/audio/build` | Remakes every sound and piece of music. See [docs/audio.md](docs/audio.md) |

**"Failed to load .NET runtime"** means Godot was opened directly and .NET is outside the folders it searches. Double-click `Play.command` or run `tools/godot` instead: both find .NET themselves.

To make Godot work however it's opened, tell macOS where .NET is. You only need to do this once:

```sh
sudo mkdir -p /etc/dotnet && dirname "$(readlink -f "$(which dotnet)")" | sudo tee /etc/dotnet/install_location
```

## Layout

| Folder | Contents |
|---|---|
| `src/OnTheAccount.Sim` | Game rules in plain C#. The build fails if this references Godot |
| `tests/OnTheAccount.Tests` | Tests of those rules, run against the real data files |
| `game` | Godot project: scenes, input, camera and interface |
| `game/data` | Tuning numbers and content, checked when loaded |
| `game/audio` | Sound and music, made by the scripts in `tools/audio` |
| `docs` | Design, research and agent instructions |
