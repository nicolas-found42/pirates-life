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

    /// <summary>Your own: a gold hourglass on black (or user-imported custom flag artwork for UI-05).</summary>
    public static readonly Texture2D DefaultYours = Make("yours", (x, y) => Math.Abs(x) < 0.12f + Math.Abs(y) * 0.62f && Math.Abs(y) < 0.34f ? new Color("e8b23c") : new Color("1c1a1c"));
    public static Texture2D Yours => LoadCustomTexture(Options.Now.CustomFlagPath) ?? DefaultYours;
    public static Texture2D? CustomSail => LoadCustomTexture(Options.Now.CustomSailPath);

    public static string CustomArtDirectory => Path.Combine(DevCapture.Rehearsing
        ? DevCapture.Argument("saves") ?? Path.Combine(Path.GetTempPath(), "on-the-account-capture")
        : OS.GetUserDataDir(), "custom");

    private static readonly Dictionary<string, Texture2D?> CustomCache = [];

    public static string[] ListCustomImages()
    {
        if (!Directory.Exists(CustomArtDirectory)) return [];
        return Directory.EnumerateFiles(CustomArtDirectory)
            .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static Texture2D? LoadCustomTexture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (CustomCache.TryGetValue(path, out var cached)) return cached;
        return CustomCache[path] = ReadTexture(path);
    }

    public static Texture2D? ReadTexture(string? path)
    {
        if (!File.Exists(path)) return null;
        using var image = new Image();
        // The generic image loader does not dispatch DDS files in the macOS template.
        var status = Path.GetExtension(path).Equals(".dds", StringComparison.OrdinalIgnoreCase)
            ? image.LoadDdsFromBuffer(Godot.FileAccess.GetFileAsBytes(path)) : image.Load(path);
        if (status != Error.Ok || image.IsEmpty()) return null;
        if (image.IsCompressed() && image.Decompress() != Error.Ok) return null;
        if (!image.HasMipmaps()) image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public static void ClearCustomCache() => CustomCache.Clear();

    /// <summary>Creates a sample custom PNG flag and sail crest in the user custom folder for immediate preview (UI-05).</summary>
    public static (string FlagPath, string SailPath) CreateSampleCustomArt()
    {
        Directory.CreateDirectory(CustomArtDirectory);
        var flagPath = Path.Combine(CustomArtDirectory, "crimson-compass-flag.png");
        var sailPath = Path.Combine(CustomArtDirectory, "golden-sun-sail.png");
        if (!File.Exists(flagPath))
        {
            var img = Image.CreateEmpty(Wide, High, false, Image.Format.Rgba8);
            for (var y = 0; y < High; y++)
                for (var x = 0; x < Wide; x++)
                {
                    var (u, v) = ((x + 0.5f) / Wide - 0.5f, (y + 0.5f) / High - 0.5f);
                    var star = Math.Abs(u) < 0.05f && Math.Abs(v) < 0.36f || Math.Abs(v) < 0.06f && Math.Abs(u) < 0.25f
                        || Math.Abs(Math.Abs(u) - Math.Abs(v)) < 0.04f && Math.Abs(u) < 0.22f;
                    img.SetPixel(x, y, star ? new Color("f0cf5a") : new Color("7c1d18"));
                }
            img.SavePng(flagPath);
        }
        if (!File.Exists(sailPath))
        {
            var img = Image.CreateEmpty(128, 128, false, Image.Format.Rgba8);
            for (var y = 0; y < 128; y++)
                for (var x = 0; x < 128; x++)
                {
                    var (u, v) = ((x + 0.5f) / 128f - 0.5f, (y + 0.5f) / 128f - 0.5f);
                    var r = MathF.Sqrt(u * u + v * v);
                    var emblem = r < 0.24f || (r < 0.38f && MathF.Abs(MathF.Sin(MathF.Atan2(v, u) * 6)) > 0.72f);
                    img.SetPixel(x, y, emblem ? new Color("8d241c") : new Color("f5ead2"));
                }
            img.SavePng(sailPath);
        }
        return (flagPath, sailPath);
    }

    /// <summary>The flag a ship is showing.</summary>
    public static Texture2D Of(Ensign flag) => flag.Kind switch { Colours.Own => Yours, Colours.Nation => Of(flag.Nation), Colours.Black => Of(Nation.Pirates), _ => Red };

    // A plain dagger, so the red flag differs from the black one in more than colour.
    private static Texture2D Red => Make("red", (x, y) =>
        x is > -0.25f and < 0.6f && Math.Abs(y) < 0.085f * Math.Min(1, (0.6f - x) * 3.5f) || Math.Abs(x + 0.27f) < 0.045f && Math.Abs(y) < 0.24f || x is > -0.58f and < -0.25f && Math.Abs(y) < 0.05f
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
