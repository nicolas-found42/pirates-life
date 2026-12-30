using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The chart: coasts, shallows, towns, where you are and what you can see. Choosing a place sets a course for it.</summary>
public partial class ChartSheet(CareerStage stage, Rival? reportedRival = null, string? destination = null, BarmaidLead? sighting = null) : CareerSheet(stage)
{
    private readonly ChartFilterState filters = new();
    private ChartView view = null!;

    private bool landmarks;
    private Button? openingChoice;

    protected override string Title => landmarks ? "Landmarks" : "Chart";
    protected override string Subtitle => landmarks ? "Clues, settlements and reefs by distance from you." : $"{Career.Date:d MMMM yyyy}. Wind from the {CareerStage.Compass(Career.World.Wind.From)}.";
    protected override (float Left, float Right) Place => (0.71f, 0.99f);
    protected override bool Widens => false;

    public static double Days(Career career, string place) => career.PassageDays(place);

    public static string TravelTime(Career career, string place)
    {
        var days = Math.Round(Days(career, place));
        return days switch { < 1 => "under a day", 1 => "1 day", _ => $"{days:0} days" };
    }

    protected override void Decorate()
    {
        view = new ChartView(Stage, filters) { AnchorRight = 0.7f, AnchorBottom = 1 };
        AddChild(view);
        Stage.Learn("chart");
    }

    protected override void Fill()
    {
        ports.Clear();
        openingChoice = null;
        var chart = Career.Rules.Chart;
        if (landmarks)
        {
            foreach (var (key, mark) in chart.Marks
                .Where(m => !Career.IsInactiveMinorLandmark(m.Key, m.Value) &&
                    (Career.ActiveSettlement(m.Key) is { } s ? Career.HasSettlementOnChart(s) : Career.HasLandmarkOnChart(m.Value)))
                .OrderBy(m => (m.Value.Spot() - Career.Player.Position).Length))
            {
                var near = chart.Map.Harbours.MinBy(h => (h.Value.Town() - mark.Spot()).Length).Key;
                var direction = CareerStage.Compass((mark.Spot() - chart.Map.Harbours[near].Town()).Bearing);
                var kindTag = Career.ActiveSettlement(key) is { } active ? $"{Career.SettlementRoleTitle(active.Kind)} {active.Leader} · " : "";
                var service = Career.ActiveSettlement(key) is { } servicePort
                    ? $" · {(Career.HasSettlementYard(servicePort) ? "yard, " : "")}{(Career.HasSettlementCannon(servicePort) ? "cannon counter, " : "")}trade"
                    : "";
                var entry = Choice($"{mark.Name}\n{kindTag}{direction} of {Career.PlaceName(near)}{service}", () => Steer(key));
                entry.FocusEntered += () => view.Point(mark, near, key);
                entry.MouseEntered += () => view.Point(mark, near, key);
                ports.Add(entry);
            }
            if (Career.Tier(Gear.Rutter) > 0)
                Write("Your rutter charts settlements beyond the lookout.", 15, Ui.Faded);
            Foot.Say("[detail]  ports     Enter  course     [ ]  page", "[detail]  ports    {A}  course    {L1} {R1}  page");
            return;
        }
        Section($"View & overlays · {filters.Zoom:0.0}×");
        var zoomRow = Row(6);
        var zoomOut = CompactButton(zoomRow, "Zoom −", () =>
        {
            filters.ZoomBy(0.75);
            view.QueueRedraw();
            Refresh();
        });
        var zoomIn = CompactButton(zoomRow, "Zoom +", () =>
        {
            filters.ZoomBy(1.35);
            view.QueueRedraw();
            Refresh();
        });
        var zoomReset = CompactButton(zoomRow, "Reset", () =>
        {
            filters.ResetView();
            view.QueueRedraw();
            Refresh();
        });
        LinkHorizontal(zoomOut, zoomIn, zoomReset);
        var layerRow1 = Row(6);
        var eventsBtn = ToggleChip(layerRow1, "Events", filters.Events, () =>
        {
            filters.Events = !filters.Events;
            view.QueueRedraw();
            Refresh();
        });
        var romanceBtn = ToggleChip(layerRow1, "Romance", filters.Romance, () =>
        {
            filters.Romance = !filters.Romance;
            view.QueueRedraw();
            Refresh();
        });
        LinkHorizontal(eventsBtn, romanceBtn);
        var layerRow2 = Row(6);
        var soldiersBtn = ToggleChip(layerRow2, "Soldiers", filters.Soldiers, () =>
        {
            filters.Soldiers = !filters.Soldiers;
            view.QueueRedraw();
            Refresh();
        });
        var wealthBtn = ToggleChip(layerRow2, "Wealth", filters.Wealth, () =>
        {
            filters.Wealth = !filters.Wealth;
            view.QueueRedraw();
            Refresh();
        });
        LinkHorizontal(soldiersBtn, wealthBtn);
        Write(filters.LayerLegend, 13, Ui.Faded);
        Rule();
        if (destination is not null && Career.IsActivePort(destination) && chart.Map.Harbours.TryGetValue(destination, out var requested))
            openingChoice = AddHarbour(destination, requested.Name);
        if (destination is not null && chart.Marks.ContainsKey(destination))
            openingChoice = AddSite(destination, Career.PlaceName(destination));
        if (destination is not null && chart.Map.Passages.ContainsKey(destination))
            openingChoice = AddPassage(destination);
        var returnGuides = destination is null && Career.State.Difficulty == Difficulty.Landsman && Career.IsFarAtSea
            ? Career.OpenWaterReturnCourses(5) : [];
        if (returnGuides.Count > 0)
        {
            Section("Open-water return courses");
            Write("Nearest active harbours by sailing distance. Pick one or keep sailing freely.", 14, Ui.Faded);
            foreach (var guide in returnGuides)
            {
                var btn = AddHarbour(guide.Harbour, chart.Map.Harbours[guide.Harbour].Name);
                openingChoice ??= btn;
            }
            Rule();
        }
        if (Career.HomeCove is { } home && home.Mark != destination)
            AddSite(home.Mark, Career.Raid is null ? home.Name : $"{home.Name} · Raid approaching");
        foreach (var hunt in Career.TreasureCourses.Where(h => h.Mark != destination))
            AddSite(hunt.Mark, hunt.Title);
        foreach (var city in Career.LostCityCourses.Where(c => c.Mark != destination))
            AddSite(city.Mark, $"Lost city · {city.Name}");
        foreach (var lead in PursuitLead.Reports(Career))
        {
            var here = Career.State.InPort == lead.Harbour;
            var line = here && lead.Sighting is not null && lead.To == lead.Harbour
                ? "Inbound here. Make sail to meet her."
                : here ? "You are at the nearest harbour." : $"Set course for {Career.PlaceName(lead.Harbour)}";
            var choice = Choice($"□ {lead.Vessel.Name} · {lead.Title}\n{Career.PlaceName(lead.From)} → {Career.PlaceName(lead.To)} (reported)\n{line}", () =>
            {
                if (here) Say(Reply.Yes(line), "page");
                else Steer(lead.Harbour);
            });
            if (sighting is not null && lead.Sighting == sighting) openingChoice = choice;
            void Show() => view.Point(lead);
            choice.FocusEntered += Show;
            choice.MouseEntered += Show;
            ports.Add(choice);
        }
        foreach (var cruise in Career.State.Cruises)
        {
            var to = Career.CruiseLandfall(cruise);
            var order = Choice($"◆ {cruise.Prize.Name} · {cruise.Task}\n{Career.CruiseReport(cruise)}\nSet course for {Career.PlaceName(to)}", () => Steer(to));
            void Show() => view.Point(cruise, to);
            order.FocusEntered += Show;
            order.MouseEntered += Show;
            ports.Add(order);
        }
        foreach (var report in RivalsLedger.ChartReports(Career, reportedRival).OrderBy(r => r.Captain != reportedRival))
        {
            var target = report.Destination ?? report.Harbour;
            var here = Career.State.InPort == target;
            var course = here ? "You are at the reported destination."
                : report.Destination is { } dest ? $"Set course for reported destination: {Career.PlaceName(dest)}"
                : $"Set course for {Career.PlaceName(report.Harbour)}";
            var lead = Choice($"◇ {report.Name}\n{report.Line}\n{course}", () =>
            {
                if (here) Say(Reply.Yes(course), "page");
                else Steer(target);
            });
            void Show() => view.Point(report);
            lead.FocusEntered += Show;
            lead.MouseEntered += Show;
            ports.Add(lead);
            if (report.Captain == reportedRival) openingChoice = lead;
        }
        foreach (var vessel in Career.State.Vessels)
        {
            if (vessel.Dispatch is not { SourceMark: { } source } mail ||
                Career.ActiveSettlement(source) is not { Discovered: true } patron ||
                mail.Purpose is Consignment.None or Consignment.Governor or Consignment.Settlers) continue;
            var target = mail.LocalApproach && mail.TargetMark is { } mark ? mark : mail.Destination;
            var departure = mail.Purpose == Consignment.VillageRaid ? patron.Name : Career.PlaceName(vessel.From);
            var meeting = vessel.Lying ? vessel.From : target;
            var standingBy = vessel.Lying ? $" · Meet by {Career.ReportDay(vessel.SailsOn):d MMM}" : "";
            var order = Choice($"{vessel.Name} · {Career.Purpose(vessel)}\n{departure} → {Career.PlaceName(target)}{standingBy}",
                () => Steer(meeting));
            order.FocusEntered += () =>
            {
                if (chart.Marks.TryGetValue(meeting, out var site))
                    view.Point(site, Career.NearestHarbourTo(meeting), meeting);
                else view.Point(meeting);
            };
            ports.Add(order);
        }
        foreach (var mission in Career.Orders)
        {
            var to = Career.Destination(mission);
            if (to == Career.State.InPort) continue;
            var order = Choice($"{(Stage.Course == to ? "◆ " : "")}★ {mission.Title}\n{Career.Standing(mission)}", () => Steer(to));
            void Show()
            {
                if (chart.Marks.TryGetValue(to, out var mark)) view.Point(mark, chart.Map.Harbours.MinBy(h => (h.Value.Town() - mark.Spot()).Length).Key, to);
                else view.Point(to);
            }

            order.FocusEntered += Show;
            order.MouseEntered += Show;
            ports.Add(order);
        }

        var returnSet = returnGuides.Select(g => g.Harbour).ToHashSet();
        foreach (var (key, harbour) in chart.Map.Harbours.OrderBy(h => chart.StillToSail(h.Key, Career.Player.Position)))
        {
            if (key != destination && !returnSet.Contains(key) && Career.IsActivePort(key)) AddHarbour(key, harbour.Name);
        }

        if (Stage.Course is not null) Choice("No course", () => Steer(null));
        Choice("Close", Back);
        Foot.Say("[detail]  landmarks     Enter  course     [ ]  page", "[detail]  landmarks   {A}  course   {L1} {R1}  page");
    }

