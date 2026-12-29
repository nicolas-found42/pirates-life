using Godot;

namespace OnTheAccount.Game;

/// <summary>Material variants rendered by <c>res://shaders/paper.gdshader</c>.</summary>
public enum PaperStyle
{
    /// <summary>Full bound ledger folio page with subtle spine shadow and double ink rules.</summary>
    Ledger = 0,
    /// <summary>Compact sea HUD slip with crisp brass-and-ink rules and corner pips.</summary>
    Slip = 1,
    /// <summary>Sleek horizontal dispatch strip for alerts, prompts, and banners.</summary>
    Dispatch = 2,
    /// <summary>Deep walnut-ink header plate with brass edge hairline.</summary>
    Slate = 3,
}

/// <summary>
/// A <see cref="PanelContainer"/> backed by <c>paper.gdshader</c> tiling the seamless
/// MaterialCraft laid cotton rag texture in exact pixel space — zero 9-patch seams at any size.
/// </summary>
public partial class PaperPanel : PanelContainer
{
    private static readonly Shader PaperShader = GD.Load<Shader>("res://shaders/paper.gdshader");
    private static readonly ImageTexture WhitePixel = MakeWhitePixel();
    private static int nextSeed = 1;

    private readonly ShaderMaterial shaderMat;
    private readonly PaperStyle style;

    public PaperPanel(PaperStyle style = PaperStyle.Ledger, int padding = 16, float? seed = null)
    {
        this.style = style;
        var empty = new StyleBoxEmpty();
        switch (style)
        {
            case PaperStyle.Ledger:
                empty.ContentMarginLeft = padding + 26;
                empty.ContentMarginRight = padding + 22;
                empty.ContentMarginTop = padding + 10;
                empty.ContentMarginBottom = padding + 10;
                break;
            case PaperStyle.Dispatch:
                empty.ContentMarginLeft = padding + 16;
                empty.ContentMarginRight = padding + 16;
                empty.ContentMarginTop = padding + 6;
                empty.ContentMarginBottom = padding + 6;
                break;
            default:
                empty.ContentMarginLeft = padding + 14;
                empty.ContentMarginRight = padding + 14;
                empty.ContentMarginTop = padding + 11;
                empty.ContentMarginBottom = padding + 11;
                break;
        }
        AddThemeStyleboxOverride("panel", empty);

        shaderMat = new ShaderMaterial { Shader = PaperShader };
        shaderMat.SetShaderParameter("paper_tex", Art.Picture("ui/laid_paper.png"));
        shaderMat.SetShaderParameter("variant", (int)style);
        shaderMat.SetShaderParameter("seed_offset", seed ?? (nextSeed++ * 1.37f % 29.0f));
        Material = shaderMat;
        Resized += SyncSize;
    }

    public override void _Ready()
    {
        base._Ready();
        SyncSize();
    }

    private void SyncSize()
    {
        shaderMat.SetShaderParameter("rect_size", Size);
        QueueRedraw();
    }

    public override void _Draw()
    {
        shaderMat.SetShaderParameter("rect_size", Size);
        DrawTextureRect(WhitePixel, new Rect2(Vector2.Zero, Size), false);
    }

    private static ImageTexture MakeWhitePixel()
    {
        var img = Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
        img.Fill(Colors.White);
        return ImageTexture.CreateFromImage(img);
    }
}
