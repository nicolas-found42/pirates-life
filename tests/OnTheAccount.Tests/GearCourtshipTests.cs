using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class GearCourtshipTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    public void Acceptance_into_courtship_grants_the_contacts_equipment_once(int before, int after)
    {
        var (career, contact) = MeetMara();
        Act(career, contact, "gift");
        if (before > 0) career.State.Equipment[Gear.Rutter] = before;
        Assert.False(career.ChoosePartner(contact, "court").Done);

        career.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Call(career, contact.Correspondent);
        Act(career, contact, "favour");
        Call(career, contact.Port);
        Assert.False(career.ChoosePartner(contact, "court").Done);
        Act(career, contact, "invitation");
        Act(career, contact, "court");
        Assert.Equal(Relationship.Courtship, career.PartnerStatus(contact));
        Assert.Equal(after, career.Tier(Gear.Rutter));

        var loaded = Career.Load(GameData.Rules, career.Save(), "Mara's gift");
        Assert.Equal(after, loaded.Tier(Gear.Rutter));
        Assert.False(loaded.ChoosePartner(contact, "court").Done);
        Assert.Equal(after, loaded.Tier(Gear.Rutter));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Jewelry_satisfies_the_gift_without_cash_and_is_given_away(int tier)
    {
        var (career, contact) = MeetMara();
        career.Company.Chest = 0;
        career.Company.Fortune = 0;
        Assert.False(career.ChoosePartner(contact, "gift").Done);
        Assert.False(career.ChoosePartner(contact, "jewelry").Done);

        career.State.Equipment[Gear.Jewelry] = tier;
        var word = career.State.Renown.Word;
        Act(career, contact, "jewelry");
        Assert.Equal(0, career.Tier(Gear.Jewelry));
        Assert.Equal(0, career.Purse);
        Assert.True(career.PartnerRecord(contact)!.Gift);
        Assert.False(career.ChoosePartner(contact, "jewelry").Done);
        Assert.False(career.ChoosePartner(contact, "gift").Done);
        Assert.False(career.ChoosePartner(contact, "court").Done);
        Assert.Equal(tier == 2, career.State.Renown.Word > word);

        var loaded = Career.Load(GameData.Rules, career.Save(), "Mara's keepsake");
        Assert.True(loaded.PartnerRecord(contact)!.Gift);
        Assert.Equal(0, loaded.Tier(Gear.Jewelry));
    }

    private static (Career Career, PartnerProfile Contact) MeetMara()
    {
        var career = NationTests.Start();
        var contact = career.Rules.Data.Partners.Single(p => p.Id == "vale");
        Act(career, contact, "meet");
        Act(career, contact, "private");
        return (career, contact);
    }

    private static void Act(Career career, PartnerProfile contact, string choice)
    {
        var reply = career.ChoosePartner(contact, choice);
        Assert.True(reply.Done, reply.Text);
    }

    private static void Call(Career career, string port)
    {
        var reply = NationTests.Call(career, port);
        Assert.True(reply.Done, reply.Text);
    }
}