    private static Button CompactButton(HBoxContainer row, string label, Action pressed)
    {
        var btn = row.Button(label, pressed, 14);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (btn is InkButton ink) ink.SetCompact(58 * Ui.Scale);
        return btn;
    }

    private static Button ToggleChip(HBoxContainer row, string label, bool active, Action pressed)
    {
        var btn = row.Button(label, pressed, 14);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (btn is InkButton ink) ink.SetTab(active);
        return btn;
    }

    private static void LinkHorizontal(params Button[] row)
    {
        for (var i = 0; i < row.Length; i++)
        {
            if (i > 0) row[i].FocusNeighborLeft = row[i].GetPathTo(row[i - 1]);
            if (i + 1 < row.Length) row[i].FocusNeighborRight = row[i].GetPathTo(row[i + 1]);
        }
    }

    private Button AddPassage(string key)
    {
        var entry = Choice($"{(Stage.Course == key ? "◆ " : "")}{Career.PlaceName(key)}\nSea passage · {TravelTime(Career, key)}", () => Steer(key));
        entry.FocusEntered += () => view.Point(key);
        entry.MouseEntered += () => view.Point(key);
        ports.Add(entry);
        return entry;
    }

    private Button AddSite(string key, string name)
    {
        var mark = Career.Rules.Chart.Marks[key];
        var near = Career.Rules.Chart.Map.Harbours.MinBy(h => (h.Value.Town() - mark.Spot()).Length).Key;
        var entry = Choice($"{(Stage.Course == key ? "◆ " : "")}{name}\nNear {Career.PlaceName(near)} · Set course", () => Steer(key));
        entry.FocusEntered += () => view.Point(mark, near, key);
        entry.MouseEntered += () => view.Point(mark, near, key);
        ports.Add(entry);
        return entry;
    }

    private Button AddHarbour(string key, string name)
    {
        var town = Career.Town(key);
        var here = Career.State.InPort == key;
        var state = Career.Refusal(key) is not null ? "shut to you" : town.Haven ? "takes anyone" : "open to you";
        if (Career.InlandJourneyDays(key) > 0) state += $" · inland track {Career.InlandJourneyDays(key):0.#} d";
        state += $" · {Career.PortApproach(key)}";
        var button = Choice($"{(Stage.Course == key ? "◆ " : "")}{name}\n{(town.Nation == Nation.Pirates ? "Pirates" : Career.Of(town.Nation))}, {state}{(here ? "" : $", {TravelTime(Career, key)}")}", () => Steer(key), here ? "You are here." : null);
        button.FocusEntered += () => view.Point(key);
        button.MouseEntered += () => view.Point(key);
        ports.Add(button);
        return button;
    }

    protected override Control First(List<Control> all) =>
        openingChoice is { Disabled: false } ? openingChoice
        : ports.FirstOrDefault(b => !b.Disabled) ?? base.First(all);

    private readonly List<Button> ports = [];

    public override void Detail()
    {
        landmarks = !landmarks;
        Refresh();
        ports.First(b => !b.Disabled).GrabFocus();
    }

    public override void Turn(int by)
    {
        var index = ports.FindIndex(p => p.HasFocus());
        if (index < 0) index = 0;
        index = Math.Clamp(index + by * 6, 0, ports.Count - 1);
        if (ports[index].Disabled) index = Math.Clamp(index + 1, 0, ports.Count - 1);
        ports[index].GrabFocus();
    }

    private void Steer(string? key)
    {
        if (key is not null && Career.Rules.Chart.Map.Harbours.ContainsKey(key) && !Career.IsActivePort(key))
        {
            Say(Reply.No($"{Career.PlaceName(key)} has no operating harbour in this era."));
            return;
        }
        Stage.Course = key;
        Sound.Play("stamp", 0.7f);
        Pile.Close(this);
    }
}

