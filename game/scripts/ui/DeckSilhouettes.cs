using Godot;

namespace OnTheAccount.Game;

/// <summary>Two ships and their crews as flat shapes against an evening sky. Placeholder art for boarding.</summary>
public partial class DeckSilhouettes : Control
{
    private static readonly Color Dark = new("1d2b33"), Mine = new("a8472c"), Theirs = new("5a4a78");

    private sealed class Man(bool mine)
    {
        public readonly bool Mine = mine;
        public Vector2 At, To;
        public float Fallen;
        public bool Down;
    }

    /// <summary>Height of the decks, above the panel of choices.</summary>
    private const float DeckLine = 0.42f, SeaLine = 0.5f;

    private readonly List<Man> men = [];
    private float clock, gap = 1, gapTo = 1;
    private int across;

    public DeckSilhouettes() => MouseFilter = MouseFilterEnum.Ignore;

    public void Begin(int mine, int theirs)
    {
        men.Clear();
        for (var i = 0; i < mine; i++) men.Add(new Man(true));
        for (var i = 0; i < theirs; i++) men.Add(new Man(false));
        (gap, gapTo, across) = (1, 1, 0);
        Place(snap: true);
    }

    /// <param name="touching">Whether the ships are grappled together.</param>
    public void Show(int crossed, int reserve, int theirs, bool touching)
    {
        gapTo = touching ? 0 : 1;
        across = crossed;
        Drop(true, crossed + reserve);
        Drop(false, theirs);
        Place(snap: false);
    }

    private void Drop(bool mine, int left)
    {
        // The men in front, already across, fall first.
        var standing = men.Where(m => m.Mine == mine && !m.Down).ToList();
        foreach (var man in standing.Take(standing.Count - left)) man.Down = true;
    }

    private Vector2 Deck(bool hers, float along)
    {
        var length = Size.X * 0.36f;
        var middle = Size.X * 0.5f + (hers ? 1 : -1) * (length * 0.5f + 12 + gapTo * Size.X * 0.05f);
        return new Vector2(middle + (along - 0.5f) * length * 0.86f, Size.Y * DeckLine);
    }

    private void Place(bool snap)
    {
        var mine = men.Where(m => m is { Mine: true, Down: false }).ToArray();
        var theirs = men.Where(m => m is { Mine: false, Down: false }).ToArray();
        void Line(Man[] who, bool hers, float from, float to)
        {
            for (var i = 0; i < who.Length; i++)
            {
                who[i].To = Deck(hers, Mathf.Lerp(from, to, (i + 0.5f) / who.Length)) + new Vector2(0, i % 2 == 0 ? 0 : -7);
                if (snap) who[i].At = who[i].To;
            }
        }

        Line(mine.Take(across).ToArray(), true, 0.02f, 0.46f);
        Line(mine.Skip(across).Reverse().ToArray(), false, 0.1f, 0.95f);
        Line(theirs, true, across > 0 ? 0.5f : 0.08f, 0.96f);
    }

    public override void _Process(double delta)
    {
        clock += (float)delta;
        var ease = 1 - Mathf.Exp(-(float)delta * 3.2f);
        gap = Mathf.Lerp(gap, gapTo, ease);
        foreach (var man in men)
        {
            man.At = man.At.Lerp(man.To, ease);
            if (man.Down) man.Fallen = Mathf.Min(1, man.Fallen + (float)delta * 1.6f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        var sky = new[] { new Color("f3c98b"), new Color("f3c98b"), new Color("e58f63"), new Color("e58f63") };
        DrawPolygon([Vector2.Zero, new(Size.X, 0), new(Size.X, Size.Y * SeaLine), new(0, Size.Y * SeaLine)], sky);
        DrawCircle(new Vector2(Size.X * 0.5f, Size.Y * (SeaLine - 0.03f)), Size.Y * 0.13f, new Color("fbe3b0"));
        DrawRect(new Rect2(0, Size.Y * SeaLine, Size.X, Size.Y * (1 - SeaLine)), new Color("2f5d6b"));

        var length = Size.X * 0.36f;
        var apart = length * 0.5f + 12 + gap * Size.X * 0.05f;
        Ship(new Vector2(Size.X * 0.5f - apart, Size.Y * DeckLine), length, bowAt: 1, masts: 1);
        Ship(new Vector2(Size.X * 0.5f + apart, Size.Y * DeckLine), length, bowAt: 1, masts: 3);
        foreach (var man in men) Figure(man);
        for (var i = 0; i < 9; i++)
        {
            var y = Size.Y * (SeaLine + 0.03f + i * 0.05f);
            DrawLine(new Vector2((i * 211 + clock * 14) % Size.X, y), new Vector2((i * 211 + clock * 14) % Size.X + 90, y), new Color(1, 1, 1, 0.13f), 3);
        }
    }

    private void Ship(Vector2 deck, float length, int bowAt, int masts)
    {
        var bob = new Vector2(0, Mathf.Sin(clock * 0.9f + deck.X) * 2);
        deck += bob + new Vector2(0, 4);
        var half = length / 2;
        DrawColoredPolygon(
        [
            deck + new Vector2(-half, -22), deck + new Vector2(-half * 0.72f, -20), deck + new Vector2(-half * 0.70f, 0),
            deck + new Vector2(half * 0.80f, 0), deck + new Vector2(half * 1.02f, -14), deck + new Vector2(half * 0.82f, Size.Y * 0.13f), deck + new Vector2(-half * 0.92f, Size.Y * 0.13f),
        ], Dark);
        DrawLine(deck + new Vector2(half * 0.9f * bowAt, -8), deck + new Vector2(half * 1.2f * bowAt, -46), Dark, 5);
        for (var m = 0; m < masts; m++)
        {
            var x = masts == 1 ? 0.05f : (m - 1) * 0.52f;
            var foot = deck + new Vector2(half * x, 0);
            var top = Size.Y * (m == 1 || masts == 1 ? 0.38f : 0.32f);
            DrawLine(foot, foot - new Vector2(0, top), Dark, 7);
            for (var s = 0; s < 3; s++)
            {
                var wide = half * (masts == 1 ? 0.5f : 0.24f) * (1 - s * 0.18f);
                var y = top * (0.42f + s * 0.24f);
                DrawColoredPolygon([foot + new Vector2(-wide, -y - top * 0.17f), foot + new Vector2(wide, -y - top * 0.17f), foot + new Vector2(wide * 1.1f, -y), foot + new Vector2(-wide * 1.1f, -y)], new Color(Dark, 0.72f));
            }
        }
    }

    private void Figure(Man man)
    {
        var colour = man.Mine ? Mine : Theirs;
        if (man.Down) colour = new Color(colour, 1 - man.Fallen);
        if (colour.A <= 0) return;
        var busy = across > 0 ? 1 : 0.25f;
        var sway = Mathf.Sin(clock * 7 * busy + man.To.X) * 2.5f * busy;
        var foot = man.At + new Vector2(0, man.Fallen * 14);
        var face = man.Mine ? 1 : -1;
        DrawColoredPolygon([foot + new Vector2(-4, 0), foot + new Vector2(4, 0), foot + new Vector2(5 + sway * 0.4f, -17), foot + new Vector2(-5 + sway * 0.4f, -17)], colour);
        DrawCircle(foot + new Vector2(sway * 0.5f, -22), 4.5f, colour);
        DrawLine(foot + new Vector2(sway * 0.4f + face * 4, -13), foot + new Vector2(face * 13 + sway, -22 - sway), Dark, 2);
    }
}
