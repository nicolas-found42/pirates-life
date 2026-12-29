using Godot;
using OnTheAccount.Sim;
using System.Collections.Concurrent;

namespace OnTheAccount.Game;

/// <summary>Receives Finder documents forwarded by the secondary process the macOS export starts.</summary>
internal partial class CareerFileRequests(CareerFileInbox inbox, bool verification = false) : Node
{
    private readonly ConcurrentQueue<string> pending = new();
    private readonly CancellationTokenSource stop = new();
    private Sheet? shown;
    private readonly Queue<string> verificationActions = verification
        ? new Queue<string>((DevCapture.Argument("verify-document-actions") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        : new Queue<string>();

    internal static void Trace(string message)
    {
        Console.WriteLine(message);
        Console.Out.Flush();
    }

    public override void _Ready() => _ = Receive();
    public override void _ExitTree() => stop.Cancel();

    private async Task Receive()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var file = await inbox.Receive(stop.Token).ConfigureAwait(false);
                if (file is not null) pending.Enqueue(file);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (IOException error)
        {
            Callable.From(() => GD.PushWarning($"Unable to receive a Finder document. {error.Message}")).CallDeferred();
        }
    }

    public override void _Process(double delta)
    {
        if (IsInstanceValid(shown) || !pending.TryDequeue(out var path)) return;
        if (GetTree().CurrentScene is Main title)
        {
            title.OpenDirectFile(path);
            return;
        }

        var tree = GetTree();
        try
        {
            var incoming = Session.ReadFileCareer(path);
            if (tree.CurrentScene is not CareerStage play)
            {
                Session.AdoptOpenedCareer(incoming);
                Prototypes.Show(tree, new CareerStage(incoming));
                return;
            }
            shown = new OpenCareerDocumentSheet(play, incoming, path, tree, verification);
            play.Sheets.Open(shown);
            if (verification)
            {
                Trace("Verification document prompt opened.");
                if (verificationActions.TryDequeue(out var action))
                    Callable.From(() => PressVerificationChoice(action)).CallDeferred();
            }
            else GetWindow().GrabFocus();
        }
        catch (DataFileException error)
        {
            if (tree.CurrentScene is CareerStage play)
            {
                shown = new CareerDocumentErrorSheet(Path.GetFileName(path), Session.DocumentProblem(error));
                play.Sheets.Open(shown);
                if (!verification) GetWindow().GrabFocus();
            }
            else GD.PushWarning(error.Message);
        }
    }

    private void PressVerificationChoice(string action)
    {
        var label = action switch
        {
            "keep" => "Keep playing here",
            "save" => "Save this career, then open the document",
            "discard" => "Open without saving the current scene",
            _ => "",
        };
        var button = shown?.FindChildren("*", "Button", true, false).OfType<Button>()
            .FirstOrDefault(choice => choice.IsVisibleInTree() && !choice.Disabled && choice.Text == label);
        if (button is null) GD.PushError($"Document verification could not press '{label}'.");
        else
        {
            Trace($"Verification selected {action}.");
            button.EmitSignal(Button.SignalName.Pressed);
        }
    }
}

internal partial class OpenCareerDocumentSheet(CareerStage active, Career incoming, string path, SceneTree tree, bool verification = false) : Sheet
{
    protected override string Title => $"Open {incoming.State.Captain}’s career";
    protected override string Subtitle => $"{incoming.Date:d MMMM yyyy} · {Path.GetFileName(path)}";
    protected override bool Compact => true;

    protected override void Fill()
    {
        Write($"You are playing as {active.Career.State.Captain}. Opening this document closes the current scene. The document is kept unchanged. The opened career saves in its own slots.", 19);
        Choice("Keep playing here", Back);
        Choice("Save this career, then open the document", () => Open(keep: true),
            active.Career.CanSave ? null : "Finish the current encounter to save.");
        Choice("Open without saving the current scene", () => Open(keep: false));
    }

    public override void Back()
    {
        if (verification) CareerFileRequests.Trace("Verification kept the active career.");
        base.Back();
    }

    private void Open(bool keep)
    {
        if (keep && active.SaveForDocumentSwitch() is { } error)
        {
            Say(Reply.No(error));
            return;
        }
        if (verification) CareerFileRequests.Trace(keep ? "Verification saved and switched careers." : "Verification switched without saving.");
        Session.AdoptOpenedCareer(incoming);
        Prototypes.Show(tree, new CareerStage(incoming));
    }
}

internal partial class CareerDocumentErrorSheet(string name, string problem) : Sheet
{
    protected override string Title => "Career document could not be opened";
    protected override string Subtitle => name;
    protected override bool Compact => true;

    protected override void Fill()
    {
        Write(problem, 18, Ui.Red);
        Choice("Back", Back);
    }
}
