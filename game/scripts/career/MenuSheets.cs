using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class PauseSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "On the Account";
    protected override string Subtitle => $"Captain {Career.State.Captain}, {Career.Date:d MMMM yyyy}. {(Career.State.SingleSave ? "This career keeps one save, which updates by itself." : "Your progress is also saved by itself in every port.")}";
    protected override (float Left, float Right) Place => (0.32f, 0.68f);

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

        Choice("Quest log", () => Pile.Open(new QuestLogSheet(Stage)));
        Choice("Ship's papers", () => Pile.Open(new PapersSheet(Stage)));
        Choice("Fleet", () => Pile.Open(new FleetSheet(Stage)));
        Choice("Pirate-o-pedia", () => Pile.Open(new EncyclopediaSheet()));
        Choice("Options", () => Pile.Open(new OptionsSheet()));
        Choice(Career.CanSave ? "Save and leave" : "Leave\nYou will go on from the last save", () =>
        {
            if (Stage.Quit() is { } problem) Say(Reply.No(problem));
        });
        Foot.Say("Esc  go on", "{B}  go on");
    }
}

public partial class SavesSheet : Sheet
{
    private string? doubted, damaged;

    protected override string Title => "Saved careers";
    protected override (float Left, float Right) Place => (0.25f, 0.75f);

    protected override void Fill()
    {
        var all = Session.Saves.All;
        if (all.Count == 0) Write("There are none yet.", 18, Ui.Faded);
        if (damaged is { } broken)
            Choice($"Open the save before {broken}\nIt was kept in case of this", () => Open(broken, previous: true));
        foreach (var save in all)
        {
            var row = Row();
            var button = row.Button($"{save.Name}\n{save.Written:d MMM yyyy, HH:mm}", () => Open(save.Name, previous: false), 19);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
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
            Say(Reply.No($"{name} can't be opened: {(e.Problem.Contains("newer version") ? "it comes from a newer version of the game" : "the file is damaged")}. {(damaged is null ? "Nothing else was touched." : "The save before it is still there.")}"));
        }
    }
}

public partial class PrototypesSheet : Sheet
{
    private bool sure;

    protected override string Title => "Stage 0 prototypes";
    protected override string Subtitle => "The four small games that came first, with their tuning sliders. What you set there also applies to a career.";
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
        foreach (var part in parts) Choice(part.Title, () => Prototypes.Show(GetTree(), Prototypes.All[part.Key].Make()));
        Rule();
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

public partial class OptionsSheet : Sheet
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

