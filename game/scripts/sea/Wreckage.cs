using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A bright ring or a banded cask on the same swell as the ships.</summary>
public partial class Wreckage : Node3D
{
    private readonly Dictionary<Flotsam, Node3D> visible = [];
    private readonly StandardMaterial3D rope = Shapes.Paint("fff0bb"), iron = Shapes.Paint("40352a"),
        oak = Shapes.Paint("c87828"), red = Shapes.Paint("d74318"), gold = Shapes.Paint("ffcf39");

    public void Show(IReadOnlyList<Flotsam> afloat, float clock)
    {
        if (visible.Count == 0 && afloat.Count == 0) return;
        foreach (var gone in visible.Keys.Except(afloat).ToArray())
        {
            visible[gone].QueueFree();
            visible.Remove(gone);
        }

        foreach (var item in afloat)
        {
            if (!visible.TryGetValue(item, out var node))
            {
                visible[item] = node = new Node3D();
                AddChild(node);
                if (item.Kind == FlotsamKind.Swimmer) Float(node);
                else Barrel(node);
            }
            var phase = (float)item.Age * 2;
            var at = item.Position.ToScene();
            at.Y = Swell.HeightAt(at.X, at.Z, clock, Swell.Now) + 0.45f + 0.16f * Mathf.Sin(phase);
            node.Position = at;
            node.Rotation = new Vector3(0.12f * Mathf.Sin(phase), 0.4f * phase, 0.19f * Mathf.Cos(phase));
        }
    }

    private void Float(Node3D node)
    {
        node.Add(new TorusMesh { InnerRadius = 1, OuterRadius = 2.1f, Rings = 24, RingSegments = 8 }, material: red);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * Mathf.Pi / 2;
            var strip = node.Add(new BoxMesh { Size = new Vector3(1.16f, 1.04f, 0.65f) },
                Vector3.Right.Rotated(Vector3.Up, angle) * 1.55f, rope);
            strip.Rotation = Vector3.Up * angle;
        }
        // A tarred sailor's hat in the ring keeps the swimmer legible from the masthead.
        node.Add(new CylinderMesh { TopRadius = .8f, BottomRadius = .8f, Height = .18f }, Vector3.Up * .76f, iron);
        node.Add(new CylinderMesh { TopRadius = .47f, BottomRadius = .52f, Height = .55f }, Vector3.Up, iron);
    }

    private void Barrel(Node3D node)
    {
        var cask = node.Add(new CylinderMesh { TopRadius = 1.15f, BottomRadius = 1.15f, Height = 3.6f, RadialSegments = 12 }, material: oak);
        cask.RotationDegrees = new Vector3(0, 0, 73);
        foreach (var side in new[] { -1, 1 })
            cask.Add(new CylinderMesh { TopRadius = 1.23f, BottomRadius = 1.23f, Height = .32f, RadialSegments = 12 }, Vector3.Up * side * 1.22f, iron);
        cask.Add(new CylinderMesh { TopRadius = 1.2f, BottomRadius = 1.2f, Height = .5f, RadialSegments = 12 }, material: gold);
        node.Add(new TorusMesh { InnerRadius = 2.36f, OuterRadius = 2.52f, Rings = 28, RingSegments = 6 }, material: gold);
    }
}
