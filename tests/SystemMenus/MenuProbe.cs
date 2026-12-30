using Godot;
using OnTheAccount.Game;
using OnTheAccount.Sim;

// Mounted only in the test copy of the project.
public partial class MenuProbe : Node
{
    private readonly List<string> failures = [];
    private SceneTree Tree => GetTree();

    public override async void _Ready()
    {
        await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        Tree.CurrentScene = null!; // Keep this driver alive when the game changes scenes.
        try
        {
            Prototypes.Show(Tree, new OnTheAccount.Game.Main());
            await Layout();
            var title = Tree.CurrentScene.FindChildren("*", "CanvasLayer", true, false).OfType<Sheets>().Single();
            title.Open(new NewCareerSheet());
            await Layout();
            var saving = Button(title.Top!, "Saving").Text;
            Check(saving.Contains("manual saves") && saving.Contains("quick-save") && saving.Contains("loading another slot"),
                "Single-save restrictions missing before selection");
            await CheckArticle(title);
            await CheckPause();
            await CheckPractice();
            await CheckBladeDrill();
        }
        catch (Exception error)
        {
            failures.Add(error.ToString());
        }
        if (failures.Count > 0) GD.PushError(string.Join(" | ", failures));
        if (failures.Count == 0) GD.Print("Menu checks passed.");
        Sound.Finish(Tree, failures.Count == 0 ? 0 : 1);
    }

    private async Task CheckArticle(Sheets pile)
    {
        var article = new EncyclopediaSheet("sea:points");
        pile.Open(article);
        await Layout();
        var scroll = article.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Single();
        foreach (var link in new[] { "Look up", "Leeward\n" })
        {
            scroll.ScrollVertical = 1100;
            await Layout();
            var before = scroll.ScrollVertical;
            Button(article, link).EmitSignal(BaseButton.SignalName.Pressed);
            await Layout();
            var range = scroll.GetVScrollBar();
            Check(before > range.MaxValue - range.Page, $"{link} needs a shorter destination");
            await Tap(Key.Escape);
            Check(scroll.ScrollVertical == before, $"Back via {link.Trim()} changed offset {before} to {scroll.ScrollVertical}");
        }
    }

    private async Task CheckPause()
    {
        var career = new Career(Session.Rules, 7);
        career.LeavePort();
        var stage = new CareerStage(career);
        Prototypes.Show(Tree, stage);
        await Layout();
        await Tap(Key.Escape);
        var pile = stage.Sheets;
        Check(pile.Top is PauseSheet, "Pause did not open");
        var shortcuts = new[]
        {
            (Key.F4, Key.O, typeof(PapersSheet)), (Key.F5, Key.T, typeof(TreasureSheet)),
            (Key.F8, Key.P, typeof(EncyclopediaSheet)), (Key.F11, Key.J, typeof(QuestLogSheet)),
        };
        foreach (var compact in new[] { false, true })
        {
            Controls.UseKeyboard(compact);
            foreach (var (fullKey, compactKey, destination) in shortcuts)
            {
                var key = compact ? compactKey : fullKey;
                await Tap(key, compact);
                Check(pile.Top?.GetType() == destination, $"{key} opened {pile.Top?.GetType().Name} instead of {destination.Name}");
                if (pile.Top is PapersSheet papers)
                {
                    Check(Button(papers, "Log") is InkButton { ActiveTab: true }, "Log tab was not selected");
                    await Tap(compact ? Key.T : Key.F5, compact);
                    Check(pile.Top == papers, "Pause shortcut bypassed the active sheet");
                }
                if (pile.Top is not PauseSheet) await Tap(Key.Escape);
                Check(pile.Top is PauseSheet, $"Back from {key} did not return to Pause");
            }
        }
        Controls.UseKeyboard(false);
    }

