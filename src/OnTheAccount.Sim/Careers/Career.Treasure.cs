namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public const int LegendReward = 5000;

    // Use an independent stream. Looking at a sketch must never change the wind, traffic or next battle.
    private void DrawTreasures(ulong seed)
    {
        var random = new SimRandom(seed ^ 0x8DCE319F4B27AC41UL);
        var chart = Rules.Chart;
        var start = chart.Places[Rules.Data.Start.Port];
        var marks = chart.Marks;
        var left = marks.Keys.OrderBy(k => (chart.Aim(k) - start).Length).ToList();
        for (var i = 0; i < TreasureHunt.Count; i++)
        {
            var water = TreasureHunt.Offshore(i);
            var pool = left.Where(k => marks[k].Offshore() == water).Take(i < 2 ? 4 : int.MaxValue).ToArray();
            var mark = pool[(int)(random.NextDouble() * pool.Length)];
            left.Remove(mark);
            var (reference, choices) = SketchPoints(mark);
            var hunt = new TreasureHunt
            {
                Id = i, Seed = random.NextULong(), Mark = mark, Reference = reference,
                Options = choices.OrderBy(_ => random.NextULong()).ToArray(),
            };
            SetBearings(hunt);
            State.Treasures.Add(hunt);
        }
    }

    // The three letters should be distinguishable by compass alone, even on a small screen.
    private (string Reference, string[] Choices) SketchPoints(string mark)
    {
        var marks = Rules.Chart.Marks;
        Vec2 Spot(string key) => marks[key].Spot();
        var target = Spot(mark);
        var nearby = marks.Keys.OrderBy(k => (Spot(k) - target).Length).ToArray();
        foreach (var from in nearby)
        {
            var origin = Spot(from);
            var span = (target - origin).Length;
            if (span < 180) continue;
            var choices = new List<string> { mark };
            foreach (var key in nearby)
            {
                var ray = Spot(key) - origin;
                if (ray.Length < span * .45 || ray.Length > span * 2.25 ||
                    choices.Any(other => Angles.Between((Spot(other) - origin).Bearing, ray.Bearing) < 34)) continue;
                choices.Add(key);
                if (choices.Count == 3) return (from, choices.ToArray());
            }
        }
        throw new InvalidDataException($"No compass bearings for {mark}.");
    }

    private void SetBearings(TreasureHunt hunt)
    {
        var marks = Rules.Chart.Marks;
        var origin = marks[hunt.Reference].Spot();
        double Ray(string key) => (marks[key].Spot() - origin).Bearing;
        hunt.Bearing = Ray(hunt.Mark);
        hunt.InkBearing = hunt.Misprint ? Ray(hunt.Options.First(k => k != hunt.Mark)) : hunt.Bearing;
    }

    private bool OwnsChart(TreasureHunt hunt) =>
        State.Treasures.ElementAtOrDefault(hunt.Id) == hunt;

    public bool HasChart(TreasureHunt hunt)
    {
        if (IsHistoryWreck(hunt)) return AvailableWreck(hunt) is not null || hunt.Solved;
        if (!OwnsChart(hunt)) return false;
        if (hunt.Legend < 0) return hunt.Price == 0 || hunt.Bought;
        return hunt.Chapter == 0 ? State.Treasures.Any(h => h.Legend < 0 && h.Solved) : State.Treasures[hunt.Id - 1].Solved;
    }

    public Reply BuyChart(TreasureHunt hunt)
    {
        if (!OwnsChart(hunt) || hunt.Price == 0 || hunt.Bought) return Reply.No("That chart is not for sale.");
        if (State.InPort is null || !CanSave) return Reply.No("Ask a pilot in port.");
        if (Purse < hunt.Price) return Reply.No("The pilot wants payment up front.");
        Spend(hunt.Price);
        hunt.Bought = true;
        var text = $"Bought the pilot’s copy of {hunt.Title} for {hunt.Price} pesos.";
        Note(LogKind.Trade, text);
        return Reply.Yes(text);
    }

    public Reply CheckBearing(TreasureHunt hunt)
    {
        if (!HasChart(hunt) || hunt.Matched || !hunt.Misprint || hunt.Corrected)
            return Reply.No("There is no doubtful line to check.");
        if (State.InPort is null || !CanSave) return Reply.No("Compare the torn sheet with a pilot’s book in port.");
        hunt.Corrected = true;
        var text = $"The pilot crosses out {hunt.InkBearing:000}° and draws a new line at {hunt.Bearing:000}° from {PlaceName(hunt.Reference)}.";
        Note(LogKind.Port, text);
        return Reply.Yes(text);
    }

    public Reply MatchTreasure(TreasureHunt hunt, string mark)
    {
        if (!CanSave || !HasChart(hunt) || hunt.Matched || !hunt.Options.Contains(mark))
            return Reply.No("That chart is closed.");
        if (mark != hunt.Mark)
            return Reply.No(hunt.Misprint && !hunt.Corrected
                ? "The ink runs across a fold. Ask a pilot in port to check this bearing."
                : "The coast does not fit. Compare the bearing from the compass rose.");
        hunt.Matched = true;
        var text = $"{hunt.Title} · The outline fits {PlaceName(mark)}. Sail to the marked approach.";
        Note(LogKind.Sea, text);
        return Reply.Yes(text);
    }

    public bool AtTreasure(TreasureHunt hunt) => hunt.Matched && !hunt.Solved && CanSave && AtSea && Player.Fate == Fate.Afloat &&
        HasChart(hunt) && (Rules.Chart.Aim(hunt.Mark) - Player.Position).Length <= 90;

    public IEnumerable<TreasureHunt> TreasureCourses => State.Treasures.Where(h => h.Matched && !h.Solved).Concat(HistoryWrecks());

    internal Reply RecoverTreasure(TreasureHunt hunt)
    {
        if (!AtTreasure(hunt)) return Reply.No("There is nothing to recover here.");
        var reward = TreasureValue(hunt);
        if (IsHistoryWreck(hunt)) hunt.SalvagedPesos = reward;
        hunt.Solved = true;
        Company.Chest += reward;
        State.Deeds.Plunder += reward;
        var next = IsHistoryWreck(hunt) ? "" : hunt.Legend >= 0
            ? hunt.Chapter == TreasureHunt.Chapters - 1 ? "Weigh the evidence in your journal." : "The next chart is in your journal."
            : State.Treasures.Count(h => h.Solved) == 1 ? "Four sea legends have come to light." : "";
        var text = $"{hunt.Title} · Recovered {reward:N0} pesos at {PlaceName(hunt.Mark)}. {next}".TrimEnd();
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    public Reply AnswerLegend(int legend, int answer)
    {
        if (!CanSave || legend < 0 || legend >= SeaLegends.All.Count || State.LegendsSolved.Contains(legend) ||
            State.Treasures.Any(h => h.Legend == legend && !h.Solved))
            return Reply.No("There is no open question with all five pieces of evidence.");
        var tale = SeaLegends.All[legend];
        if (answer != tale.Answer) return Reply.No("That leaves some of the evidence unexplained. Read the finds again.");
        State.LegendsSolved.Add(legend);
        Company.Chest += LegendReward;
        State.Deeds.Plunder += LegendReward;
        GiveWord(4, $"You traced {tale.Title} to its source");
        var text = $"{tale.Title} · The pilots paid {LegendReward:N0} pesos for your account.";
        Note(LogKind.Name, text);
        return Reply.Yes(text);
    }

    private void ValidateTreasures()
    {
        var marks = Rules.Chart.Marks;
        var visited = new HashSet<string>();
        if (State.Treasures.Count != TreasureHunt.Count) throw new InvalidDataException("The packet of charts is incomplete.");
        for (var i = 0; i < State.Treasures.Count; i++)
        {
            var hunt = State.Treasures[i];
            if (hunt.Id != i || hunt.SalvagedPesos is not null || !visited.Add(hunt.Mark) || !marks.TryGetValue(hunt.Mark, out var point) || point.Offshore() != hunt.AtSea ||
                !marks.ContainsKey(hunt.Reference) || hunt.Options.Length != 3 || hunt.Options.Distinct().Count() != 3 ||
                !hunt.Options.Contains(hunt.Mark) || hunt.Options.Any(k => k == hunt.Reference || !marks.ContainsKey(k)) ||
                hunt.Bought && hunt.Price == 0 || hunt.Corrected && !hunt.Misprint || hunt.Solved && !hunt.Matched ||
                (hunt.Matched || hunt.Corrected) && !HasChart(hunt))
                throw new InvalidDataException("A torn chart has lost its bearings or its history.");
            SetBearings(hunt);
            ValidateExpedition(hunt);
            ValidateSalvage(hunt);
        }
        if (State.LegendsSolved.Any(n => n < 0 || n >= SeaLegends.All.Count || State.Treasures.Any(h => h.Legend == n && !h.Solved)))
            throw new InvalidDataException("A sea legend is missing its evidence.");
    }
}