public partial class ChartView(CareerStage stage, ChartFilterState filters) : Control
{
    private static ImageTexture? drawn;
    private ImageTexture? detail;
    private LandmarkData? surveyed;
    private string? pointed;
    private LandmarkData? focus;
    private Cruise? vessel;
    private RivalChartReport? report;
    private PursuitLead? pursuit;
    private bool dragging;
    private Vector2 lastDrag;
    private Rect2 lastFrame;

    internal void Point(PursuitLead lead)
    {
        (focus, pointed, vessel, report, pursuit) = (null, lead.Harbour, null, null, lead);
        QueueRedraw();
    }

    public void Point(RivalChartReport sighting)
    {
        (focus, pointed, vessel, report, pursuit) = (null, sighting.Harbour, null, sighting, null);
        QueueRedraw();
    }

    private Vec2 lookout;

    public void Point(LandmarkData mark, string near, string key)
    {
        (focus, pointed, vessel, report, pursuit) = (mark, near, null, null, null);
        lookout = Chart.Aim(key);
        QueueRedraw();
    }

    private Career Career => stage.Career;
    private Chart Chart => stage.Career.Rules.Chart;

    public override void _Ready()
    {
        drawn ??= Survey(Chart);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _GuiInput(InputEvent input)
    {
        if (focus is not null) return;
        if (input is InputEventMouseButton mb)
        {
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                filters.ZoomBy(1.25);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                filters.ZoomBy(0.8);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                dragging = mb.Pressed;
                lastDrag = mb.Position;
            }
        }
        else if (input is InputEventMouseMotion mm && dragging && filters.Zoom > 1.01 && lastFrame.Size.X > 1 && lastFrame.Size.Y > 1)
        {
            var delta = mm.Position - lastDrag;
            lastDrag = mm.Position;
            filters.PanBy(-delta.X / lastFrame.Size.X, -delta.Y / lastFrame.Size.Y);
            QueueRedraw();
            AcceptEvent();
        }
    }

    public void Point(string key)
    {
        (focus, pointed, vessel, report, pursuit) = (null, key, null, null, null);
        QueueRedraw();
    }

    public void Point(Cruise cruise, string near)
    {
        (focus, pointed, vessel, report, pursuit) = (null, near, cruise, null, null);
        QueueRedraw();
    }

