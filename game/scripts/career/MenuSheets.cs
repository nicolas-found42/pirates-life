using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class PauseSheet(CareerStage stage) : CareerSheet(stage)
{
    internal void ReadShortcuts() => Stage.OpenRecordShortcut();

    protected override string Title => "On the Account";
    protected override string Subtitle => $"Captain {Career.State.Captain}, {Career.Date:d MMMM yyyy}. {(Career.State.SingleSave ? "This career keeps one save, which updates by itself." : "Saved in port, before you attack and after battle.")}";
    protected override (float Left, float Right) Place => (0.32f, 0.68f);
    protected override bool Compact => true;

    protected override void Fill()
    {
        Choice("Go on", Back);
        var closed = Career.CanSave ? null : "Not in the middle of a fight or a scene.";
        if (!Career.State.SingleSave)
        {
            Choice("Save", () =>
            {
                var name = Session.DatedName(Career);
                var wrong = Session.Save(Career, name);
                Say(wrong is null ? Reply.Yes($"Saved as {name}.") : Reply.No(wrong), "stamp");
            }, closed);
            Choice("Open a save", () => Pile.Open(new SavesSheet()));
        }

        Choice("Chart", () => Pile.Open(new ChartSheet(Stage)));
        Choice("Treasure and legends", () => Pile.Open(new TreasureSheet(Stage)));
        Choice("Captain’s record", () => Pile.Open(new LegacySheet(Stage)));
        Choice("Rival captains", () => Pile.Open(new RivalsSheet(Stage, Stage.TargetRival)));
        Choice("Ship’s log", () => Pile.Open(PapersSheet.Logbook(Stage)));
        Choice("Quest log", () => Pile.Open(new QuestLogSheet(Stage)));
        Choice("Ship's papers", () => Pile.Open(new PapersSheet(Stage)));
        Choice("Fleet", () => Pile.Open(new FleetSheet(Stage)));
        Choice("Pirate-o-pedia", () => Pile.Open(new EncyclopediaSheet(career: Career)));
        Choice("Options", () => Pile.Open(new OptionsSheet(Career.Player.Kind)));
        Choice(Career.CanSave ? "Save and leave" : "Leave\nYou will go on from the last save", () =>
        {
            if (Stage.Quit() is { } problem) Say(Reply.No(problem));
        });
        Foot.Say("[logbook] log   [treasure] treasure   [encyclopedia] encyclopedia   [quest_log] quests   Esc  go on", "{B}  go on");
    }
}

public partial class SavesSheet : Sheet
{
    private string? doubted, damaged;

    protected override string Title => "Saved careers";
    protected override string Subtitle => "Autosaves record your port calls, before-battle checkpoints and post-battle progress; manual and quick-saves keep separate slots. Earlier backups remain recoverable if a latest record cannot open.";
    protected override (float Left, float Right) Place => (0.25f, 0.75f);

    private static string HarbourLabel(string key) =>
        Session.Rules.Chart.Map.Harbours.TryGetValue(key, out var harbour) ? harbour.Name : key;

    protected override void Fill()
    {
        var all = Session.Saves.All;
        if (all.Count == 0) Write("There are none yet.", 18, Ui.Faded);
        if (damaged is { } broken)
            Choice($"Recover the earlier {broken}\n{Session.Saves.DescribeProgress(broken, Session.Rules.Data.Start.Year, previous: true, HarbourLabel)}", () => Open(broken, previous: true));
        foreach (var save in all)
        {
            var row = Row();
            var button = row.Button($"{save.Name}\n{Session.Saves.DescribeProgress(save.Name, Session.Rules.Data.Start.Year, previous: false, HarbourLabel)} · {save.Written:HH:mm}", () => Open(save.Name, previous: false), 19);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            row.Button(doubted == save.Name ? "Press again" : "Delete", () =>
            {
                if (doubted == save.Name) Session.Saves.Delete(save.Name);
                doubted = doubted == save.Name ? null : save.Name;
                Refresh();
            }, 17);
        }

        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void Open(string name, bool previous)
    {
        try
        {
            var career = Session.Open(name, previous);
            Prototypes.Show(GetTree(), new CareerStage(career));
        }
        catch (DataFileException e)
        {
            damaged = !previous && Session.Saves.All.Any(s => s.Name == name && s.HasPrevious) ? name : null;
            GD.PushWarning(e.Message);
            Say(Reply.No($"{name} could not be opened. {Session.DocumentProblem(e)} {(damaged is null ? "Nothing else was touched." : "An earlier backup of this slot is ready to recover above.")}"));
        }
    }
}

public partial class PrototypesSheet : Sheet
{
    private bool sure;

