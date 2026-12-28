using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Where things sit in the 3D scene. The swell is for looks and never reaches the rules.</summary>
public static class Swell
{
    /// <summary>Keep in step with swell() in sea.gdshader.</summary>
    public static float HeightAt(float x, float z, float clock, float height) =>
        (Mathf.Sin(x * 0.031f + clock * 0.9f) * 0.6f + Mathf.Sin(z * 0.043f - clock * 1.1f + x * 0.017f) * 0.4f) * height;

    public static Vector3 ToScene(this Vec2 point, float y = 0) => new((float)point.X, y, (float)point.Z);
}