    /// <summary>Coasts in ink over a wash, with shallows dotted, on a clear ground so the paper shows.</summary>
    private static ImageTexture Survey(Chart chart, Vector2 fraction = default, double zoom = 1)
    {
        var spacing = zoom == 1 ? 10 : 2.5;
        var map = chart.Map;
        var x0 = map.West + fraction.X * (map.East - map.West);
        var z0 = map.North + fraction.Y * (map.South - map.North);
        var wide = (int)((map.East - map.West) / (spacing * zoom));
        var high = (int)((map.South - map.North) / (spacing * zoom));
        var pixels = new byte[wide * high * 4];
        Parallel.For(0, high, y =>
        {
            for (var x = 0; x < wide; x++)
            {
                var at = new Vec2(x0 + x * spacing, z0 + y * spacing);
                var (shore, shoal) = (chart.FromShore(at), chart.FromShoal(at));
                Color colour = Math.Abs(shore) < spacing ? new Color("4a3826")
                    : shore < 0 ? new Color("a9b87c") { A = shore > -26 ? 0.95f : 0.62f }
                    : shoal < 0 && (x % 7, y % 7) is (0 or 1, 0 or 1) ? new Color("3f7a86", 0.95f)
                    : shoal < 0 ? new Color("6fb0b2", 0.45f)
                    : shore < 60 && (int)(shore / 7) % 2 == 0 ? new Color("4a7a86", 0.3f * (1 - (float)shore / 60))
                    : new Color(0, 0, 0, 0);
                var i = (y * wide + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)colour.R8, (byte)colour.G8, (byte)colour.B8, (byte)colour.A8);
            }
        });
        var image = Image.CreateFromData(wide, high, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public override void _Draw()
    {
        var map = Chart.Map;
        DrawTextureRect(Art.Picture("scenes/chart_paper.jpg"), new Rect2(Vector2.Zero, Size), false);
        var (across, down) = ((float)(map.East - map.West), (float)(map.South - map.North));
        var baseScale = Mathf.Min((Size.X - 90) / across, (Size.Y - 254) / down);
        var baseCorner = (Size - new Vector2(across, down) * baseScale) / 2 + new Vector2(0, 12);
        var frame = new Rect2(baseCorner, new Vector2(across, down) * baseScale);
        lastFrame = frame;
        if (focus is { } mark)
        {
            Vector2 OverviewOn(Vec2 at) => baseCorner + new Vector2((float)(at.X - map.West), (float)(at.Z - map.North)) * baseScale;
            LocalChart(mark, pointed!, frame, OverviewOn(mark.Spot()));
            return;
        }
        var zoom = (float)filters.Zoom;
        var scale = baseScale * zoom;
        var panPx = new Vector2((float)filters.PanX * frame.Size.X * zoom, (float)filters.PanY * frame.Size.Y * zoom);
        var mapCorner = frame.GetCenter() - frame.Size * zoom * 0.5f - panPx;
        var mapRect = new Rect2(mapCorner, frame.Size * zoom);
        Vector2 On(Vec2 at) => mapCorner + new Vector2((float)(at.X - map.West), (float)(at.Z - map.North)) * scale;
        var texSize = drawn!.GetSize();
        var srcPos = (frame.Position - mapRect.Position) / mapRect.Size * texSize;
        var srcSize = frame.Size / mapRect.Size * texSize;
        DrawTextureRectRegion(drawn!, frame, new Rect2(srcPos, srcSize));
        DrawAtlasFrame(frame);

        var world = Career.World;
        if (filters.Events && world.Weather?.Storm is { } storm && (storm.Position - Career.Player.Position).Length - storm.Radius < Career.LookoutRange && frame.HasPoint(On(storm.Position)))
        {
            var outerRadius = (float)storm.Radius * scale;
            var coreRadius = (float)(storm.Radius * world.Weather.Tuning.StormCore) * scale;
            DrawCircle(On(storm.Position), outerRadius, new Color(0.2f, 0.27f, 0.32f, 0.26f));
            DrawCircle(On(storm.Position), coreRadius, new Color(0.55f, 0.18f, 0.14f, 0.22f));
            DrawArc(On(storm.Position), outerRadius, 0, Mathf.Tau, 48, new Color("47545c"), 2, true);
            DrawArc(On(storm.Position), coreRadius, 0, Mathf.Tau, 36, new Color(Ui.Red, 0.7f), 1.6f, true);
            Letter("Storm core", On(storm.Position) + new Vector2(0, outerRadius + 14), 15, middle: true);
        }

        // The arrows point with the water. Sample the same current that moves the ship.
        for (var x = -10900; x < 9200; x += 1630)
            for (var z = -5550; z < 5500; z += 1310)
            {
                var at = new Vec2(x, z);
                if (!frame.HasPoint(On(at))) continue;
                if (Chart.StillToSail("havana", at) >= 1e6) continue;
                var current = Passage.Current(Chart, at);
                if (current.Length < 1.4) continue;
                var dir = Vector2.Up.Rotated(Mathf.DegToRad((float)current.Bearing));
                var ink = new Color("307585", .74f);
                var tip = On(at) + dir * 11;
                DrawLine(On(at) - dir * 10, tip, ink, 1.7f, true);
                DrawPolyline([tip - dir.Rotated(.48f) * 8, tip, tip - dir.Rotated(-.48f) * 8], ink, 1.7f, true);
            }

        void SeaTitle(string text, Vec2 where, int size)
        {
            var pos = On(where);
            var halfW = Ui.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, Ui.Points(size)).X * 0.5f;
            if (pos.X - halfW < frame.Position.X + 4 || pos.X + halfW > frame.End.X - 4 ||
                pos.Y < frame.Position.Y + 18 || pos.Y > frame.End.Y - 8) return;
            Letter(text, pos, size, true, true);
        }

        SeaTitle("G U L F   O F   M E X I C O", new Vec2(-8070, -3670), 15);
        SeaTitle("C A R I B B E A N    S E A", new Vec2(300, 2260), 16);
        SeaTitle("A T L A N T I C", new Vec2(5800, -4030), 15);
        SeaTitle("Panama countercurrent", new Vec2(-1960, 3970), 14);
        foreach (var waterway in Chart.Waterways)
        {
            if (filters.Zoom < 1.25f && waterway.Key is not ("mona_passage" or "windward_passage" or "yucatan_channel" or "straits_of_florida" or "jamaica_channel"))
                continue;
            SeaTitle(waterway.Name, waterway.Position, 12);
        }

        void DrawClippedDashed(Vector2 a, Vector2 b, Color colour, float width, float dash)
        {
            if (ChartFilterState.ClipSegment(a.X, a.Y, b.X, b.Y, frame.Position.X, frame.Position.Y, frame.End.X, frame.End.Y) is { } clipped)
                DrawDashedLine(new Vector2((float)clipped.X0, (float)clipped.Y0), new Vector2((float)clipped.X1, (float)clipped.Y1), colour, width, dash);
        }

        if ((pointed ?? stage.Course) is { } going && going != Career.State.InPort)
        {
            Vec2[] way = [Career.Player.Position, .. Career.Plot(going).Way];
            for (var i = 1; i < way.Length; i++)
                DrawClippedDashed(On(way[i - 1]), On(way[i]), Ui.Red, 2.5f, 9);
        }

        var selected = pointed ?? stage.Course ?? Career.State.InPort;
        if (selected is not null && Chart.Marks.ContainsKey(selected)) selected = Career.State.InPort;
        var rivalReports = RivalsLedger.ChartReports(Career, report?.Captain).ToArray();
        var pursuitInk = new Color("21575f");
        var reserved = new List<Rect2> { new(On(Career.Player.Position) - Vector2.One * 23, Vector2.One * 46) };
        var meanPop = Career.ActiveMeanPopulation;
        foreach (var (key, harbour) in map.Harbours)
        {
            if (!Career.IsActivePort(key)) continue;
            var at = On(harbour.Town());
            if (!frame.HasPoint(at)) continue;
            if (harbour.Inland is { } market && frame.HasPoint(On(market)))
            {
                DrawDashedLine(at, On(market), Ui.Ink, 1.8f, 3);
                DrawRect(new Rect2(On(market) - Vector2.One * 3, Vector2.One * 6), Ui.Ink);
            }
            var nation = Career.RulerOf(key);
            var dot = Flags.Stripe(nation);
            var known = Career.Knows(key);
            var popTier = known is null ? 1 : ChartSymbols.PopulationTier(known.Population, meanPop);
            var outer = 3.5f + popTier;
            if (known is not null)
            {
                if (filters.Wealth)
                {
                    var wTier = ChartSymbols.WealthTier(known.Wealth);
                    if (wTier == 1)
                        DrawArc(at, outer + 3.5f, 0, Mathf.Tau, 24, new Color("c9961f", 0.62f), 1.3f, true);
                    else if (wTier == 2)
                        DrawArc(at, outer + 4.5f, 0, Mathf.Tau, 24, new Color("c9961f", 0.90f), 2.1f, true);
                    else if (wTier >= 3)
                    {
                        DrawArc(at, outer + 4.5f, 0, Mathf.Tau, 24, new Color("c9961f", 0.95f), 2.2f, true);
                        DrawArc(at, outer + 7.5f, 0, Mathf.Tau, 24, new Color("a3720d", 0.85f), 1.3f, true);
                    }
                }
                if (filters.Soldiers)
                {
                    var gTier = ChartSymbols.GarrisonTier(known.Garrison);
                    if (gTier == 1)
                        DrawRect(new Rect2(at - Vector2.One * (outer + 3.5f), Vector2.One * (outer + 3.5f) * 2), new Color("355070", 0.65f), false, 1.2f);
                    else if (gTier == 2)
                        DrawRect(new Rect2(at - Vector2.One * (outer + 4.5f), Vector2.One * (outer + 4.5f) * 2), new Color("355070", 0.85f), false, 2.0f);
                    else if (gTier >= 3)
                    {
                        DrawRect(new Rect2(at - Vector2.One * (outer + 4.5f), Vector2.One * (outer + 4.5f) * 2), new Color("355070", 0.92f), false, 2.0f);
                        DrawRect(new Rect2(at - Vector2.One * (outer + 7.5f), Vector2.One * (outer + 7.5f) * 2), new Color("1f3248", 0.82f), false, 1.2f);
                    }
                }
                if (filters.Events && Career.ChartEventFor(key) is { } notice)
                {
                    var alpha = notice.Stale ? 0.45f : 0.92f;
                    if (notice.HasOngoingCondition)
                    {
                        var ring = notice.Malaria ? new Color(Ui.Red, alpha)
                            : notice.Storm ? new Color("b35c1e", alpha)
                            : new Color("216979", alpha);
                        DrawArc(at, outer + 7.5f, 0, Mathf.Tau, 24, ring, 2.2f, true);
                        if (notice.HasDatedIncident)
                            DrawCircle(at + new Vector2(outer + 5.5f, -(outer + 5.5f)), 2.5f, new Color(Ui.Ink, alpha));
                    }
                    else if (notice.HasDatedIncident)
                    {
                        var ink = new Color("4a3826", notice.Stale ? 0.35f : 0.72f);
                        for (var seg = 0; seg < 4; seg++)
                        {
                            var a0 = seg * Mathf.Pi / 2f + 0.18f;
                            DrawArc(at, outer + 7.5f, a0, a0 + Mathf.Pi / 2f - 0.36f, 8, ink, 1.8f, true);
                        }
                    }
                }
            }
            DrawCircle(at, outer, Ui.Ink);
            DrawCircle(at, outer - 1.1f, Ui.Paper);
            DrawCircle(at, outer - 2.1f, dot);
            if (Career.Refusal(key) is not null) DrawLine(at + new Vector2(-outer, outer), at + new Vector2(outer, -outer), Ui.Red, 2);
            reserved.Add(new Rect2(at - Vector2.One * (outer + 2), Vector2.One * (outer + 2) * 2));
        }

        if (filters.Romance)
        {
            var romanceInk = new Color("b83b6b");
            foreach (var profile in Career.KnownPartners)
            {
                var status = Career.PartnerStatus(profile);
                var stageLevel = ChartSymbols.PartnerStage(status);
                if (stageLevel == 0 || !map.Harbours.TryGetValue(profile.Port, out var pHarbour)) continue;
                var pat = On(pHarbour.Town());
                if (!frame.HasPoint(pat)) continue;
                var ringColor = status == Relationship.Crisis ? Ui.Red : romanceInk;
                DrawArc(pat, 11, 0, Mathf.Tau, 24, ringColor, stageLevel >= 4 ? 2.8f : 2.1f, true);
                if (stageLevel >= 4)
                    DrawArc(pat, 14, 0, Mathf.Tau, 24, Ui.Gold, 1.5f, true);
                for (var pip = 0; pip < stageLevel; pip++)
                {
                    var angle = -Mathf.Pi * 0.45f + pip * 0.42f;
                    var dotPos = pat + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 12.5f;
                    DrawCircle(dotPos, 2.8f, ringColor);
                }
            }
            if (Career.ActiveKidnapping is { LeadGiven: true } kidnap &&
                map.Harbours.TryGetValue(kidnap.FromPort, out var kFrom) &&
                map.Harbours.TryGetValue(kidnap.ToPort, out var kTo))
            {
                DrawClippedDashed(On(kFrom.Town()), On(kTo.Town()), romanceInk, 2.6f, 6);
            }
        }
        foreach (var cruise in Career.State.Cruises)
            reserved.Add(new Rect2(On(Career.CruisePosition(cruise)) - Vector2.One * 11, Vector2.One * 22));

        if (pursuit is { } expected && expected.From != expected.To)
        {
            var way = Chart.Route(expected.From, expected.To);
            for (var i = 1; i < way.Count; i++)
                DrawClippedDashed(On(way[i - 1]), On(way[i]), pursuitInk, 2, 5);
            if (expected.Sighting is { } seen)
            {
                var spot = On(seen.Position);
                if (frame.HasPoint(spot))
                {
                    DrawCircle(spot, 7, pursuitInk, false, 2);
                    DrawCircle(spot, 2, pursuitInk);
                }
            }
        }

        Vector2 FreeMarker(Vector2 spot)
        {
            var marker = spot;
            foreach (var offset in new Vector2[] { Vector2.Zero, new(35, -36), new(-35, -36), new(35, 36), new(-35, 36), new(50, 0), new(-50, 0) })
            {
                var trial = new Rect2(spot + offset - Vector2.One * 12, Vector2.One * 24);
                if (!frame.Encloses(trial) || reserved.Any(b => b.Intersects(trial))) continue;
                marker = spot + offset;
                break;
            }
            reserved.Add(new Rect2(marker - Vector2.One * 12, Vector2.One * 24));
            return marker;
        }

        foreach (var key in (filters.Wealth
                ? Career.TreasureCourses.Select(h => h.Mark).Concat(Career.LostCityCourses.Select(c => c.Mark))
                : Enumerable.Empty<string>())
            .Append(Career.HomeCove?.Mark).OfType<string>().Distinct())
        {
            var at = On(Chart.Aim(key));
            if (!frame.HasPoint(at)) continue;
            var marker = FreeMarker(at);
            DrawLine(at, marker, Ui.Ink, 1.5f);
            DrawCircle(marker, 9, Ui.Paper);
            var home = key == Career.HomeCove?.Mark;
            if (home)
            {
                DrawCircle(marker, 8, Ui.Green, false, 2);
                DrawCircle(marker, 4, Career.Raid is null ? Ui.Green : Ui.Red);
            }
            else
            {
                DrawLine(marker - new Vector2(6, 6), marker + new Vector2(6, 6), Ui.Red, 3, true);
                DrawLine(marker - new Vector2(6, -6), marker + new Vector2(6, -6), Ui.Red, 3, true);
            }
        }

        var reportMarkers = new List<(RivalChartReport Lead, Vector2 Spot, Vector2 Marker)>();
        foreach (var lead in rivalReports.OrderByDescending(r => r.Captain == report?.Captain))
        {
            var spot = On(lead.Position);
            reportMarkers.Add((lead, spot, FreeMarker(spot)));
        }

        var visiblePursuits = new List<(Vessel Vessel, string Title, Vector2 Spot, Vector2 Marker)>();
        foreach (var ship in stage.InSight)
            if (Career.VesselOf(ship) is { } vessel && PursuitLead.Sighted(stage, ship, vessel) is { } title)
            {
                var spot = On(ship.Position);
                visiblePursuits.Add((vessel, title, spot, FreeMarker(spot)));
            }

        // A ship beside its port needs a separate line of type. The sidebar always
        // carries the full name, even if every position on a crowded chart is taken.
        void LabelAt(Vector2 at, string name, int size)
        {
            if (!frame.HasPoint(at)) return;
            var text = Ui.Heading.GetStringSize(name, HorizontalAlignment.Left, -1, Ui.Points(size));
            var bounds = text + new Vector2(8, 2);
            if (bounds.X > frame.Size.X - 4) return;
            var x = Math.Clamp(at.X, frame.Position.X + bounds.X / 2 + 2, frame.End.X - bounds.X / 2 - 2);
            foreach (var offset in new[] { -1, 1, -2, 2, -3, 3 })
            {
                var pos = new Vector2(x, at.Y + offset * (bounds.Y + 2));
                var box = new Rect2(pos - bounds / 2, bounds);
                if (!frame.Encloses(box) || reserved.Any(b => b.Intersects(box))) continue;
                reserved.Add(box);
                Letter(name, pos + new Vector2(0, text.Y * .27f), size, true);
                break;
            }
        }

        foreach (var key in new[] { selected, "veracruz", "barbados", "havana", "augustine", "portRoyal", "cartagena", "curacao", "sanJuan", "campeche", "trujillo", "nassau", "martinique", "portobelo" }.Distinct())
        {
            if (key is null) continue;
            var place = map.Harbours.TryGetValue(key, out var harbour) ? harbour.Town() : Chart.Aim(key);
            LabelAt(On(place), Career.PlaceName(key), key == selected ? 19 : 15);
        }

        // Where your promises lead: a gold star, with the ship's or the place's name.
        foreach (var mission in Career.Orders)
        {
            var at = On(Career.Mark(mission));
            if (!frame.HasPoint(at)) continue;
            Star(at, 12);
            var name = mission is { State: Progress.Taken, Ship: not "" } ? mission.Ship : Career.PlaceName(Career.Destination(mission));
            if (mission.Decree is { } decree && mission.State == Progress.Taken)
                name = $"{mission.Ship} · {(decree.War ? "war terms" : "peace terms")}";
            LabelAt(at, name, 16);
        }

        foreach (var ship in stage.InSight)
            if (Career.VesselOf(ship) is { } vessel)
            {
                var at = On(ship.Position);
                if (!frame.HasPoint(at)) continue;
                if (visiblePursuits.Any(s => s.Vessel == vessel)) continue;
                var isMilitary = stage.Hunting(ship) || vessel.Trade == Trade.Warship;
                if (!filters.ShowsVessel(isMilitary)) continue;
                if (stage.Hunting(ship)) DrawColoredPolygon([at + new Vector2(0, -9), at + new Vector2(8, 6), at + new Vector2(-8, 6)], Ui.Red);
                else DrawRect(new Rect2(at - new Vector2(4, 4), new Vector2(8, 8)), Flags.Colour(vessel.Nation));
                if (vessel.Dispatch?.Decree is { } terms && Career.Concerning(vessel) is null)
                    LabelAt(at, $"{vessel.Name} · {(terms.War ? "war dispatch" : "peace dispatch")}", 15);
            }

        foreach (var (vessel, title, spot, marker) in visiblePursuits)
        {
            if (!frame.HasPoint(marker)) continue;
            var ink = ReferenceEquals(vessel, Career.AccountHunter) ? Ui.Red : pursuitInk;
            if (marker != spot) DrawLine(spot, marker, ink, 1.5f, true);
            DrawRect(new Rect2(marker - Vector2.One * 9, Vector2.One * 18), Ui.Paper);
            DrawRect(new Rect2(marker - Vector2.One * 9, Vector2.One * 18), ink, false, 2);
            DrawRect(new Rect2(marker - Vector2.One * 4, Vector2.One * 8), ink);
            LabelAt(marker, $"{vessel.Name} · {title}", 16);
        }

        foreach (var sighting in Career.State.ScoutSightings.Where(s => Career.Day - s.Day <= 90))
        {
            var at = On(sighting.Position);
            if (!frame.HasPoint(at)) continue;
            var ink = new Color(Flags.Stripe(sighting.Nation), .6f);
            DrawRect(new Rect2(at - new Vector2(3, 3), new Vector2(6, 6)), ink, false, 1.5f);
        }

        foreach (var cruise in Career.State.Cruises)
        {
            var at = On(Career.CruisePosition(cruise));
            if (!frame.HasPoint(at)) continue;
            var distress = cruise.Phase == CruisePhase.Distress;
            var ink = distress ? Ui.Red : Ui.Green;
            var selectedShip = cruise == vessel;
            if (selectedShip && cruise.Way.Length > 1)
            {
                var way = cruise.Way.AsSpan();
                var left = cruise.Along;
                var start = at;
                for (var i = 1; i < way.Length; i++)
                {
                    left -= (way[i] - way[i - 1]).Length;
                    if (left >= 0) continue;
                    var next = On(way[i]);
                    DrawClippedDashed(start, next, ink, 2, 7);
                    start = next;
                }
            }
            DrawCircle(at, selectedShip ? 11 : 8, Ui.Paper);
            DrawArc(at, selectedShip ? 11 : 8, 0, Mathf.Tau, 32, ink, 2, true);
            DrawLine(at - new Vector2(4, 0), at + new Vector2(4, 0), ink, 2, true);
            DrawLine(at - new Vector2(0, 5), at + new Vector2(0, 5), ink, 2, true);
            if (selectedShip || distress)
                LabelAt(at, distress ? $"{cruise.Prize.Name} in distress" : cruise.Prize.Name, 16);
        }

        foreach (var (lead, spot, marker) in reportMarkers)
        {
            if (!frame.HasPoint(marker)) continue;
            var chosen = report?.Captain == lead.Captain;
            var homeOnly = lead.State == RivalChartState.HomeOnly;
            var ink = chosen ? Ui.Red : homeOnly ? new Color(Ui.Ink, 0.55f) : Ui.Ink;
            var half = chosen ? 11 : homeOnly ? 6 : 7;
            if (marker != spot) DrawLine(spot, marker, ink, 1.5f, true);
            Vector2[] diamond = [marker + Vector2.Up * half, marker + Vector2.Right * half, marker + Vector2.Down * half, marker + Vector2.Left * half];
            DrawColoredPolygon(diamond, homeOnly ? new Color(Ui.Paper, 0.72f) : Ui.Paper);
            DrawPolyline([.. diamond, diamond[0]], ink, homeOnly ? 1.6f : 2.2f, true);
            if (!homeOnly) DrawCircle(marker, 2.2f, ink);
            if (chosen || lead.State == RivalChartState.Travelling)
            {
                if (chosen) LabelAt(marker, lead.Name, 16);
                if (lead.Destination is { } dest && Chart.Places.TryGetValue(dest, out var destPos))
                {
                    var destOn = On(destPos);
                    DrawClippedDashed(marker, destOn, chosen ? Ui.Red : new Color(Ui.Ink, 0.6f), chosen ? 2 : 1.5f, 7);
                    if (chosen && frame.HasPoint(destOn))
                    {
                        DrawArc(destOn, 9, 0, Mathf.Tau, 24, Ui.Red, 2.5f, true);
                        LabelAt(destOn, $"→ {Career.PlaceName(dest)}", 15);
                    }
                }
            }
        }

        var me = On(Career.Player.Position);
        if (frame.HasPoint(me))
        {
            Vector2 Point(double bearing, float distance) => me + Vector2.Up.Rotated(Mathf.DegToRad((float)(Career.Player.Heading + bearing))) * distance;
            DrawColoredPolygon([Point(0, 17), Point(140, 11), Point(180, 5), Point(-140, 11)], Ui.Red);
            DrawPolyline([Point(0, 17), Point(140, 11), Point(180, 5), Point(-140, 11), Point(0, 17)], Ui.Ink, 1.5f, true);
            DrawArc(me, 23, 0, Mathf.Tau, 32, Ui.Red, 2, true);
        }

        if (filters.Zoom > 1.01 || !filters.Events || !filters.Romance || !filters.Soldiers || !filters.Wealth)
        {
            var badge = $"Zoom {filters.Zoom:0.0}×  ·  Drag/wheel to pan & zoom";
            Letter(badge, frame.Position + new Vector2(12, frame.Size.Y - 12), 14, faint: true);
        }

        if (selected is { } port)
        {
            var at = On(map.Harbours.TryGetValue(port, out var harbour) ? harbour.Town() : Chart.Aim(port));
            if (frame.HasPoint(at))
            {
                DrawArc(at, 10, 0, Mathf.Tau, 32, Ui.Red, 3, true);
                DrawCircle(at, 5, Ui.Red);
            }
            if (report is { } sighting)
            {
                var title = new Vector2(frame.Position.X, frame.Position.Y / 2 - 19);
                Letter(sighting.Name, title, 24);
                Letter(sighting.Line, title + new Vector2(0, 26), 17, faint: true);
                var course = Career.State.InPort == sighting.Harbour
                    ? $"Nearest harbour · {Career.PlaceName(sighting.Harbour)}"
                    : $"Course for {Career.PlaceName(sighting.Harbour)} · {ChartSheet.TravelTime(Career, sighting.Harbour)}";
                Letter(course, title + new Vector2(0, 53), 17);
            }
            else if (pursuit is { } lead)
            {
                var title = new Vector2(frame.Position.X, frame.Position.Y / 2 - 19);
                Letter(lead.Vessel.Name, title, 24);
                Letter($"{Career.PlaceName(lead.From)} → {Career.PlaceName(lead.To)}", title + new Vector2(0, 26), 17);
                var info = lead.Sighting is { } report
                    ? $"Circle marks the sighting on {Career.ReportDay(report.Day):d MMM yyyy}"
                    : "Dashed route follows the report";
                Letter(info, title + new Vector2(0, 53), 17, faint: true);
            }
            else if (harbour is not null) Describe(port, frame);
            else if (map.Passages.ContainsKey(port))
            {
                var title = new Vector2(frame.Position.X, frame.Position.Y / 2 - 19);
                Letter(Career.PlaceName(port), title, 24);
                Letter($"Sea passage · {ChartSheet.TravelTime(Career, port)}", title + new Vector2(0, 26), 17);
            }
        }

        var rose = frame.Position + new Vector2(40, frame.Size.Y + 68);
        DrawTextureRect(Art.Picture("ui/compass_rose.png"), new Rect2(rose - new Vector2(41, 41), new Vector2(82, 82)), false);
        var blow = Vector2.Up.Rotated(Mathf.DegToRad((float)world.Wind.From + 180));
        DrawLine(rose - blow * 22, rose + blow * 21, Ui.Red, 2.8f, true);
        DrawColoredPolygon([rose + blow * 26, rose + blow.Rotated(2.5f) * 12 + blow * 16, rose + blow.Rotated(-2.5f) * 12 + blow * 16], Ui.Red);
        var weather = Passage.HurricaneSeason(Career.Date) ? "Hurricane season" : Passage.Norther(Career.Date, Career.Player.Position) > 0 ? "Winter norther" : "Trade winds";
        Letter(weather, rose + new Vector2(54, -3), 21);
        Letter($"From the {CareerStage.Compass(world.Wind.From)}", rose + new Vector2(54, 21), 17, faint: true);
        var legend = rose + new Vector2(frame.Size.X * .36f, 0);
        var leads = string.Join("     ", new[] { rivalReports.Length > 0 ? "◇  Rival report" : "", visiblePursuits.Count > 0 ? "□  Pursuit sighting" : "" }.Where(s => s.Length > 0));
        if (frame.Size.X < 860 * Ui.Scale)
        {
            Letter($"You  ○    Ship  ■    Hunter  ▲{(Career.Orders.Any() ? "    Orders  ★" : "")}", legend + new Vector2(0, -5), 16);
            Letter("Current  →    Shallows  ···", legend + new Vector2(0, 19), 16);
            if (leads.Length > 0) Letter(leads, legend + new Vector2(0, 43), 16);
            return;
        }
        if (Career.Orders.Any())
        {
            Star(legend + new Vector2(-112, 0), 9);
            Letter("Orders", legend + new Vector2(-98, 5), 17);
        }

        DrawArc(legend, 10, 0, Mathf.Tau, 24, Ui.Red, 2, true);
        Letter("You", legend + new Vector2(17, 5), 17);
        DrawRect(new Rect2(legend + new Vector2(84, -5), new Vector2(10, 10)), Ui.Ink);
        Letter("Ship", legend + new Vector2(102, 5), 17);
        DrawColoredPolygon([legend + new Vector2(185, -8), legend + new Vector2(193, 7), legend + new Vector2(177, 7)], Ui.Red);
        Letter("Hunter", legend + new Vector2(201, 5), 17);
        Letter("→   Current", legend + new Vector2(300, 5), 17);
        for (var i = 0; i < 9; i++) DrawCircle(legend + new Vector2(434 + i % 3 * 6, -6 + i / 3 * 6), 1.7f, new Color("3f7a86"));
        Letter("Shallows", legend + new Vector2(458, 5), 17);
        if (leads.Length > 0) Letter(leads, legend + new Vector2(0, 29), 17);
    }

