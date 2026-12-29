using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A high overhead chart of the party's routes. Only surveyed landmarks are annotated.</summary>
internal partial class ExpeditionView(TreasureHunt hunt) : Control
{
    private static readonly Color Trim = new("9e825a");
    private static readonly Color Sea = new("d6e5db");
    private static readonly Color Sand = new("ebdbae");
    private static readonly Color Forest = new("b8c09a");
    private static readonly Color Leaf = new("78875e");
    private static readonly Color Water = new("a0bcb1");
    private static readonly Color Coast = new("98865e");
    private static readonly Color Trail = new("9b7959");
    private static readonly Color Selected = new("9e3b2b");
    private static readonly Vector2 Beach = new(395, 716);
    private static readonly Vector2[] Shoreline =
    [
        new(75, 673), new(130, 622), new(109, 556), new(121, 478), new(79, 410),
        new(111, 369), new(92, 300), new(121, 192), new(180, 124), new(242, 116),
        new(322, 83), new(385, 106), new(463, 96), new(520, 118), new(601, 99),
        new(688, 136), new(713, 218), new(680, 274), new(744, 339), new(716, 411),
        new(675, 451), new(691, 518), new(662, 566), new(680, 625), new(615, 652),
        new(552, 709), new(466, 734), new(393, 744), new(290, 723), new(224, 677),
        new(140, 696), new(93, 698),
    ];

    private IReadOnlyList<ExpeditionRoute> routes = [];
    private int selected = -1;

    public void ShowRoutes(IReadOnlyList<ExpeditionRoute> shown)
    {
        routes = shown;
        selected = -1;
        QueueRedraw();
    }

