using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Draws the balls in the air.</summary>
public partial class Shots : Node3D
{
    private readonly Dictionary<Ball, MeshInstance3D> flying = [];
    private readonly SphereMesh mesh = new() { Radius = 1, Height = 2, RadialSegments = 6, Rings = 3 };
    private readonly StandardMaterial3D paint = Shapes.Paint("1f1d1b");

    public void Clear() => Show([]);

    public void Show(IReadOnlyList<Ball> balls)
    {
        foreach (var gone in flying.Keys.Except(balls).ToArray())
        {
            flying[gone].QueueFree();
            flying.Remove(gone);
        }

        foreach (var ball in balls)
        {
            if (!flying.TryGetValue(ball, out var node)) flying[ball] = node = this.Add(mesh, material: paint);
            var t = (float)(ball.Flown / ball.Carries);
            node.Position = ball.Position.ToScene(4 + Mathf.Sin(t * Mathf.Pi) * (float)ball.Carries * 0.05f);
            node.Scale = Vector3.One * (ball.Shot == Shot.Grape ? 0.55f : ball.Shot == Shot.Chain ? 1.1f : 0.9f);
        }
    }
}