        Section("Display & graphics");
        BrightnessRow(now.Brightness);
        string[] tiers = ["low", "medium", "high"];
        Set($"Water detail: {tiers[Math.Clamp(now.WaterDetail, 0, 2)]}", "Sea mesh resolution for waves and wakes", o => o.WaterDetail = (o.WaterDetail + 1) % 3);
        Set($"Object detail: {tiers[Math.Clamp(now.ObjectDetail, 0, 2)]}", "Ship LOD distance and full falling-mast animation at high detail", o => o.ObjectDetail = (o.ObjectDetail + 1) % 3);
        Set($"Shadows: {(now.Shadows ? "on" : "off")}", "Dynamic sun shadows on ships and harbours", o => o.Shadows = !o.Shadows);
        Set($"Slow-machine preset: {(now.SlowMachine ? "on" : "off")}", "Uses lower mesh detail and disables shadows for older hardware", o =>
        {
            o.SlowMachine = !o.SlowMachine;
            if (o.SlowMachine) (o.WaterDetail, o.ObjectDetail, o.Shadows) = (0, 0, false);
        });
        Set($"Window: {(now.FullScreen ? "full screen" : "in a window")}", "", o => o.FullScreen = !o.FullScreen);
        var resIndex = Math.Max(0, Array.FindIndex(Resolutions, r => r.Width == now.ResolutionWidth && r.Height == now.ResolutionHeight));
        Set($"Resolution: {Resolutions[resIndex].Label}", "Applies to windowed display; native uses your desktop resolution", o =>
        {
            var next = Resolutions[(resIndex + 1) % Resolutions.Length];
            (o.ResolutionWidth, o.ResolutionHeight) = (next.Width, next.Height);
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
        Set($"First voyage prompts: {(now.Teaching ? "on" : "off")}", "One idea at a time, each gone once you have used it", o =>
        {
            o.Teaching = !o.Teaching;
            if (o.Teaching) o.Learnt.Clear();
        });
        var customSummary = now.CustomFlagPath is not null || now.CustomSailPath is not null ? "Custom artwork active" : "Import PNG, TGA, DDS, JPG or WebP images";
        Choice($"Custom flag & sail artwork\n{customSummary}", () => Pile.Open(new CustomArtSheet()));
        Choice("Controls\nChange any key or button (including Shift shortcuts)", () => Pile.Open(new ControlsSheet()));
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void BrightnessRow(double value)
    {
        var row = Row();
        row.Text($"Brightness ({value:P0})", 20).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var step = Math.Clamp((int)Math.Round((value - 0.5) * 10), 0, 13);
        var dots = row.Text(new string('◆', Math.Min(13, step)) + new string('◇', Math.Max(0, 13 - step)), 15, Ui.Gold);
        dots.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        dots.CustomMinimumSize = new Vector2(190, 0) * Ui.Scale;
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
        row.Text(name, 20).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var step = (int)Math.Round(value * 10);
        var dots = row.Text($"{(step == 0 ? "" : new string('◆', step) + new string('◇', 10 - step))}", 16, Ui.Gold);
        dots.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        dots.CustomMinimumSize = new Vector2(190, 0) * Ui.Scale;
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

    /// <summary>A press is only heard once the one that asked for it is over.</summary>
    private ulong from;

    protected override string Title => "Controls";
    protected override string Subtitle => "Choose a key or a button, then press the new one.";
    protected override (float Left, float Right) Place => (0.2f, 0.8f);
    public override bool Typing => asking is not null;

    protected override void Fill()
    {
        foreach (var (action, title, when) in Controls.Changeable)
        {
            var row = Row();
            var name = row.Text(title, 19);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (var pad in (bool[])[false, true])
            {
                var waiting = asking == (action, pad);
                var button = row.Button(waiting ? pad ? "Press a button…" : "Press a key…" : pad ? Controls.PadName(action) : Controls.KeyName(action), () =>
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

/// <summary>Import and preview custom PNG/TGA/DDS/JPG/WebP flag and sail emblems (UI-05).</summary>
public partial class CustomArtSheet : Sheet
{
    protected override string Title => "Custom flag & sail artwork";
    protected override string Subtitle => "Place PNG, TGA, DDS, JPG or WebP files in the “custom” folder inside your game data directory.";
    protected override (float Left, float Right) Place => (0.2f, 0.8f);

    protected override void Fill()
    {
        var now = Options.Now;
        Section("Live preview");
        var preview = Row(24);
        var flagCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        preview.AddChild(flagCol);
        flagCol.Text($"Active flag: {(now.CustomFlagPath is null ? "Default hourglass" : Path.GetFileName(now.CustomFlagPath))}", 16, Ui.Soft);
        flagCol.AddChild(new TextureRect
        {
            Texture = Flags.Yours,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(180, 108) * Ui.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        });

        var sailCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        preview.AddChild(sailCol);
        sailCol.Text($"Active sail emblem: {(now.CustomSailPath is null ? "Plain canvas" : Path.GetFileName(now.CustomSailPath))}", 16, Ui.Soft);
        if (Flags.CustomSail is { } sailTex)
        {
            sailCol.AddChild(new TextureRect
            {
                Texture = sailTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(180, 108) * Ui.Scale,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        else sailCol.Text("Default stitched linen canvas", 16, Ui.Faded);

        Rule();
        Choice("Generate sample flag & sail artwork\nCreates two sample PNG crests in your custom folder and previews them", () =>
        {
            var (flagPath, sailPath) = Flags.CreateSampleCustomArt();
            Options.Change(o =>
            {
                o.CustomFlagPath = flagPath;
                o.CustomSailPath = sailPath;
            });
            Say(Reply.Yes("Sample custom flag and sail crest created and applied."), "stamp");
        });

        var files = Flags.ListCustomImages();
        Section($"Available custom files ({files.Length})");
        if (files.Length == 0)
            Write("No custom image files found yet. Place images in the folder above or generate sample artwork.", 16, Ui.Faded);
        foreach (var file in files)
        {
            var row = Row(8);
            var label = row.Text(Path.GetFileName(file), 17);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var isFlag = string.Equals(now.CustomFlagPath, file, StringComparison.OrdinalIgnoreCase);
            var isSail = string.Equals(now.CustomSailPath, file, StringComparison.OrdinalIgnoreCase);
            row.Button(isFlag ? "✓ Flag" : "Use as flag", () =>
            {
                Flags.ClearCustomCache();
                Options.Change(o => o.CustomFlagPath = file);
                Say(Reply.Yes($"Flag set to {Path.GetFileName(file)}."), "stamp");
            }, 16);
            row.Button(isSail ? "✓ Sail" : "Use as sail", () =>
            {
                Flags.ClearCustomCache();
                Options.Change(o => o.CustomSailPath = file);
                Say(Reply.Yes($"Sail emblem set to {Path.GetFileName(file)}."), "stamp");
            }, 16);
        }

        Rule();
        Choice("Reset flag & sail to default", () =>
        {
            Flags.ClearCustomCache();
            Options.Change(o =>
            {
                o.CustomFlagPath = null;
                o.CustomSailPath = null;
            });
            Say(Reply.Yes("Restored the default hourglass flag and plain sails."), "page");
        }, now.CustomFlagPath is null && now.CustomSailPath is null ? "Already using defaults." : null);
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