    // A local survey with the whole Caribbean in the lower corner. Use the same
    // projection as the overview and clip the source rect at the atlas edges.
    private void LocalChart(LandmarkData mark, string near, Rect2 frame, Vector2 overview)
    {
        const float zoom = 7;
        var spot = mark.Spot();
        var size = frame.Size / zoom;
        var origin = (overview - size / 2).Clamp(frame.Position, frame.End - size);
        if (mark != surveyed)
        {
            detail?.Dispose();
            detail = Survey(Chart, (origin - frame.Position) / frame.Size, zoom);
            surveyed = mark;
        }
        DrawTextureRect(detail!, frame, false);
        DrawAtlasFrame(frame);
        var scale = frame.Size.X * zoom / (Chart.Map.East - Chart.Map.West);
        var chosen = frame.Position + (overview - origin) * zoom;
        Vector2 Local(Vec2 at) => chosen + new Vector2((float)(at.X - spot.X), (float)(at.Z - spot.Z)) * (float)scale;
        var caption = frame.Position + new Vector2(0, -86);
        Letter(mark.Name, caption, 30);
        Letter(mark.Kind, caption + new Vector2(0, 36), 18, faint: true);
        var delta = spot - Chart.Map.Harbours[near].Town();
        var location = caption + new Vector2(frame.Size.X * .43f, 0);
        Letter($"{delta.Length:0} m {CareerStage.Compass(delta.Bearing)} of {Career.PlaceName(near)}", location, 21);
        var away = spot - Career.Player.Position;
        Letter($"From your ship   {away.Bearing:000}°   ·   {away.Length / 1000:0.0} km", location + new Vector2(0, 36), 18);

        var insetX = chosen.X < frame.GetCenter().X ? frame.Size.X * .76f - 14 : 14;
        var inset = new Rect2(frame.Position + new Vector2(insetX, frame.Size.Y * .76f - 14), frame.Size * .24f);
        var used = new List<Rect2> { inset, new(chosen - Vector2.One * 19, Vector2.One * 38) };
        void LabelPoint(Vector2 at, string name, bool port)
        {
            if (!frame.Grow(-6).HasPoint(at)) return;
            if (port) DrawCircle(at, 6, Ui.Ink);
            else DrawColoredPolygon([at + new Vector2(0, -6), at + new Vector2(5, 4), at + new Vector2(-5, 4)], Ui.Red);
            var width = Ui.Heading.GetStringSize(name, HorizontalAlignment.Left, -1, Ui.Points(16)).X;
            foreach (var dy in new[] { 20, -20, 40, -40 })
            {
                var pos = new Vector2(Math.Clamp(at.X, frame.Position.X + width / 2 + 5, frame.End.X - width / 2 - 5), at.Y + dy);
                var box = new Rect2(pos - new Vector2(width / 2 + 4, 12), new Vector2(width + 8, 24));
                if (!frame.Encloses(box) || used.Any(b => b.Intersects(box))) continue;
                used.Add(box);
                Letter(name, pos + new Vector2(0, 6), 16, true, !port);
                break;
            }
        }
        foreach (var (key, h) in Chart.Map.Harbours)
        {
            if (!Career.IsActivePort(key)) continue;
            var at = Local(h.Town());
            if (h.Inland is { } inland && frame.HasPoint(at) && frame.HasPoint(Local(inland)))
            {
                DrawDashedLine(at, Local(inland), Ui.Ink, 2, 5);
                DrawCircle(Local(inland), 4, Ui.Ink);
            }
            LabelPoint(at, h.Name, true);
        }
        foreach (var (key, m) in Chart.Marks.Where(pair => !Career.IsInactiveMinorLandmark(pair.Key, pair.Value) &&
            (Career.ActiveSettlement(pair.Key) is { } s ? Career.HasSettlementOnChart(s) : Career.HasLandmarkOnChart(pair.Value))))
            LabelPoint(Local(m.Spot()), m.Name, false);
        DrawRect(inset, new Color("eedfbe"));
        DrawTextureRect(drawn!, inset, false);
        DrawRect(inset, Ui.Ink, false, 1.7f);
        DrawRect(new Rect2(inset.Position + (origin - frame.Position) * .24f, size * .24f), Ui.Red, false, 2);
        var target = Local(lookout);
        if (frame.HasPoint(target))
        {
            DrawDashedLine(target, chosen, Ui.Red, 1.5f, 4);
            DrawArc(target, 6, 0, Mathf.Tau, 20, new Color("216979"), 3, true);
        }
        DrawArc(chosen, 14, 0, Mathf.Tau, 32, Ui.Red, 2.5f, true);
        var foot = frame.Position + new Vector2(0, frame.Size.Y + 62);
        Letter("▲  Landmark      ●  Port      ○  Safe approach", foot, 17);
        var ruler = foot + new Vector2(frame.Size.X * .58f, -5);
        DrawLine(ruler, ruler + new Vector2((float)scale * 500, 0), Ui.Ink, 3);
        Letter("500 m", ruler + new Vector2((float)scale * 500 + 13, 5), 17);
    }

