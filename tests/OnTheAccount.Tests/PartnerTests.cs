using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PartnerTests
{
    [Fact]
    public void A_confidence_matters_and_letters_arrive_at_a_second_port()
    {
        var career = NationTests.Start();
        var contact = Contact(career, "vale");
        Take(career, contact, "meet");
        Take(career, contact, "public");
        Assert.Equal(Confidence.Shared, career.PartnerRecord(contact)!.Memory);
        Assert.Null(career.TrustedPartnerName);
        Assert.False(career.ChoosePartner(contact, "court").Done);
        Take(career, contact, "reconcile");
        Assert.Equal(contact.Name, career.TrustedPartnerName);
        Take(career, contact, "gift");
        Assert.False(career.ChoosePartner(contact, "gift").Done);
        var cargo = (double)contact.FavourTons;
        career.Company.Cargo[contact.FavourGood] = cargo;
        Assert.False(career.ChoosePartner(contact, "favour").Done);
        Call(career, contact.Correspondent);
        Take(career, contact, "favour");
        Assert.Equal(0, career.Company.Cargo[contact.FavourGood]);
        Call(career, contact.Port);
        if (career.PartnerChoices(contact).Any(choice => choice.Key == "invitation" && choice.Closed is null))
            Take(career, contact, "invitation");
        Take(career, contact, "court");
        Assert.False(career.ChoosePartner(contact, "write").Done);
        Call(career, contact.Correspondent);
        Take(career, contact, "write");
        Assert.False(career.ChoosePartner(contact, "read").Done);

        var saved = career.Save();
        var loaded = Career.Load(GameData.Rules, saved, "Letter at Petit-Goâve");
        Assert.Equal(saved, loaded.Save());
        loaded.Pass(Math.Ceiling(loaded.PartnerRecord(contact)!.LetterDue - loaded.Day));
        Take(loaded, contact, "read");
        Assert.False(loaded.ChoosePartner(contact, "read").Done);
        Assert.Equal(Relationship.Courtship, loaded.PartnerStatus(contact));
        loaded.Pass(7);
        Assert.Equal(Relationship.Crisis, loaded.PartnerStatus(contact));
    }

    [Fact]
    public void Mediation_and_betrayal_change_the_watch_and_marriage_is_once_per_career()
    {
        var career = NationTests.Start();
        var contact = ReadyForCrisis(career, "vale");
        Take(career, contact, "help");
        Take(career, contact, "marry");
        Assert.Contains(contact.Name, career.PartnerEpilogue);
        var local = career.State.Ports[contact.Correspondent];
        local.Heat = 65;
        Take(career, contact, "mediation");
        Assert.Equal(20, local.Heat);
        Assert.False(career.ChoosePartner(contact, "mediation").Done);

        var next = ReadyForCrisis(career, "woods");
        Take(career, next, "help");
        Assert.False(career.ChoosePartner(next, "commit").Done);
        Call(career, contact.Port);
        var word = career.State.Renown.Word;
        var fortune = career.Company.Fortune;
        var heat = local.Heat;
        Take(career, contact, "betray");
        Assert.Equal(fortune + 250, career.Company.Fortune);
        Assert.Equal(heat + 45, local.Heat);
        Assert.True(career.State.Renown.Word < word);
        Assert.False(career.ChoosePartner(contact, "news").Done);
        Assert.False(career.ChoosePartner(contact, "betray").Done);

        var loaded = Career.Load(GameData.Rules, career.Save(), "One marriage");
        Call(loaded, next.Port);
        Assert.False(loaded.ChoosePartner(next, "marry").Done);
        Take(loaded, next, "commit");
        Assert.Equal(Relationship.Partners, loaded.PartnerStatus(next));
        Assert.Equal(contact.Id, loaded.State.MarriedOnce);
    }

    [Fact]
    public void A_missed_crisis_cannot_be_bought_back_and_the_contact_moves_on()
    {
        var career = NationTests.Start();
        var contact = ReadyForCrisis(career, "vale");
        career.Pass(120);
        Assert.Null(career.TrustedPartnerName);
        Assert.False(career.ChoosePartner(contact, "help").Done);
        Assert.False(career.ChoosePartner(contact, "marry").Done);
        Take(career, contact, "friend");
        Assert.Equal(Relationship.Friends, career.PartnerStatus(contact));
        Assert.False(career.ChoosePartner(contact, "court").Done);
    }

    [Fact]
    public void Partner_news_populates_the_existing_dated_port_report()
    {
        var career = NationTests.Start();
        var contact = Contact(career, "vale");
        Take(career, contact, "meet");
        Take(career, contact, "private");
        Take(career, contact, "news");
        var report = Assert.IsType<Report>(career.Knows(contact.Correspondent));
        Assert.Equal(contact.Name, report.Source);
        Assert.Equal((int)career.Day, report.Day);
        Assert.False(career.ChoosePartner(contact, "news").Done);
    }

    [Fact]
    public void A_title_in_Mara_s_contact_network_can_open_and_withdraw_an_invitation_without_erasing_trust()
    {
        var career = NationTests.Start();
        var contact = Contact(career, "vale");
        Take(career, contact, "meet");
        Take(career, contact, "private");
        Take(career, contact, "gift");
        career.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Call(career, contact.Correspondent);
        Take(career, contact, "favour");
        Call(career, contact.Port);

        var recognizedAt = career.InvitationPort(contact);
        var service = career.With(career.RulerOf(recognizedAt));
        Assert.Null(career.PartnerChoices(contact).Single(choice => choice.Key == "invitation").Closed);
        Assert.NotNull(career.PartnerChoices(contact).Single(choice => choice.Key == "court").Closed);
        service.Rank = 1;
        Assert.Null(career.PartnerChoices(contact).Single(choice => choice.Key == "court").Closed);
        service.Rank = 0;
        Assert.Equal(contact.Name, career.TrustedPartnerName);
        Assert.Equal(Relationship.Confidant, career.PartnerStatus(contact));
        Assert.Contains(career.PlaceName(recognizedAt),
            career.PartnerChoices(contact).Single(choice => choice.Key == "court").Closed);
        Take(career, contact, "invitation");
        Take(career, contact, "court");
    }

    [Theory]
    [InlineData("dispute-face", 8, 0)]
    [InlineData("dispute-negotiate", 0, 90)]
    [InlineData("dispute-leave", 0, 0)]
    public void Returning_after_succession_preserves_trust_and_each_dispute_resolution_has_a_distinct_cost(
        string choice, int addedHeat, int charge)
    {
        var career = NationTests.Start();
        var contact = ReadyForCrisis(career, "vale");
        var initialPurse = career.Purse;
        var initialHeat = career.State.Ports[contact.Port].Heat;
        Take(career, contact, choice);
        Assert.Equal(initialPurse - charge, career.Purse);
        Assert.Equal(initialHeat + addedHeat, career.State.Ports[contact.Port].Heat);

        career.State.Ports[contact.Port].Governor = "The incoming harbour keeper";
        Call(career, contact.Port);
        Assert.Contains(career.Log, line => line.Text.Contains("The incoming harbour keeper", StringComparison.Ordinal)
            && line.Text.Contains(contact.Name, StringComparison.Ordinal));
        career = Career.Load(career.Rules, career.Save(), "A change in harbour rule");
        Assert.Equal(contact.Name, career.TrustedPartnerName);
        Assert.DoesNotContain(career.PartnerChoices(contact), action => action.Key.StartsWith("dispute-", StringComparison.Ordinal));
        Take(career, contact, "help");
        Take(career, contact, "commit");
        Take(career, contact, "expedition-lead");
        Assert.Contains(career.LostCities, city => city.Informants.Contains($"contact:{contact.Id}"));
        Assert.False(career.ChoosePartner(contact, "expedition-lead").Done);
    }

    [Fact]
    public void An_unearned_marriage_cannot_be_loaded()
    {
        var career = NationTests.Start();
        var contact = Contact(career, "vale");
        Take(career, contact, "meet");
        var record = career.PartnerRecord(contact)!;
        record.Relationship = Relationship.Married;
        career.State.MarriedOnce = record.Id;
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, career.Save(), "Unfinished relationship"));
    }

    private static PartnerProfile ReadyForCrisis(Career career, string id)
    {
        var p = Contact(career, id);
        if (career.State.InPort != p.Port) Call(career, p.Port);
        career.Company.Fortune = 6500;
        Take(career, p, "meet");
        Take(career, p, p.Preference == Confidence.Kept ? "private" : "public");
        Take(career, p, "gift");
        career.Company.Cargo[p.FavourGood] = p.FavourTons;
        Call(career, p.Correspondent);
        Take(career, p, "favour");
        Call(career, p.Port);
        if (career.PartnerChoices(p).Any(choice => choice.Key == "invitation" && choice.Closed is null))
            Take(career, p, "invitation");
        Take(career, p, "court");
        Call(career, p.Correspondent);
        Take(career, p, "write");
        career.Pass(Math.Ceiling(career.PartnerRecord(p)!.LetterDue - career.Day));
        Take(career, p, "read");
        Call(career, p.Port);
        career.Pass(7);
        return p;
    }

    private static PartnerProfile Contact(Career career, string id) => career.Rules.Data.Partners.Single(p => p.Id == id);

    private static void Call(Career career, string port)
    {
        var reply = NationTests.Call(career, port);
        Assert.True(reply.Done, reply.Text);
    }

    private static void Take(Career career, PartnerProfile contact, string key)
    {
        var reply = career.ChoosePartner(contact, key);
        Assert.True(reply.Done, $"{contact.Name}, {key}. {reply.Text}");
    }
}
