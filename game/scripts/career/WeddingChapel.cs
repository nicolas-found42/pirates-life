using Godot;

namespace OnTheAccount.Game;

/// <summary>A hand-drawn chapel register composition shared by the wedding and its replay.</summary>
public partial class WeddingChapel : Control
{
    public override void _Notification(int what)
    {
        if (what == NotificationResized) QueueRedraw();
    }

    public override void _Draw()
    {
        var floor = new Color("203c43");
        var gilt = new Color("c9a964");
        var paper = new Color("ede1bf");
        var wash = new Color("69817a");
        var archSpan = Size.Y * .72f;
        var center = Size.X * .5f;
        var baseY = Size.Y * .86f;
        var spring = Size.Y * .50f;
        DrawRect(new Rect2(Vector2.Zero, Size), floor);
        DrawLine(new Vector2(14, baseY), new Vector2(Size.X - 14, baseY), gilt, 1.2f, true);

        foreach (float step in new[] { -1f, 0, 1 })
        {
            var radius = archSpan * (step == 0 ? .42f : .31f);
            var x = center + step * archSpan * .83f;
            DrawArc(new Vector2(x, spring), radius, Mathf.Pi, Mathf.Tau, 36, gilt, 1.8f, true);
            DrawLine(new Vector2(x - radius, spring), new Vector2(x - radius, baseY), gilt, 1.8f, true);
            DrawLine(new Vector2(x + radius, spring), new Vector2(x + radius, baseY), gilt, 1.8f, true);
            DrawArc(new Vector2(x, spring), radius - 6, Mathf.Pi, Mathf.Tau, 32, wash, 1.25f, true);
        }

        var cx = center;
        var cy = Size.Y * .43f;
        var ring = Size.Y * .13f;
        DrawArc(new Vector2(cx - ring * .59f, cy), ring, 0, Mathf.Tau, 36, gilt, 2.2f, true);
        DrawArc(new Vector2(cx + ring * .59f, cy), ring, 0, Mathf.Tau, 36, paper, 2, true);
        DrawLine(new Vector2(cx - archSpan * .32f, baseY - 6), new Vector2(cx + archSpan * .32f, baseY - 6), paper, 1, true);
    }
}
