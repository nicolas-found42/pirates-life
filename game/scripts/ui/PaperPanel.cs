using Godot;

namespace OnTheAccount.Game;

/// <summary>Material variants rendered by <c>res://shaders/paper.gdshader</c>.</summary>
public enum PaperStyle
{
    /// <summary>Full bound ledger folio page with Blaeu atlas scale border, watermark and baroque brass clasps.</summary>
    Ledger = 0,
    /// <summary>Compact sea HUD slip with brass scale border and riveted brass corner mounts.</summary>
    Slip = 1,
    /// <summary>Sleek horizontal Admiralty dispatch strip with brass scroll end-caps.</summary>
    Dispatch = 2,
    /// <summary>Deep walnut-ink header plate with gilded edge hairline.</summary>
    Slate = 3,
}

/// <summary>
/// A <see cref="PanelContainer"/> backed by <c>paper.gdshader</c> tiling the seamless
/// MaterialCraft laid cotton rag texture in exact pixel space, crowned with top-layer
/// PhotoCraft chased-brass corner clasps, HUD corner brackets, or Admiralty dispatch finials.
/// </summary>
public partial class PaperPanel : PanelContainer
{
    private static readonly Shader PaperShader = GD.Load<Shader>("res://shaders/paper.gdshader");
    private static readonly ImageTexture WhitePixel = MakeWhitePixel();
    private static int nextSeed = 1;

    private readonly ShaderMaterial shaderMat;
    private readonly PaperStyle style;
    private readonly HardwareOverlay hardware;

    public PaperPanel(PaperStyle style = PaperStyle.Ledger, int padding = 16, float? seed = null)
    {
        this.style = style;
        var empty = new StyleBoxEmpty();
        switch (style)
        {
            case PaperStyle.Ledger:
                empty.ContentMarginLeft = padding + 28;
                empty.ContentMarginRight = padding + 24;
                empty.ContentMarginTop = padding + 14;
                empty.ContentMarginBottom = padding + 14;
                break;
            case PaperStyle.Dispatch:
                empty.ContentMarginLeft = padding + 24;
                empty.ContentMarginRight = padding + 24;
                empty.ContentMarginTop = padding + 8;
                empty.ContentMarginBottom = padding + 8;
                break;
            default:
                empty.ContentMarginLeft = padding + 16;
                empty.ContentMarginRight = padding + 16;
                empty.ContentMarginTop = padding + 13;
                empty.ContentMarginBottom = padding + 13;
                break;
        }
        AddThemeStyleboxOverride("panel", empty);

        shaderMat = new ShaderMaterial { Shader = PaperShader };
        shaderMat.SetShaderParameter("paper_tex", Art.Picture("ui/laid_paper.png"));
        shaderMat.SetShaderParameter("watermark_tex", Art.Picture("ui/watermark.png"));
        shaderMat.SetShaderParameter("variant", (int)style);
        shaderMat.SetShaderParameter("seed_offset", seed ?? (nextSeed++ * 1.37f % 29.0f));
        Material = shaderMat;

        // Node2D overlay is never resized by PanelContainer and draws chased brass hardware cleanly above content.
        hardware = new HardwareOverlay(this, style) { ZIndex = 2 };
        AddChild(hardware);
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
        hardware.QueueRedraw();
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

    private partial class HardwareOverlay(PaperPanel owner, PaperStyle style) : Node2D
    {
        public override void _Draw()
        {
            var sz = owner.Size;
            if (sz.X < 40 || sz.Y < 24) return;

            if (style == PaperStyle.Ledger)
            {
                var clasp = Art.Picture("ui/corner_ledger.png");
                var s = Math.Clamp(Math.Min(sz.X, sz.Y) * 0.11f, 34f, 48f);
                var ins = 13.5f;
                DrawCorner(clasp, new Vector2(ins, ins), 0f, s);
                DrawCorner(clasp, new Vector2(sz.X - ins, ins), Mathf.Pi * 0.5f, s);
                DrawCorner(clasp, new Vector2(sz.X - ins, sz.Y - ins), Mathf.Pi, s);
                DrawCorner(clasp, new Vector2(ins, sz.Y - ins), -Mathf.Pi * 0.5f, s);
            }
            else if (style == PaperStyle.Slip)
            {
                var bracket = Art.Picture("ui/corner_slip.png");
                var s = Math.Clamp(Math.Min(sz.X, sz.Y) * 0.16f, 18f, 24f);
                var ins = 9.5f;
                DrawCorner(bracket, new Vector2(ins, ins), 0f, s);
                DrawCorner(bracket, new Vector2(sz.X - ins, ins), Mathf.Pi * 0.5f, s);
                DrawCorner(bracket, new Vector2(sz.X - ins, sz.Y - ins), Mathf.Pi, s);
                DrawCorner(bracket, new Vector2(ins, sz.Y - ins), -Mathf.Pi * 0.5f, s);
            }
            else if (style == PaperStyle.Dispatch)
            {
                var finial = Art.Picture("ui/dispatch_finial.png");
                var fh = Math.Clamp(sz.Y - 14f, 22f, 42f);
                var fw = fh * (finial.GetWidth() / (float)finial.GetHeight());
                var y = (sz.Y - fh) * 0.5f;
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                DrawTextureRect(finial, new Rect2(6f, y, fw, fh), false);
                DrawSetTransform(new Vector2(sz.X - 6f, sz.Y * 0.5f), Mathf.Pi, Vector2.One);
                DrawTextureRect(finial, new Rect2(0f, -fh * 0.5f, fw, fh), false);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }

        private void DrawCorner(Texture2D tex, Vector2 pivot, float angle, float size)
        {
            DrawSetTransform(pivot, angle, Vector2.One);
            DrawTextureRect(tex, new Rect2(0f, 0f, size, size), false);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
