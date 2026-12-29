using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public static class CaptainPortrait
{
    public const int Count = 3;

    public static string Name(int portrait) => portrait switch
    {
        1 => "Headscarf",
        2 => "Watch cap",
        _ => "Cocked hat",
    };

    public static string Key(CaptainProfile profile)
    {
        var sitter = profile.Gender == Gender.Woman ? "woman" : "man";
        return $"career_{sitter}_{Math.Clamp(profile.Portrait, 0, Count - 1)}";
    }

    public static Texture2D Texture(CaptainProfile profile) => Art.Picture($"portraits/{Key(profile)}.png");
}
