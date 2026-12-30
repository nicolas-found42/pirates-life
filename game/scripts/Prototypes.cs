using Godot;

namespace OnTheAccount.Game;

/// <summary>A prototype and the text that explains its controls.</summary>
public sealed record Prototype(Func<Node> Make, string Keys, string Pad);

public static class Prototypes
{
    /// <summary>By the keys of the parts in playtest.json.</summary>
    public static readonly Dictionary<string, Prototype> All = new()
    {
        ["handling"] = new(() => new Handling(), Handling.Keys, Handling.Pad),
        ["switch"] = new(() => new PaceSwitch(), PaceSwitch.Keys, PaceSwitch.Pad),
        ["duel"] = new(() => new ShipDuel(), ShipDuel.Keys, ShipDuel.Pad),
        ["boarding"] = new(() => new BoardingScene(), BoardingScene.Keys, BoardingScene.Pad),
        ["blade"] = new(() => new BladeDrillScene(), BladeDrillScene.Keys, BladeDrillScene.Pad),
    };

    /// <summary>Replaces what is on screen.</summary>
    public static void Show(SceneTree tree, Node next)
    {
        var last = tree.CurrentScene;
        tree.Root.AddChild(next);
        tree.CurrentScene = next;
        Main.ToPrototypes = next is not (CareerStage or SeaTrials);
        last?.QueueFree();
    }
}