    private void Describe(string port, Rect2 frame)
    {
        var at = new Vector2(frame.Position.X, frame.Position.Y / 2 - 25);
        var info = Career.ChartPortDetail(port);
        var harbour = Chart.Map.Harbours[port];
        DrawTextureRect(Flags.Of(info.Nation), new Rect2(at + new Vector2(0, -23), new Vector2(54, 32)), false);
        var suffix = harbour.Inland is null ? "" : " · landing";
        Letter(info.Name + suffix, at + new Vector2(70, 2), 24);
        var eta = info.PassageDays < 1 ? "In the roadstead" : $"Est. {Career.Date.AddDays((int)Math.Ceiling(info.PassageDays)):d MMM yyyy} · {info.PassageDays:0} d";
        var detail = at + new Vector2(frame.Size.X * .45f, 0);
        var leftMax = Math.Max(120f, detail.X - at.X - 12f);
        Letter(FitText($"{eta} · {info.Access} · {info.YardSummary}", leftMax, 14), at + new Vector2(0, 30), 14);
        if (info.Report is not { } report)
        {
            Letter($"{info.Approach}", at + new Vector2(0, 54), 15, faint: true);
            Letter($"Known for {Career.Rules.Data.Goods[info.PrimaryExport].Name.ToLowerInvariant()}", detail, 20);
            var hint = harbour.Inland is not null ? "The dotted trail leads to the inland market." :
                harbour.ChartName is { } old && old != harbour.Name ? $"On earlier charts as {old}" : "No strength or price report yet. Ask at the tavern.";
            Letter(hint, detail + new Vector2(0, 30), 16, faint: true);
            return;
        }
        var notice = Career.ChartEventFor(port);
        Letter(Career.FormatReportHeader(report), at + new Vector2(0, 53), 14, faint: !info.Stale);
        var status = info.Assessment!;
        var statusLine = $"{status.SettlementClass} · Pop {report.Population:N0} · {report.Garrison} men · Fort {report.Fort}/100";
        Letter(statusLine, at + new Vector2(0, 74), 14, faint: info.Stale);
        if (notice is not null)
        {
            var tag = notice.Live ? "current" : $"as of {Career.ReportDate(report):d MMM}";
            var summary = notice.HasOngoingCondition && notice.HasDatedIncident
                ? $"Condition ({tag}): {notice.ConditionSummary} · Incident: {notice.Incident!}"
                : notice.HasOngoingCondition
                    ? $"Condition ({tag}): {notice.ConditionSummary}"
                    : $"Incident ({Career.ReportDate(report):d MMM}): {notice.Incident!}";
            var statusWidth = Ui.Heading.GetStringSize(statusLine, HorizontalAlignment.Left, -1, Ui.Points(14)).X;
            var noticeX = Math.Max(detail.X, at.X + statusWidth + 16f);
            var noticeMax = Math.Max(80f, frame.End.X - noticeX);
            Letter(FitText(summary, noticeMax, 14), new Vector2(noticeX, at.Y + 74), 14, faint: notice.Stale);
        }
        var index = 0;
        foreach (var good in Career.Goods)
        {
            var cell = detail + new Vector2(index % 3 * frame.Size.X * .185f, index / 3 * 25 - 1);
            var name = good == Good.Cloth ? "Tools" : Career.Rules.Data.Goods[good].Name;
            Letter($"{name}  {(report.Approximate ? "≈" : "")}{report.Prices[good]}", cell, 16, faint: info.Stale);
            index++;
        }
    }

