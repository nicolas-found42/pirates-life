using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class AccountVoyageTests(ITestOutputHelper output)
{
    private static readonly Subscriber[] Hunts =
        [Subscriber.Insurer, Subscriber.Silver, Subscriber.Paymaster, Subscriber.Banker, Subscriber.Signature];

    [Fact]
    public void Leaving_the_account_unopened_keeps_the_open_sea_and_trade_available()
    {
        var career = NationTests.Start(23);
        Accepted(career.Buy(Good.Provisions, 1));
        Accepted(career.LeavePort());
        career.Step();
        Assert.True(career.AtSea);
        Assert.Null(career.Scene);
        Assert.Empty(career.State.Account.Hunts);
        Assert.Equal(AccountEnding.Unfinished, Reload(career).State.Account.Ending);
    }

    [Theory]
    [InlineData(AccountEnding.Revenge)]
    [InlineData(AccountEnding.Blackmail)]
    [InlineData(AccountEnding.Pardon)]
    public void The_five_hunts_lead_to_each_ending_and_sailing_can_continue(AccountEnding ending)
    {
        var career = NationTests.Start(23);
        // The fixture starts with a prosperous captain. Travelling, trade and ship battles
        // have their own tests. Here a chart position stands in for each completed passage.
        career.Company.Fortune += 12_000;
        Assert.Equal(AccountEnding.Unfinished, career.State.Account.Ending);
        Assert.False(career.SettleAccount(ending).Done);
        Accepted(career.OpenAccount());
        Assert.False(career.Pursue(Subscriber.Signature, "captain").Done);
        Assert.False(career.Pursue(Subscriber.Insurer, "confront").Done);

        for (int index = 0; index < Hunts.Length; index++)
        {
            var subject = Hunts[index];
            var verdict = (ending, index) switch
            {
                (AccountEnding.Revenge, _) => SubscriberVerdict.Settle,
                (AccountEnding.Blackmail, _) => SubscriberVerdict.Blackmail,
                (AccountEnding.Pardon, 1 or 4) => SubscriberVerdict.Settle,
                (AccountEnding.Pardon, 2) => SubscriberVerdict.Blackmail,
                _ => SubscriberVerdict.Expose,
            };
            if (subject == Subscriber.Signature)
            {
                Assert.Equal(2, career.SignatureRefugeEvidence().Count());
                Assert.True(Available(career, subject, "tailor"));
                Assert.False(career.Pursue(subject, "tailor").Done);
                Assert.False(career.State.Account.Identified);
                Accepted(career.Pursue(subject, "captain"));
                Assert.True(career.State.Account.Identified);
            }
            Call(career, Destination(career, subject));
            Accepted(career.Pursue(subject, "witness"));
            Accepted(career.Pursue(subject, "proof"));

            for (var encounter = 1; encounter <= 2; encounter++)
            {
                Approach(career, subject);
                if (WinFaceOff(career, subject, verdict))
                {
                    Assert.Equal(encounter, career.State.Account.Hunts[subject].Attempts);
                    break;
                }
            }

            Assert.Equal(verdict, career.State.Account.Hunts[subject].Verdict);
            Assert.Equal(index + 1, Hunts.Count(id => career.State.Account.Hunts.TryGetValue(id, out var caseFile) && caseFile.Verdict.HasValue));
            Assert.False(career.Pursue(subject, subject == Subscriber.Paymaster ? "dispatch" : "confront").Done);
            output.WriteLine($"{career.Date:yyyy-MM-dd} {subject} {verdict} after {career.State.Account.Hunts[subject].Attempts} encounters");
            if (index == 0)
            {
                Assert.True(career.State.SubscriberHuntUntil > career.Day);
                if (career.AccountHunter is { } hunter) Assert.Contains(hunter, career.State.Vessels);
            }
            if (index == 1) Assert.NotNull(career.State.Account.Fled);
            if (index == 2)
            {
                career = Reload(career);
                Assert.Equal(3, Hunts.Count(id => career.State.Account.Hunts.TryGetValue(id, out var caseFile) && caseFile.Verdict.HasValue));
            }
        }

        Call(career, "tortuga");
        Assert.Equal(AccountEnding.Unfinished, career.State.Account.Ending);
        if (ending == AccountEnding.Pardon)
        {
            // A player who earned a hostile reputation can still present the full account.
            career.State.Standing[Nation.England] = -90;
            Accepted(career.Hoist(new Ensign(Colours.Black)));
            Assert.True(career.Hostile(Nation.England));
            Assert.True(career.Outlawed);
            CheckRoyalAmnesty(Reload(career));
        }
        var before = career.Purse;
        Accepted(career.SettleAccount(ending));
        Assert.Equal(ending, career.State.Account.Ending);
        switch (ending)
        {
            case AccountEnding.Revenge:
                Assert.Equal(Colours.Black, career.State.Flag.Kind);
                Assert.True(career.Hostile(Nation.England));
                break;
            case AccountEnding.Blackmail:
                Assert.Equal(1_500, career.Purse - before, 6);
                Assert.True(career.State.Account.NextDividend > career.Day);
                break;
            case AccountEnding.Pardon:
                Assert.Equal(250, before - career.Purse, 6);
                Assert.Equal(Colours.Own, career.State.Flag.Kind);
                Assert.True(career.HasPardon(Nation.England));
                Assert.All(Career.Crowns, crown => Assert.False(career.Hostile(crown)));
                break;
        }
        Assert.False(career.SettleAccount(ending).Done);
        var restored = Reload(career);
        if (ending == AccountEnding.Blackmail) CheckDividend(restored);
        Accepted(restored.LeavePort());
        var tick = restored.World.Tick;
        restored.Step();
        Assert.True(restored.World.Tick > tick);
        Assert.True(restored.AtSea);
        Assert.Equal(ending, restored.State.Account.Ending);
        output.WriteLine($"{restored.Date:yyyy-MM-dd} {ending} persisted through reload and the flagship returned to sea");
    }

    private void CheckRoyalAmnesty(Career career)
    {
        career.Company.Chest = career.Company.Fortune = 0;
        var amnesty = new DateOnly(1717, 9, 1);
        career.Pass(amnesty.DayNumber - career.Date.DayNumber - 1);
        Assert.False(career.RoyalAmnesty);
        Assert.Equal(250, career.PetitionCost);
        Assert.False(career.SettleAccount(AccountEnding.Pardon).Done);
        Assert.Equal(AccountEnding.Unfinished, career.State.Account.Ending);
        career.Pass(1);
        Assert.Equal(amnesty, career.Date);
        Assert.True(career.RoyalAmnesty);
        Assert.Equal(0, career.PetitionCost);
        Accepted(career.SettleAccount(AccountEnding.Pardon));
        Assert.Equal(0, career.Purse);
        output.WriteLine("The same account cost 250 pesos on 31 August 1717 and secured a free pardon on 1 September.");
    }

    private void CheckDividend(Career career)
    {
        var due = career.State.Account.NextDividend;
        Assert.Equal(90, due - career.Day, 6);
        career.Pass(89);
        Assert.False(career.CollectDividend().Done);
        career.Pass(1);
        var before = career.Purse;
        Accepted(career.CollectDividend());
        Assert.Equal(250, career.Purse - before, 6);
        Assert.Equal(due + 90, career.State.Account.NextDividend, 6);
        Assert.False(career.CollectDividend().Done);
        output.WriteLine("Collected a single 250-peso dividend on its due date after reloading.");
    }

    private static string Destination(Career career, Subscriber subject) =>
        Assert.IsType<string>(career.AccountDestination(subject));

    private static void Call(Career career, string port)
    {
        if (career.State.InPort != port) Accepted(NationTests.Call(career, port));
    }

    private static void Approach(Career career, Subscriber subject)
    {
        var port = Destination(career, subject);
        if (subject == Subscriber.Silver)
        {
            if (career.State.InPort is not null) Accepted(career.LeavePort());
            var harbour = GameData.Chart.Map.Harbours[port];
            career.Player.MoveTo(harbour.Anchorage(), harbour.Seaward, 0);
            var battery = career.State.Ports[port];
            if (battery.Fort > 0) Assert.False(career.Pursue(subject, "confront").Done);
            battery.Fort = 0;
            Accepted(career.Pursue(subject, "confront"));
            return;
        }

        Call(career, port);
        switch (subject)
        {
            case Subscriber.Insurer:
                if (Available(career, subject, "receipt"))
                {
                    Assert.False(career.Pursue(subject, "policy").Done);
                    Assert.False(career.Pursue(subject, "confront").Done);
                    Accepted(career.Pursue(subject, "receipt"));
                }
                break;
            case Subscriber.Banker:
                if (Available(career, subject, "watch")) Accepted(career.Pursue(subject, "watch"));
                break;
            case Subscriber.Paymaster:
                if (career.PayShip is null)
                {
                    if (!Available(career, subject, "dispatch")) career.Pass(35);
                    Accepted(career.Pursue(subject, "dispatch"));
                }
                var payShip = Assert.IsType<Vessel>(career.PayShip);
                Assert.Contains(payShip, career.State.Vessels);
                Accepted(career.LeavePort());
                TrafficTests.Lay(career, payShip, GameData.Chart.Clear(new Vec2(-900, 0)), new Vec2(120, 0), payShip.To);
                career.Take(career.World.Find(payShip.Ship)!);
                return;
        }

        if (subject == Subscriber.Signature && Available(career, subject, "front"))
        {
            Assert.False(career.Pursue(subject, "confront").Done);
            Accepted(career.Pursue(subject, "front"));
            var restored = Reload(career);
            Assert.True(Available(restored, subject, "confront"));
            Assert.Equal(restored.SignatureRefugeEvidence().ToArray(), career.SignatureRefugeEvidence().ToArray());
        }
        Accepted(career.Pursue(subject, "confront"));
    }

    private static bool Available(Career career, Subscriber subject, string command) =>
        career.AccountChoices(subject).Any(choice => choice is { Closed: null } && choice.Key == command);

    private static bool WinFaceOff(Career career, Subscriber subject, SubscriberVerdict verdict)
    {
        var duel = Assert.IsType<FaceOff>(career.Scene);
        var temperament = career.Rules.Data.Subscribers[subject].Temperament;
        var moves = Enum.GetValues<FaceOffApproach>();
        var strong = moves.Single(move => FaceOff.Edge(temperament, move) == FaceOffEdge.Strong);
        var even = moves.Single(move => FaceOff.Edge(temperament, move) == FaceOffEdge.Even);
        var strongKey = strong.ToString().ToLowerInvariant();
        Assert.Equal(1.0, duel.Now!.Choices.Single(choice => choice.Key == strongKey).Chance);
        while (duel.Won < 2 && duel.Lost < 2)
        {
            var move = (duel.Won + duel.Lost) % 2 == 0 ? strong : even;
            career.Choose(move.ToString().ToLowerInvariant());
        }
        if (duel.Won < 2)
        {
            Assert.Null(career.Scene);
            return false;
        }

        career.Choose(verdict.ToString().ToLowerInvariant());
        Assert.Null(career.Scene);
        Assert.Null(career.Spoils);
        return true;
    }

    private static Career Reload(Career career)
    {
        Assert.True(career.CanSave);
        var snapshot = career.Save();
        var restored = Career.Load(career.Rules, snapshot, "The Subscribers");
        Assert.Equal(snapshot, restored.Save());
        return restored;
    }

    private static void Accepted(Reply reply) => Assert.True(reply.Done, reply.Text);
}