    private async Task CheckPractice()
    {
        var career = new Career(Session.Rules, 29);
        var contact = career.Rules.Data.Partners.First();
        career.Stand(career.Rules.Chart.Places[contact.Port], 0);
        if (!career.EnterPort().Done || !career.ChoosePartner(contact, "meet").Done)
            throw new InvalidOperationException("Could not arrange an introduction");
        var stage = new CareerStage(career);
        Prototypes.Show(Tree, stage);
        await Layout();
        var dossier = new PartnerSheet(stage, contact);
        stage.Sheets.Open(dossier);
        await Layout();
        var day = career.Day;
        var answers = career.PartnerChoices(contact).Where(a => a.Key is "private" or "public").ToArray();
        Check(answers.Length == 2, "Expected both replies to a confidence");
        Button(dossier, "Practise your answer").EmitSignal(BaseButton.SignalName.Pressed);
        await Layout();
        var practice = stage.Sheets.Top!;
        foreach (var answer in answers)
        {
            Button(practice, answer.Text).EmitSignal(BaseButton.SignalName.Pressed);
            await Layout();
            var expected = answer.Key == "private" ? "keep the matter private" : "speak up";
            Check(practice.FindChildren("*", "Label", true, false).OfType<Label>()
                .Any(l => l.IsVisibleInTree() && l.Text.Contains(expected)), $"Missing feedback for {answer.Key}");
        }
        await Tap(Key.Escape);
        Check(stage.Sheets.Top == dossier && career.Day == day && career.PartnerRecord(contact) is
            { Memory: null, Relationship: Relationship.Acquaintance }, "Practice committed an answer or consumed time");
        Button(dossier, contact.KeepLabel).EmitSignal(BaseButton.SignalName.Pressed);
        await Layout();
        Check(career.PartnerRecord(contact)?.Memory == Confidence.Kept, "Real answer did not take effect");
        CheckSheetCues(stage);
    }

    private async Task CheckBladeDrill()
    {
        var scene = new BladeDrillScene();
        Prototypes.Show(Tree, scene);
        await Layout();
        await Tap(Key.C);
        var stage = Button(scene, "Stage High Chop");
        stage.GrabFocus();
        await Layout();
        await Tap(Key.Enter);
        var timing = Button(scene, "Cycle Timing");
        timing.GrabFocus();
        await Layout();
        foreach (var band in new[] { "too late", "too early", "early counter" })
        {
            await Tap(Key.Enter);
            Check(timing.HasFocus() && scene.GetViewportRect().Encloses(timing.GetGlobalRect()),
                $"Focused timing control off screen at {band}");
            Check(scene.FindChildren("*", "Label", true, false).OfType<Label>()
                .Any(l => l.IsVisibleInTree() && l.Text.Contains(band)), $"Missing timing band {band}");
        }
        await Tap(Key.E);
        Check(scene.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(l => l.IsVisibleInTree() && l.Text.StartsWith("Dodge counter!")), "Early Duck did not counter High Chop");
    }

    private void CheckSheetCues(CareerStage stage)
    {
        var pile = stage.Sheets;
        var voices = Tree.Root.GetNode<Sound>("Sound").GetChildren().OfType<AudioStreamPlayer>()
            .Where(player => player.Bus == "Effects").ToArray();
        Sound.Quiet();

        // SceneSheet confirms negotiated terms immediately before closing. Check the live
        // players synchronously, since a dispatch trace also records sounds stopped on close.
        Sound.Greet("audience_peace", .56f);
        Sound.Play("audience_peace", .62f);
        var outcome = voices.Single(player => player.Playing);
        pile.Close(pile.Top!);
        Check(outcome.Playing, "Closing the sheet cut off the negotiated outcome");

        var bartender = new BartenderSheet(stage);
        pile.Open(bartender);
        Check(outcome.Playing && voices.Count(player => player.Playing) == 2,
            "Opening the next contact replaced the outcome or stacked greetings");
        Sound.Greet("audience_war", .56f);
        Check(outcome.Playing && voices.Count(player => player.Playing) == 2,
            "Replacing a greeting stacked contacts or cut off the outcome");
        pile.Close(bartender);
        Check(outcome.Playing && voices.Count(player => player.Playing) == 1,
            "Closing the contact must stop only its greeting");
    }

    private static Button Button(Node parent, string prefix) =>
        parent.FindChildren("*", "Button", true, false).OfType<Button>()
            .First(b => b.Text.StartsWith(prefix, StringComparison.Ordinal));

    private void Check(bool ok, string problem)
    {
        if (!ok) failures.Add(problem);
    }

    private async Task Layout()
    {
        for (var i = 0; i < 6; i++) await ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    private async Task Tap(Key key, bool shift = false)
    {
        foreach (var down in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down, ShiftPressed = shift });
            Input.FlushBufferedEvents();
            await Layout();
        }
    }
}
