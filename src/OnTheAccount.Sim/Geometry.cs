using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

/// <summary>A point or direction on the sea, in metres. X is east and Z is south, matching Godot.</summary>
public readonly record struct Vec2(double X, double Z)
{
    [JsonIgnore] public double Length => Math.Sqrt(X * X + Z * Z);

    /// <summary>Compass bearing of this direction, in degrees clockwise from north.</summary>
    [JsonIgnore] public double Bearing => Angles.Wrap360(Math.Atan2(X, -Z) * 180 / Math.PI);

    public static Vec2 FromBearing(double degrees, double length = 1)
    {
        var a = degrees * Math.PI / 180;
        return new(Math.Sin(a) * length, -Math.Cos(a) * length);
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Z + b.Z);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Z - b.Z);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Z * s);
}

public static class Angles
{
    public static double Wrap360(double degrees)
    {
        // In the usual range a single subtraction gives the first remainder.
        // Keep the addition even for positive inputs: its rounding is part of replays.
        if (degrees < -360 || degrees >= 720) return (degrees % 360 + 360) % 360;
        var shifted = (degrees >= 360 ? degrees - 360 : degrees) + 360;
        return shifted >= 720 ? shifted - 720 : shifted >= 360 ? shifted - 360 : shifted;
    }

    /// <summary>Signed difference from -180 to 180. Positive is clockwise.</summary>
    public static double Wrap180(double degrees) => Wrap360(degrees + 180) - 180;

    /// <summary>Angle between two bearings, from 0 to 180.</summary>
    public static double Between(double a, double b) => Math.Abs(Wrap180(a - b));
}