    private static string FitText(string text, float maxWidth, int size)
    {
        var pts = Ui.Points(size);
        if (Ui.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, pts).X <= maxWidth) return text;
        var limit = text.Length;
        while (limit > 1 && Ui.Heading.GetStringSize(text[..limit].TrimEnd() + "…", HorizontalAlignment.Left, -1, pts).X > maxWidth)
            limit--;
        var cut = text[..limit].TrimEnd();
        if (limit < text.Length && !char.IsWhiteSpace(text[limit]))
        {
            var lastSpace = cut.LastIndexOf(' ');
            if (lastSpace > cut.Length / 2) cut = cut[..lastSpace].TrimEnd();
        }
        return cut + "…";
    }

    private void DrawAtlasFrame(Rect2 frame)
    {
        // 17th-century Willem Blaeu alternating latitude-longitude cartographic scale frame
        const float band = 7f;
        var outer = frame.Grow(band);
        var dark = new Color(Ui.Ink, 0.78f);
        var pale = new Color("f7ecd2", 0.88f);
        var step = 34f;

        // Top & bottom longitude graduation tracks
        for (var x = frame.Position.X; x < frame.End.X; x += step)
        {
            var segW = Math.Min(step, frame.End.X - x);
            var odd = ((int)Math.Floor((x - frame.Position.X) / step) & 1) == 0;
            DrawRect(new Rect2(x, outer.Position.Y, segW, band), odd ? dark : pale);
            DrawRect(new Rect2(x, frame.End.Y, segW, band), odd ? pale : dark);
        }
        // Left & right latitude graduation tracks
        for (var y = frame.Position.Y; y < frame.End.Y; y += step)
        {
            var segH = Math.Min(step, frame.End.Y - y);
            var odd = ((int)Math.Floor((y - frame.Position.Y) / step) & 1) == 0;
            DrawRect(new Rect2(outer.Position.X, y, band, segH), odd ? dark : pale);
            DrawRect(new Rect2(frame.End.X, y, band, segH), odd ? pale : dark);
        }
        // Gilded mitered corner plaques
        foreach (var cx in new[] { outer.Position.X, frame.End.X })
            foreach (var cy in new[] { outer.Position.Y, frame.End.Y })
            {
                DrawRect(new Rect2(cx, cy, band, band), Ui.Gold);
                DrawRect(new Rect2(cx, cy, band, band), Ui.Ink, false, 1.1f);
            }
        // Crisp inner & outer double-inked border rules
        DrawRect(frame, Ui.Ink, false, 1.8f);
        DrawRect(outer, Ui.Ink, false, 1.5f);
        DrawRect(outer.Grow(2.5f), new Color(Ui.Ink, 0.35f), false, 0.9f);
    }

    private void Star(Vector2 at, float size)
    {
        var star = Enumerable.Range(0, 10).Select(i => at + Vector2.Up.Rotated(i * Mathf.Pi / 5) * size * (i % 2 == 0 ? 1 : 0.42f)).ToArray();
        DrawColoredPolygon(star, new Color("e0a92e"));
        DrawPolyline([.. star, star[0]], Ui.Ink, 1.5f, true);
    }

    private void Letter(string text, Vector2 at, int size, bool middle = false, bool faint = false)
    {
        size = Ui.Points(size);
        var width = Ui.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var from = middle ? at - new Vector2(width / 2, 0) : at;
        DrawStringOutline(Ui.Heading, from, text, HorizontalAlignment.Left, -1, size, 6, new Color("f0dfb8", 0.85f));
        DrawString(Ui.Heading, from, text, HorizontalAlignment.Left, -1, size, faint ? new Color(Ui.Ink, 0.62f) : Ui.Ink);
    }
}
