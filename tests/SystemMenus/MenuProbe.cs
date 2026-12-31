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
            await CheckControllerPrompts(title);
            title.Open(new NewCareerSheet());
            await Layout();
            var saving = Button(title.Top!, "Saving").Text;
            Check(saving.Contains("manual saves") && saving.Contains("quick-save") && saving.Contains("loading another slot"),
                "Single-save restrictions missing before selection");
            await CheckArticle(title);
            await CheckPortLessonAndStandaloneLabels(title);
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

    private async Task CheckControllerPrompts(Sheets pile)
    {
        var prior = Controls.Pad;
        var sheet = new ControlsSheet();
        var hint = new HintLabel("[fire] Fire", "[fire] Fire");
        Tree.Root.AddChild(hint);
        pile.Open(sheet);
        try
        {
            Controls.Pad = true;
            Controls.UseController("DualSense Wireless Controller");
            await Layout();
            Check(Controls.Named("{A}{B}{X}{Y}") == "✕○□△" && hint.Text == "✕ Fire", "DualSense face symbols");
            Check("✕○□△←→↑↓".All(c => Ui.Body.HasChar(c) && Ui.BodySemi.HasChar(c)), "Missing prompt glyph");
            Check(Button(sheet, "✕").Text.Contains("Cross") && Button(sheet, "△").Text.Contains("Triangle"),
                "Bindings need symbols and readable names");
            Check(Controls.Fill("[target] [helm_port] {L1} {R2}") == "D-pad → Left stick ← L1 R2", "DualSense directions");
            Controls.Change("fire", null, "RightStick");
            await Layout();
            Check(hint.Text == "R3 Fire", "Remap retained default face symbol");
            Controls.Change("fire", null, null);
            await Layout();
            Check(hint.Text == "✕ Fire", "Reset failed to recover the symbol");

            Controls.UseController("Xbox Wireless Controller");
            await Layout();
            Check(hint.Text == "A Fire" && Controls.Named("{A}{B}{X}{Y} {L1}") == "ABXY LB", "Stale pad symbols");
            Check(Button(sheet, "D-pad right").Text == "D-pad right", "Open bindings did not follow device change");
            Controls.UseController("DualShock 4");
            await Layout();
            Check(hint.Text == "Cross Fire", "Changed legacy controller layout");
            Controls.UseController("DualSense Edge Wireless Controller");
            Controls.Pad = false;
            await Layout();
            Check(hint.Text == "Space Fire", "Keyboard inherited controller icons");
        }
        finally
        {
            Controls.Pad = prior;
            Controls.UseController(Input.GetConnectedJoypads() is [var first, ..] ? Input.GetJoyName(first) : "");
            pile.Close(sheet);
            hint.QueueFree();
        }
        await Layout();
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

    private async Task CheckPortLessonAndStandaloneLabels(Sheets titlePile)
    {
        // Title menu visibly distinguishes standalone rehearsals from careers without requiring mouse hover (#239.4).
        titlePile.CloseAll();
        await Layout();
        var tryShip = Button(Tree.CurrentScene, "Try a ship").Text;
        var proto = Button(Tree.CurrentScene, "Prototypes & development trials").Text;
        Check(tryShip.Contains("Standalone sailing rehearsal", StringComparison.Ordinal) && tryShip.Contains("never changes a career save", StringComparison.Ordinal),
            $"Try a ship lacks visible standalone label: {tryShip}");
        Check(proto.Contains("Standalone rehearsals", StringComparison.Ordinal) && proto.Contains("never changes a career save", StringComparison.Ordinal),
            $"Prototypes lacks visible standalone label: {proto}");

        // Port lesson must be visible alongside the harbour prompt in an open port's buoys,
        // hidden at a closed harbour, and suppressed after entering port or disabling teaching (#239.1).
        var priorTeaching = Options.Now.Teaching;
        var priorLearnt = Options.Now.Learnt.ToArray();
        var priorKeypad = Options.Now.CommandKeypad;
        try
        {
            Options.Change(o => { o.Teaching = true; o.CommandKeypad = true; o.Learnt.Clear(); o.Learnt.Add("steer"); o.Learnt.Add("chart"); });
            var career = new Career(Session.Rules, 7);
            career.LeavePort();
            career.Stand(career.Rules.Chart.Places["tortuga"], 0);
            var stage = new CareerStage(career);
            Prototypes.Show(Tree, stage);
            await Layout();
            var hud = stage.FindChildren("*", "Control", true, false).OfType<CareerHud>().Single();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var lessonPanel = (Control)typeof(CareerHud).GetField("lessonPanel", flags)!.GetValue(hud)!;
            var promptPanel = (Control)typeof(CareerHud).GetField("promptPanel", flags)!.GetValue(hud)!;
            var lessonLabel = (Label)typeof(CareerHud).GetField("lesson", flags)!.GetValue(hud)!;
            var keypadPanel = (Control)typeof(CareerHud).GetField("keypadPanel", flags)!.GetValue(hud)!;

            // Every compact keypad button must fit its rendered SemiBold label within its 10px side margins (#235.1/#237.3).
            foreach (var btn in keypadPanel.FindChildren("*", "Button", true, false).OfType<Button>())
            {
                var pt = btn.GetThemeFontSize("font_size");
                if (pt <= 0) pt = 15;
                var drawnWidth = Ui.BodySemi.GetStringSize(btn.Text, HorizontalAlignment.Center, -1, pt).X;
                Check(btn.Size.X - 20f >= drawnWidth,
                    $"Keypad button '{btn.Text}' clips label: available={btn.Size.X - 20f:0.1} < drawn={drawnWidth:0.1}");
            }

            Check(promptPanel.Visible, "Expected harbour prompt to be visible in Tortuga buoys");
            Check(lessonPanel.Visible && lessonLabel.Text.Contains("Between the buoys", StringComparison.Ordinal),
                $"Port lesson conflicted with harbour prompt: visible={lessonPanel.Visible} text='{lessonLabel.Text}'");

            // Negative control: at a closed hostile harbour, the port-entry lesson must not display.
            var spanishPort = career.ActivePorts.First(p => career.RulerOf(p) == Nation.Spain);
            career.State.Standing[Nation.Spain] = career.Rules.Data.Standing.Hostile - 20;
            career.Stand(career.Rules.Chart.Places[spanishPort], 0);
            await Layout();
            Check(!lessonLabel.Text.Contains("Between the buoys", StringComparison.Ordinal) || !lessonPanel.Visible,
                $"Port lesson appeared at closed harbour {spanishPort}: visible={lessonPanel.Visible} text='{lessonLabel.Text}'");

            // Entering an open harbour completes the port lesson and suppresses it on revisit.
            career.Stand(career.Rules.Chart.Places["tortuga"], 0);
            await Layout();
            stage.PutIntoPort();
            await Layout();
            Check(Options.Now.Learnt.Contains("port"), "Entering Tortuga did not mark port lesson learnt");
            stage.Sheets.CloseAll();
            career.LeavePort();
            career.Stand(career.Rules.Chart.Places["tortuga"], 0);
            await Layout();
            Check(!lessonPanel.Visible || !lessonLabel.Text.Contains("Between the buoys", StringComparison.Ordinal),
                "Port lesson reappeared after completion");

            // Settlement lesson completes when leaving the settlement cleanly.
            var settlement = career.Settlements.First();
            career.Stand(career.Rules.Chart.Aim(settlement.Mark), 0);
            var settSheet = new SettlementSheet(stage, settlement);
            stage.Sheets.Open(settSheet);
            await Layout();
            Check(settSheet.FindChildren("*", "Label", true, false).OfType<Label>()
                .Any(l => l.IsVisibleInTree() && l.Text.Contains("Small landings have local services", StringComparison.Ordinal)),
                "Settlement lesson did not appear on fresh profile");
            settSheet.Back();
            await Layout();
            Check(Options.Now.Learnt.Contains("shore-settlements"), "Leaving settlement did not mark shore-settlements learnt");
        }
        finally
        {
            Options.Change(o => { o.Teaching = priorTeaching; o.CommandKeypad = priorKeypad; o.Learnt.Clear(); o.Learnt.AddRange(priorLearnt); });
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