    protected override string Title => "Stage 0 prototypes";
    protected override string Subtitle => "Standalone sailing, gunnery and boarding rehearsals — never creates or alters a career save. Tuning slider adjustments carry over only if you save them.";
    protected override (float Left, float Right) Place => (0.28f, 0.72f);

    protected override void Fill()
    {
        var parts = Playtest.Guide.Parts;
        if (Playtest.Log is not { } log) Choice("Start the playtest\nAll four in order, then one page of questions. About an hour", () => Playtest.Start(GetTree()));
        else
        {
            Choice(log.Finished ? "Change my answers\nThe playtest is finished and saved"
                : log.Part >= parts.Length ? "Continue the playtest\nNext: the questions"
                : $"Continue the playtest\nNext: part {log.Part + 1} of {parts.Length}, {parts[log.Part].Title.ToLowerInvariant()}", () => Playtest.Continue(GetTree()));
            Choice(sure ? "Press again to start over\nThis drops the saved progress" : "Start the playtest over", () =>
            {
                if (sure) Playtest.Start(GetTree());
                sure = true;
                if (IsInsideTree()) Refresh();
            });
        }

        Rule();
        foreach (var part in parts)
        {
            var prototype = Prototypes.All[part.Key];
            Choice($"{part.Title}\n{prototype.Keys} · Controller: {prototype.Pad}",
                () => Prototypes.Show(GetTree(), prototype.Make()));
        }
        var blade = Prototypes.All["blade"];
        Choice($"Blade counter & deck prototype\n{blade.Keys}",
            () => Prototypes.Show(GetTree(), blade.Make()));
        Rule();
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

public partial class OptionsSheet(string hull = "sloop") : Sheet
{
    protected override string Title => "Options";
    protected override (float Left, float Right) Place => (0.24f, 0.76f);

    private static readonly (int Width, int Height, string Label)[] Resolutions =
    [
        (0, 0, "Native / automatic"),
        (1280, 720, "1280 × 720"),
        (1440, 900, "1440 × 900"),
        (1920, 1080, "1920 × 1080"),
        (2560, 1440, "2560 × 1440"),
        (3024, 1964, "3024 × 1964"),
    ];

    protected override void Fill()
    {
        var now = Options.Now;
        Section("Audio");
        Level("Master volume", now.MasterVolume, v => Options.Change(o => o.MasterVolume = v));
        Set($"Mute all sound: {(now.Muted ? "muted" : "audible")}", "Silences music, effects and sea ambience together", o => o.Muted = !o.Muted);
        Level("Music", now.Music, v => Options.Change(o => o.Music = v));
        Level("Guns and other effects", now.Effects, v => Options.Change(o => o.Effects = v));
        Level("Sea, wind and rain", now.Surroundings, v => Options.Change(o => o.Surroundings = v));
        Write(now.Muted || now.MasterVolume <= 0
            ? "All sound is silenced (your Music, Effects and Surroundings levels stay saved; all warnings and outcomes remain in text)."
            : "Master volume and Mute govern Music, Effects and Surroundings together. Muting keeps all alerts and outcomes in text.",
            16, now.Muted || now.MasterVolume <= 0 ? Ui.Red : Ui.Faded);

        Section("Display & graphics");
        BrightnessRow(now.Brightness);
        string[] tiers = ["low", "medium", "high"];
        Set($"Water detail: {tiers[Math.Clamp(now.WaterDetail, 0, 2)]}", "Sea surface mesh · 96, 200 or 400 divisions. Shore and reflections keep their own detail.", o => o.WaterDetail = (o.WaterDetail + 1) % 3);
        Set($"Object detail: {tiers[Math.Clamp(now.ObjectDetail, 0, 2)]}", "Full rigs out to about 240, 380 or 480 m. High also animates falling masts.", o => o.ObjectDetail = (o.ObjectDetail + 1) % 3);
        Set($"Shadows: {(now.Shadows ? "on" : "off")}", "Dynamic sun shadows on ships and harbours", o => o.Shadows = !o.Shadows);
        Set($"Low-cost preset: {(now.SlowMachine ? "on" : "off")}", "Overrides water and distant rigs, disables shadows. Switch off to restore your own choices.", o => o.SlowMachine = !o.SlowMachine);
        if (now.SlowMachine) Write("Your saved levels above take effect when the preset is off.", 17, Ui.Faded);
        Write("Brightness affects the horizon, ships and sky. Paper, menus and ink keep their original contrast.", 17, Ui.Faded);
        Set($"Window: {(now.FullScreen ? "full screen" : "in a window")}", "", o => o.FullScreen = !o.FullScreen);
        var resIndex = Math.Max(0, Array.FindIndex(Resolutions, r => r.Width == now.ResolutionWidth && r.Height == now.ResolutionHeight));
        var resolution = resIndex == 0 && (now.ResolutionWidth != 0 || now.ResolutionHeight != 0)
            ? WindowSizing.IsExplicit(now.ResolutionWidth, now.ResolutionHeight)
                ? $"{now.ResolutionWidth} × {now.ResolutionHeight}"
                : "automatic · saved size unavailable"
            : Resolutions[resIndex].Label;
        var resolutionHint = now.FullScreen ? "Saved for when you return to a window." : "Refits to the usable area when you move the window to another display.";
        Set($"Window size: {resolution}", resolutionHint, o =>
        {
            var next = Resolutions[(resIndex + 1) % Resolutions.Length];
            (o.ResolutionWidth, o.ResolutionHeight) = (next.Width, next.Height);
        });

        Choice("Restore a safe window", () =>
        {
            Options.Change(o => (o.FullScreen, o.ResolutionWidth, o.ResolutionHeight, o.SlowMachine) = (false, 1280, 720, false));
            Refresh();
        });
        Section("Interface & customization");
        double[] sizes = [1, 1.15, 1.3, 1.5];
        var size = Math.Max(0, Array.FindIndex(sizes, s => Math.Abs(s - now.TextSize) < 0.01));
        string[] words = ["ordinary", "large", "larger", "largest"];
        Set($"Text size: {words[size]}", "", o => o.TextSize = sizes[(size + 1) % sizes.Length]);
        Set($"On-screen command keypad: {(now.CommandKeypad ? "shown" : "hidden")}", "Clickable steering, sail, cannon, camera and chart buttons under sail", o => o.CommandKeypad = !o.CommandKeypad);
        Set($"Flags: {(now.ClearFlags ? "easy to tell apart" : "ordinary")}", "Colours that everyone can tell apart, and bolder patterns", o => o.ClearFlags = !o.ClearFlags);
        Set($"Camera: {(now.CalmCamera ? "calm" : "lively")}", "Calm means no shaking, no lightning flashes and slower moves", o => o.CalmCamera = !o.CalmCamera);
        Set($"Figures: {(now.Figures ? "shown" : "hidden")}", "The numbers behind prices, odds, morale and opinions", o => o.Figures = !o.Figures);
        Set($"First voyage prompts: {(now.Teaching ? "on" : "off")}", "In-career coaching once per activity; switching off and back on preserves completed lessons", o =>
        {
            o.Teaching = !o.Teaching;
        });
        Choice("Replay first-voyage lessons\nClears completed in-career lessons so they appear again; standalone rehearsals remain under Try a ship", () =>
        {
            Options.Change(o =>
            {
                o.Learnt.Clear();
                o.Teaching = true;
            });
            Refresh();
        });
        Write("Language: English only (this build displays complete English regardless of host system locale).", 17, Ui.Faded);
        var customSummary = now.CustomFlagPath is not null || now.CustomSailPath is not null ? "Custom artwork active" : "Import PNG, TGA, DDS, JPG or WebP images";
        Choice($"Custom flag & sail artwork\n{customSummary}", () => Pile.Open(new CustomArtSheet(hull)));
        Choice("Controls\nChange any key or button (including Shift shortcuts)", () => Pile.Open(new ControlsSheet()));
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void BrightnessRow(double value)
    {
        var row = Row();
        row.Text($"Brightness ({value:P0})", 20).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var step = Math.Clamp((int)Math.Round((value - 0.5) * 10), 0, 13);
        row.AddChild(new NotchMeter(step, 13));
        var minus = row.Button("−", () => Move(-1), 21);
        var plus = row.Button("+", () => Move(1), 21);
        if (minus is InkButton left) left.SetCompact(42 * Ui.Scale);
        if (plus is InkButton right) right.SetCompact(42 * Ui.Scale);
        minus.Disabled = step <= 0;
        plus.Disabled = step >= 13;

        void Move(int by)
        {
            Options.Change(o => o.Brightness = Math.Clamp(0.5 + (step + by) / 10.0, 0.5, 1.8));
            Refresh();
        }
    }

    private void Set(string text, string what, Action<OptionsFile> change) => Choice(what == "" ? text : $"{text}\n{what}", () =>
    {
        Options.Change(change);
        Refresh();
    });

    private void Level(string name, double value, Action<double> set)
    {
        var row = Row();
        var step = Math.Clamp((int)Math.Round(value * 10), 0, 10);
        row.Text($"{name} ({step * 10}%)", 20).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(new NotchMeter(step, 10));
        var minus = row.Button("−", () => Move(-1), 21);
        var plus = row.Button("+", () => Move(1), 21);
        if (minus is InkButton left) left.SetCompact(42 * Ui.Scale);
        if (plus is InkButton right) right.SetCompact(42 * Ui.Scale);
        minus.Disabled = step == 0;
        plus.Disabled = step == 10;

        void Move(int by)
        {
            set((step + by) / 10.0);
            Refresh();
        }
    }
}

public partial class ControlsSheet : Sheet
{
    private (string Action, bool Pad)? asking;
    private int controlsVersion;

    public override void _Process(double delta)
    {
        if (Visible && controlsVersion != Controls.Version) Refresh();
    }

    /// <summary>A press is only heard once the one that asked for it is over.</summary>
    private ulong from;

    protected override string Title => "Controls";
    protected override string Subtitle => "Choose a key or a button, then press the new one.";
    protected override (float Left, float Right) Place => (0.2f, 0.8f);
    public override bool Typing => asking is not null;

    protected override void Fill()
    {
        controlsVersion = Controls.Version;
        var compact = Options.Now.CompactKeyboard;
        Section(compact ? "Compact keyboard" : "Full keyboard");
        Write("Full uses F4 (Log), F5 (Treasure), F8 (Pirate-o-pedia), F11 (Quest log) and Enter to land. Compact puts these on Shift+O, Shift+T, Shift+P, Shift+J and B, with R, C and G for ammunition. Your own bindings take priority.", 17);
        var layoutRow = Row(8);
        var fullBtn = layoutRow.Button(compact ? "Preview full keyboard" : "Preview full keyboard (active)", () => Pile.Open(new LayoutSheet(false)), 18);
        fullBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var compactBtn = layoutRow.Button(compact ? "Preview compact keyboard (active)" : "Preview compact keyboard", () => Pile.Open(new LayoutSheet(true)), 18);
        compactBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (var (action, title, when) in Controls.Changeable)
        {
            var row = Row();
            var name = row.Text(title, 19);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (var pad in (bool[])[false, true])
            {
                var waiting = asking == (action, pad);
                var button = row.Button(waiting ? pad ? "Press a button…" : "Press a key…" : pad ? Controls.PadName(action, describe: true) : Controls.KeyName(action), () =>
                {
                    (asking, from) = ((action, pad), Time.GetTicksMsec() + 250);
                    Refresh();
                }, 17);
                button.CustomMinimumSize = new Vector2(190, 0) * Ui.Scale;
            }

            foreach (var pad in (bool[])[false, true])
                if (Controls.Clashes(action, pad).ToArray() is { Length: > 0 } clashes) Write($"! {(pad ? "Button" : "Key")} also used for: {string.Join(", ", clashes).ToLowerInvariant()}", 15, Ui.Red);
        }

        Rule();
        Choice("Put everything back to normal", () =>
        {
            Controls.ChangeNothing();
            Refresh();
        });
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    public override void _Input(InputEvent input)
    {
        if (asking is not { } wanted || Time.GetTicksMsec() < from) return;
        var (key, pad) = Controls.Written(input);
        if ((wanted.Pad ? pad : key) is null) return;
        GetViewport().SetInputAsHandled();
        asking = null;
        Controls.Change(wanted.Action, wanted.Pad ? null : key, wanted.Pad ? pad : null);
        Sound.Play("stamp", 0.7f);
        Refresh();
    }

    public override void Back()
    {
        // While it waits for a press, going back means keeping the old one.
        if (asking is not null)
        {
            asking = null;
            Refresh();
        }
        else base.Back();
    }
}

public partial class CreditsSheet : Sheet
{
    protected override string Title => "On the Account";
    protected override string Subtitle => "The shipyard";
    protected override string Picture => "scenes/shipwright.jpg";
    protected override void Fill()
    {
        Section("Built with");
        Write("Godot Engine 4.8 · .NET 10 · Blender", 20);
        Section("Lettering");
        Write("IM Fell English · Igino Marini\nEB Garamond · Georg Duffner and contributors\nNoto Sans Symbols 2 · The Noto Project", 18);
        Section("At sea");
        Write("The same ship models rig the fleet and the painted scenes. The score follows the wind, the chase and the battle.", 18);
        Choice("Back", Back);
    }
}

internal partial class LayoutSheet(bool compact) : Sheet
{
    protected override string Title => compact ? "Compact keyboard" : "Full keyboard";
    protected override string Subtitle => "Effective keys under this layout, including any custom bindings. Reset controls to restore layout defaults.";

    protected override void Fill()
    {
        var changes = Controls.KeyboardPreview(compact).ToArray();
        foreach (var change in changes) Write(change, 18);
        if (changes.Length == 0) Write("No layout differences or custom overrides.", 18);
        Choice("Apply this layout", () =>
        {
            Controls.UseKeyboard(compact);
            Back();
        });
        Choice("Cancel", Back);
        Foot.Say("Esc  cancel", "{B}  cancel");
    }
}
