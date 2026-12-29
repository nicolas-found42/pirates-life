using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Flags, drawn in code. Each nation has its own pattern as well as its own colours, so nobody has to tell them
/// apart by colour alone.
/// </summary>
public static class Flags
{
    private const int Wide = 160, High = 96;
    private static readonly Dictionary<string, ImageTexture> Made = [];

    public static readonly Texture2D White = Make("white", (_, _) => new Color("fbf7ea"));

    /// <summary>Your own: a gold hourglass on black.</summary>
    public static readonly Texture2D Yours = Make("yours", (x, y) => Math.Abs(x) < 0.12f + Math.Abs(y) * 0.62f && Math.Abs(y) < 0.34f ? new Color("e8b23c") : new Color("1c1a1c"));

    /// <summary>The flag a ship is showing.</summary>
    public static Texture2D Of(Ensign flag) => flag.Kind switch { Colours.Own => Yours, Colours.Nation => Of(flag.Nation), Colours.Black => Of(Nation.Pirates), _ => Red };

    // The red flag has an arm with a cutlass, so it differs from the black one in more than colour.
    private static Texture2D Red => Make("red", (x, y) =>
        Math.Abs(y + 0.3f * x - 0.02f - 0.5f * x * x) < 0.05f && x is > -0.3f and < 0.52f || Math.Abs(x + 0.3f) < 0.035f && y is > -0.08f and < 0.3f || y is > 0.05f and < 0.17f && x is > -0.55f and < -0.3f
            ? Paper : new Color("a3221c"));

    public static Texture2D Of(Nation nation)
    {
        var clear = Options.Now.ClearFlags;
        return Make($"{nation}{clear}", nation switch
        {
            // An upright cross.
            Nation.England => (x, y) => Math.Abs(x) < 0.11f || Math.Abs(y) < 0.11f ? Colour(nation) : Paper,
            // A dark flag with a pale cross and lilies in the corners.
            Nation.France => (x, y) => Math.Abs(x) < 0.09f || Math.Abs(y) < 0.09f ? Paper : Math.Abs(Math.Abs(x) - 0.48f) + Math.Abs(Math.Abs(y) - 0.3f) < 0.1f ? new Color("f0cf5a") : Colour(nation),
            // A ragged slanting cross.
            Nation.Spain => (x, y) => Math.Abs(Math.Abs(x) * 0.6f - Math.Abs(y)) < (clear ? 0.12f : 0.075f) + 0.03f * Math.Sign(Math.Sin((x + y) * 40)) ? Colour(nation) : clear ? new Color("f5d76a") : Paper,
            Nation.Netherlands => (_, y) => y < -.16 ? new Color("c53a32") : y > .16 ? new Color("203872") : Paper,
            Nation.Kalinago => (x, y) => Math.Abs(x) + Math.Abs(y) < .32 ? Paper : Colour(nation),
            Nation.Miskitu => (x, y) => Math.Abs(y) < .12 ? Paper : Colour(nation),
            // A skull over crossed bones.
            _ => (x, y) => x * x * 1.3f + (y + 0.12f) * (y + 0.12f) < 0.05f && !(Math.Abs(Math.Abs(x) - 0.08f) < 0.045f && Math.Abs(y + 0.12f) < 0.05f)
                || y is > 0.08f and < 0.38f && Math.Abs(Math.Abs(x) * 0.42f - Math.Abs(y - 0.23f)) < 0.04f && Math.Abs(x) < 0.34f ? Paper : Colour(nation),
        });
    }

    private static readonly Color Paper = new("fbf7ea");

    /// <summary>Colour of a nation's flag, hull stripe and marks on the chart.</summary>
    public static Color Colour(Nation nation) => nation switch
    {
        Nation.Netherlands => new("c8661b"),
        Nation.Kalinago => new("24735d"),
        Nation.Miskitu => new("86446b"),
        _ => Options.Now.ClearFlags
        ? nation switch { Nation.England => new("d55e00"), Nation.France => new("0072b2"), Nation.Spain => new("7a3b8f"), _ => new("151515") }
        : nation switch { Nation.England => new("c03a2b"), Nation.France => new("27468f"), Nation.Spain => new("b8322a"), _ => new("1c1a1c") },
    };

    /// <summary>Colour of the stripe along a hull. Spain's is gold, so she isn't mistaken for England.</summary>
    public static Color Stripe(Nation nation) => nation == Nation.Spain ? new Color("e0a92e") : Colour(nation);

    /// <param name="paint">Colour at a point. Across runs from -0.83 to 0.83 and down from -0.5 to 0.5.</param>
    private static ImageTexture Make(string name, Func<float, float, Color> paint)
    {
        if (Made.TryGetValue(name, out var made)) return made;
        var image = Image.CreateEmpty(Wide, High, false, Image.Format.Rgba8);
        for (var y = 0; y < High; y++)
            for (var x = 0; x < Wide; x++)
            {
                var (u, v) = ((x + 0.5f) / Wide, (y + 0.5f) / High);
                var edge = x < 3 || y < 3 || x >= Wide - 3 || y >= High - 3;
                image.SetPixel(x, y, edge ? Ui.Ink : paint((u - 0.5f) * Wide / High, v - 0.5f));
            }

        image.GenerateMipmaps();
        return Made[name] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>A small flag for a list or a panel.</summary>
    public static TextureRect Icon(this Node parent, Texture2D flag, float height = 20)
    {
        var icon = new TextureRect
        {
            Texture = flag, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(height * Wide / High, height) * Ui.Scale, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(icon);
        return icon;
    }
}