    public void Point(int route)
    {
        selected = route;
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    private static Vector2 Station(int leg, int route) => new(201 + 194 * route, 534 - leg * 160 + (route == 1 ? -24 : 16));

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ui.Paper);
        var scale = Mathf.Min(Size.X / 800, Size.Y / 900);
        DrawSetTransform((Size - new Vector2(800, 900) * scale) * .5f, 0, new Vector2(scale, scale));
        DrawRect(new Rect2(8, 8, 784, 884), Trim, false, 1.4f);
        DrawRect(new Rect2(14, 14, 772, 872), Trim, false, .5f);
        DrawString(Ui.Heading, new Vector2(32, 53), "The shore party", fontSize: 32, modulate: Ui.Ink);
        DrawRect(new Rect2(30, 76, 740, 732), Sea);
        DrawGround();
        DrawRoutes();
        DrawNotes();
    }

    private void DrawGround()
    {
        var random = new Random(unchecked((int)hunt.Seed));
        // Jitter the coast between expeditions while keeping the three stages navigable on the sheet.
        var coast = Shoreline.Select(p => p + new Vector2(random.Next(-8, 9), random.Next(-7, 8))).ToArray();
        var centre = new Vector2(400, 398);
        DrawColoredPolygon(coast.Select(point => point.Lerp(centre, -.025f)).ToArray(), new Color("c3d9cd"));
        DrawColoredPolygon(coast, Sand);
        DrawPolyline([..coast, coast[0]], Coast, 1.6f, true);
        var inland = coast.Select(point => point.Lerp(centre, .13f)).ToArray();
        DrawColoredPolygon(inland, Forest);
        DrawPolyline([..inland, inland[0]], new Color("9fac82"), 1, true);

        for (int i = 0; i < 155; i++)
        {
            var at = new Vector2(random.Next(92, 735), random.Next(121, 769));
            if (Geometry2D.IsPointInPolygon(at, inland))
            {
                var height = random.Next(3, 9);
                DrawPolyline([at + new Vector2(-height, 2), at + new Vector2(-2, -height), at + new Vector2(2, -height - 1), at + new Vector2(height, 2)],
                    Leaf with { A = .36f }, 1.3f, true);
            }
            else if (!Geometry2D.IsPointInPolygon(at, coast))
            {
                DrawPolyline([at, at + new Vector2(7, -2), at + new Vector2(15, 0)], Water, 1, true);
            }
        }

        var river = new Vector2[] { new(90, 387), new(153, 376), new(220, 396), new(271, 389), new(344, 351),
            new(400, 358), new(473, 377), new(529, 400), new(598, 394), new(652, 375), new(734, 348) };
        DrawPolyline(river, new Color("819f8b"), 19, true);
        DrawPolyline(river, Water, 15, true);
        DrawPolyline(river.Select(point => point + new Vector2(0, -2)).ToArray(), new Color("ccddc6"), 1.5f, true);
    }

    private void DrawRoutes()
    {
        var leg = hunt.Expedition.Leg;
        var at = Beach;
        DrawString(Ui.Body, Beach + new Vector2(-65, 43), "Landing beach", fontSize: 18, modulate: Ui.Ink);
        for (var walked = 0; walked < leg; walked++)
        {
            if (Career.ExpeditionRouteTaken(hunt, walked) is not { } route) break;
            var reached = Station(walked, route);
            DrawTrail(at, reached, Leaf, 4, false);
            DrawCircle(reached, 5, Leaf, true, -1, true);
            at = reached;
        }

        foreach (var route in routes.Where(r => r.Index != selected))
            DrawChoice(at, leg, route, false);
        foreach (var route in routes.Where(r => r.Index == selected))
            DrawChoice(at, leg, route, true);

        DrawCircle(at, 19, Ui.Paper, true, -1, true);
        DrawCircle(at, 15, Selected, true, -1, true);
        DrawCircle(at + new Vector2(0, -4), 3.1f, Ui.Paper, true, -1, true);
        DrawLine(at + new Vector2(0, 0), at + new Vector2(0, 8), Ui.Paper, 3, true);
        DrawLine(at + new Vector2(-5, 2), at + new Vector2(5, 2), Ui.Paper, 2, true);
    }

    private void DrawChoice(Vector2 at, int leg, ExpeditionRoute route, bool focus)
    {
        var end = Station(leg, route.Index);
        var colour = route.Searched ? Trail with { A = .5f } : focus ? Selected : Trail;
        DrawTrail(at, end, colour, focus ? 3.3f : 2.2f, true);
        DrawCircle(end, focus ? 21 : 17, Ui.Paper, true, -1, true);
        DrawCircle(end, focus ? 21 : 17, colour, false, 1.8f, true);

        if (route.Searched)
        {
            DrawLine(end + new Vector2(-7, -7), end + new Vector2(7, 7), colour, 2, true);
            DrawLine(end + new Vector2(7, -7), end + new Vector2(-7, 7), colour, 2, true);
        }
        else DrawLandmark(end, route.Landmark, colour);

        const int points = 18;
        var length = Ui.Body.GetStringSize(route.Name, fontSize: points).X;
        DrawRect(new Rect2(end + new Vector2(-length / 2 - 6, 25), new Vector2(length + 12, 27)), Ui.Paper);
        DrawString(Ui.Body, end + new Vector2(-length / 2, 45), route.Name, fontSize: points, modulate: focus ? Selected : Ui.Ink);
    }

    private void DrawLandmark(Vector2 at, ExpeditionLandmark landmark, Color ink)
    {
        switch (landmark)
        {
            case ExpeditionLandmark.FigTree:
            case ExpeditionLandmark.FallenPalm:
            case ExpeditionLandmark.ReedFord:
                DrawLine(at + new Vector2(0, 9), at + new Vector2(0, -5), ink, 2, true);
                DrawPolyline([at + new Vector2(-8, -2), at + new Vector2(0, -8), at + new Vector2(8, -2)], ink, 2, true);
                break;
            case ExpeditionLandmark.BrokenWell:
                DrawArc(at, 7, 0, Mathf.Tau, 24, ink, 2, true);
                break;
            case ExpeditionLandmark.StoneBridge:
                DrawArc(at + new Vector2(0, 5), 9, Mathf.Pi, Mathf.Tau, 16, ink, 2, true);
                DrawLine(at + new Vector2(-11, 7), at + new Vector2(11, 7), ink, 2, true);
                break;
            case ExpeditionLandmark.LimeKiln:
                DrawPolyline([at + new Vector2(-10, 8), at + new Vector2(-6, -7), at + new Vector2(6, -7), at + new Vector2(10, 8), at + new Vector2(-10, 8)], ink, 2, true);
                break;
            default:
                DrawPolyline([at + new Vector2(-10, 6), at + new Vector2(-5, -6), at, at + new Vector2(5, -7), at + new Vector2(10, 6), at + new Vector2(-10, 6)], ink, 2, true);
                break;
        }
    }

    private void DrawTrail(Vector2 a, Vector2 b, Color colour, float width, bool dashed)
    {
        var bend = new Vector2(Mathf.Lerp(a.X, b.X, .68f), Mathf.Lerp(a.Y, b.Y, .51f));
        if (dashed)
        {
            DrawDashedLine(a, bend, colour, width, 6);
            DrawDashedLine(bend, b, colour, width, 6);
        }
        else DrawPolyline([a, bend, b], colour, width, true);
    }

    private void DrawNotes()
    {
        var compass = new Vector2(712, 133);
        DrawString(Ui.Heading, compass + new Vector2(-6, -17), "N", fontSize: 18, modulate: Ui.Ink);
        DrawPolygon([compass + new Vector2(0, -8), compass + new Vector2(-6, 20), compass + new Vector2(0, 14), compass + new Vector2(6, 20)], [Ui.Ink]);
        DrawLine(new Vector2(31, 823), new Vector2(769, 823), Trim, 1, true);
        DrawCircle(new Vector2(56, 853), 7, Selected, true, -1, true);
        DrawString(Ui.Body, new Vector2(77, 859), "Shore party", fontSize: 17, modulate: Ui.Ink);
        DrawLine(new Vector2(252, 853), new Vector2(289, 853), Leaf, 3, true);
        DrawString(Ui.Body, new Vector2(304, 859), "Route taken", fontSize: 17, modulate: Ui.Ink);
        DrawDashedLine(new Vector2(477, 853), new Vector2(514, 853), Trail, 2, 6);
        DrawString(Ui.Body, new Vector2(529, 859), "Trail to check", fontSize: 17, modulate: Ui.Ink);
    }
}
