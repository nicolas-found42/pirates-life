using Godot;

namespace OnTheAccount.Game;

/// <summary>Puffs of cannon smoke that swell, drift downwind and fade.</summary>
public partial class Smoke : Node3D
{
    private sealed class Puff(MeshInstance3D node, StandardMaterial3D paint, Vector3 speed, float size)
    {
        public readonly MeshInstance3D Node = node;
        public readonly StandardMaterial3D Paint = paint;
        public readonly Vector3 Speed = speed;
        public readonly float Size = size;
        public float Age;
    }

    private const float Life = 2.6f;
    private readonly List<Puff> puffs = [];
    private readonly SphereMesh ball = new() { Radius = 1, Height = 2, RadialSegments = 10, Rings = 5 };

    public void Burst(Vector3 at, Vector3 towards, int count = 5, string colour = "f6f1e4", float size = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var paint = Shapes.Paint(colour);
            paint.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            var spread = new Vector3(GD.Randf() - 0.5f, GD.Randf() * 0.4f, GD.Randf() - 0.5f);
            puffs.Add(new Puff(this.Add(ball, at + spread * 3, paint), paint, (towards + spread * 0.7f) * (4 + GD.Randf() * 9), size));
        }
    }

    public void Drift(Vector3 wind, float delta)
    {
        for (var i = puffs.Count - 1; i >= 0; i--)
        {
            var puff = puffs[i];
            puff.Age += delta;
            var t = puff.Age / Life;
            if (t >= 1)
            {
                puff.Node.QueueFree();
                puffs.RemoveAt(i);
                continue;
            }

            puff.Node.Position += (puff.Speed * (1 - t) * (1 - t) + wind * t) * delta;
            puff.Node.Scale = Vector3.One * (1.2f + 4.5f * Mathf.Sqrt(t)) * puff.Size;
            puff.Paint.AlbedoColor = puff.Paint.AlbedoColor with { A = 0.85f * (1 - t) };
        }
    }
}
