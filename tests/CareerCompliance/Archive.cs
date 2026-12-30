using System.Text.Json.Nodes;
using OnTheAccount.Sim;
using OnTheAccount.Tests;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Archives(string output) => Epilogues().Concat(SaveRecovery(output));

    private static IEnumerable<Observation> Epilogues()
    {
        var starting = Start();
        starting.Company.Chest = 1000;
        starting.State.Wound = 3;
        Done(starting.OpenAccount());
        StageAccountPage(starting, Subscriber.Insurer, SubscriberVerdict.Expose);
        Done(starting.Retire());
        var quiet = EndingOf(Reopen(starting));
        yield return new("CAR-027.career.quiet-retirement", null,
            new object[] { quiet.Occupation ?? "absent", quiet.Score < 10 },
            "Retire after modest first voyage proceeds and one inquiry page, then reopen and read the retained occupation and score.",
            new object[] { "Ferry hand", true });

        var home = Start();
        Done(home.RecruitOfficer(home.Candidates.First()));
        var officer = home.State.Officers.Single();
        officer.Loyalty = 85;
        home.Company.Fortune = 100000;
        Done(home.LeavePort());
        var cove = Career.Coves[0];
        home.Stand(home.Rules.Chart.Aim(cove.Mark), 0);
        Done(home.FoundHideout(cove));
        home.Company.Chest = 1000;
        Done(home.Retire());
        var ending = EndingOf(home);
        yield return new("CAR-028.career.cove-and-officer-companions", null,
            new object[] { ending.Residence ?? "absent",
                ending.Companions?.Any(value => value.StartsWith(officer.Name, StringComparison.Ordinal)) == true,
                quiet.Residence ?? "absent", quiet.Companions?.Single() ?? "absent" },
            "Retire at a cove created in play with a loyal hired officer, then compare Tortuga retirement with the veteran-shipmate fallback.",
            new object[] { cove.Name, true, "Tortuga", "veteran shipmates of the Good Intent" });

        var crown = Start(home: true);
        crown.State.Standing[Nation.England] = 25;
        Done(crown.AcceptHonour());
        Done(crown.AcceptHonour());
        var promotionDate = crown.Date;
        var treasure = crown.State.Treasures.First();
        Done(crown.MatchTreasure(treasure, treasure.Mark));
        Done(crown.LeavePort());
        crown.Stand(crown.Rules.Chart.Aim(treasure.Mark), 0);
        for (var step = 0; step < 9 && !treasure.Solved; step++)
            Done(crown.FollowExpedition(treasure, crown.ExpeditionRoutes(treasure).First(route => !route.Searched).Index));
        if (!treasure.Solved) throw new InvalidOperationException("The chart expedition did not recover its treasure.");
        Call(crown, "barbados");
        crown.Company.Chest = 12000;
        Done(crown.Retire());
        crown = Reopen(crown);
        var crownEnding = EndingOf(crown);
        var rank = crown.AchievementRecaps().Single(item => item.Category == "Rank & Estate");
        var chart = crown.AchievementRecaps().Single(item => item.Category == "Treasures");
        yield return new("CAR-029.career.ceremony-and-text-recaps", null,
            new object[] { rank.Title, rank.Date == promotionDate,
                crown.PromotionCeremonies.Any(ceremony => ceremony.Id == rank.CeremonyId && ceremony.Rank == 2),
                chart.CeremonyId is null, chart.Detail.Contains("Recovered", StringComparison.Ordinal) },
            "Acquire two ranks through their governor actions, recover a chart treasure and retire and reopen. Compare the last rank recap's real ceremony link with the text-only treasure recap.",
            new object[] { "Captain of England", true, true, true, true });
        yield return new("CAR-041.career.retirement-estate", null,
            new object[] { crownEnding.LandAcres, crownEnding.ProtectedSavings,
                crownEnding.Lines.Any(line => line.Contains("50 acres", StringComparison.Ordinal)),
                crownEnding.Lines.Any(line => line.Contains("2,250 pesos locked", StringComparison.Ordinal)) },
            "Retire at the governor's port after earning the captain grant and paying out the 12,000-peso voyage. The real ending retains both exact estate and protected savings.",
            new object[] { 50, 2250, true, true });
        yield return new("CAR-042.career.strongest-crown-title", null,
            crownEnding.Lines.Any(line => line.Contains("England brought you the rank of Captain", StringComparison.Ordinal)),
            "Retirement narrative after live English commissions names the crown and the highest awarded rank.", true);

        var verdict = Start();
        Done(verdict.OpenAccount());
        foreach (var id in Enum.GetValues<Subscriber>()) StageAccountPage(verdict, id, SubscriberVerdict.Blackmail);
        verdict.State.Account.Identified = true;
        verdict.State.Account.Hunts[Subscriber.Insurer].WitnessSafeguarded = true;
        Done(verdict.SettleAccount(AccountEnding.Blackmail));
        var expectedVerdict = verdict.AccountEpilogue;
        verdict.Company.Chest = 1000;
        Done(verdict.Retire());
        var settled = EndingOf(Reopen(verdict));
        yield return new("CAR-047.career.account-verdict-and-witness", null,
            new object[] { quiet.Lines.Any(line => line.Contains("1 of its 5 pages", StringComparison.Ordinal)),
                quiet.Lines.Any(line => line.Contains("still recovering", StringComparison.Ordinal)),
                settled.Occupation ?? "absent", settled.Lines.Contains(expectedVerdict),
                settled.Lines.Any(line => line.Contains("Mara Bell", StringComparison.Ordinal)) },
            "Retire from an unfinished one-page fixture with a wound, and after committing the real Blackmail verdict from a complete five-page fixture with a safeguarded witness.",
            new object[] { true, true, "Broker", true, true });
    }

    private static void StageAccountPage(Career career, Subscriber id, SubscriberVerdict verdict)
    {
        var hunt = career.State.Account.Hunts[id];
        hunt.Witness = true;
        hunt.Attempts = 1;
        hunt.Repetitions = 1;
        hunt.LastMove = FaceOffApproach.Bargain;
        hunt.Verdict = verdict;
    }

    private static CareerEnding EndingOf(Career career) =>
        career.Epilogue ?? throw new InvalidOperationException("The retirement did not produce an epilogue.");

    private static IEnumerable<Observation> SaveRecovery(string output)
    {
        const string captain = "Inés de Soto";
        var directory = Path.Combine(output, "recovery-archives");
        var saves = new SaveFolder(directory);
        var c = new Career(GameData.Rules, 84, singleSave: true, captain: captain);
        var other = new Career(GameData.Rules, 17, captain: "Renée de Soto");
        var original = c.Save();
        var otherSource = other.Save();
        saves.Write(captain, original);
        saves.Write(other.State.Captain, otherSource);
        var diskPath = Path.Combine(directory, SaveFolder.FileStem(captain) + ".career");
        File.WriteAllText(diskPath + ".unfinished", "{");
        var interrupted = saves.Read(captain) == original;
        Done(c.RenameFleetVessel(null, "Second voyage marker"));
        var current = c.Save();
        saves.Write(captain, current);
        var summarizesLatest = saves.Describe(captain, c.StartYear).Contains("Second voyage marker", StringComparison.Ordinal);
        var predecessorRecorded = saves.All.Single(entry => entry.Name == captain).HasPrevious;
        File.WriteAllText(diskPath, "{");
        var damaged = saves.Describe(captain, c.StartYear).Contains("Cannot read", StringComparison.Ordinal)
            && LoadRejected(c.Rules, saves.Read(captain), "damaged");
        var previous = Career.Load(c.Rules, saves.Read(captain, previous: true), "Previous checkpoint");
        yield return new("SYT-006.career.interruption-and-damaged-latest", null,
            new[] { interrupted, summarizesLatest, predecessorRecorded, damaged, previous.Save() == original,
                saves.Read(other.State.Captain) == otherSource },
            "Simulate a partially written file next to a valid checkpoint, then write a real newer checkpoint and damage its latest record. The previous version remains playable and the second captain is undisturbed.",
            new[] { true, true, true, true, true, true });
        yield return new("SYT-007.career.single-save-profile-restored", null,
            new[] { previous.State.SingleSave, Reopen(other).State.SingleSave },
            "Reopen the single-save captain from the previous version and a separate ordinary captain from their main save. This covers persistent mode, separately from menu restrictions.",
            new[] { true, false });

        var slot = $"{captain} - {c.Date:d MMMM yyyy}";
        var first = saves.NewSlot(slot);
        saves.Write(first, original);
        var second = saves.NewSlot(slot);
        saves.Write(second, current);
        var third = saves.NewSlot(slot);
        yield return new("SYT-006.career.same-day-manual-save-names", null,
            new[] { first, second, third, Career.Load(c.Rules, saves.Read(second), second).State.Flagship },
            "Create two named bookings for the same captain and day, ask for a third name, and reopen the actual suffixed save.",
            new[] { slot, slot + " - 2", slot + " - 3", "Second voyage marker" });

        other.AssignCareerRecord();
        var source = other.Save();
        var imported = Career.Load(other.Rules, source, "Renée de Soto.career");
        imported.AssignImportedCareer();
        var reopened = Reopen(imported);
        var version = JsonNode.Parse(source)!.AsObject();
        version["version"] = Career.SaveVersion + 1;
        yield return new("SYT-008.career.version-and-import-identity", null,
            new[] { reopened.State.Captain == other.State.Captain, reopened.SaveNamespace != other.SaveNamespace,
                reopened.SaveNamespace == imported.SaveNamespace, other.Save() == source,
                LoadRejected(other.Rules, version.ToJsonString(), "newer version") },
            "Open a real versioned JSON document, assign its imported identity, reopen it and verify the original is intact. A crafted newer version receives the loader's specific reason.",
            new[] { true, true, true, true, true });
    }

    private static bool LoadRejected(CareerRules rules, string json, string diagnostic)
    {
        try { Career.Load(rules, json, "Archive fixture"); }
        catch (DataFileException error) { return error.Message.Contains(diagnostic, StringComparison.Ordinal); }
        return false;
    }
}
