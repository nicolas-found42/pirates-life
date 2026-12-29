namespace OnTheAccount.Sim;

public sealed partial class Career
{
    public static string GearEffect(Gear kind, int tier) => kind switch
    {
        Gear.Spyglass => $"Spot ships {20 * tier}% farther away in clear weather. Darkness and storms still cut sight.",
        Gear.Rutter => tier == 1 ? "Charts distant European villages." : "Charts villages, missions and pirate havens.",
        Gear.Barometer => tier == 1 ? "Adds 5% of the storm radius to the flagship’s safe edge. The core remains dangerous." : "Adds 10% of the storm radius to the flagship’s safe edge. The core remains dangerous.",
        Gear.Instrument => $"Cuts low-share discontent by {15 * tier}%. Hunger and grief still count separately.",
        Gear.Disguise => $"Use an admitted but reluctant merchant’s counter. Under merchant cover exposure falls by {7 * tier} points, and up to 3 t of supplies cost {25 - 10 * tier}% extra.",
        Gear.Medicine => $"Heal wounds {25 * tier}% faster, multiplicatively with a surgeon and the Medicine specialty. Retirement stays on the career calendar.",
        Gear.Artifact => $"Cuts the merchant’s remaining margin at independent ports and villages by {20 * tier}%. Lost City map gifts are waived without consuming the item.",
        Gear.Relic => $"Cuts the merchant’s remaining margin at missions by {20 * tier}%. Intercession costs {(tier == 1 ? 90 : 0)} and an amnesty voyage {(tier == 1 ? 110 : 0)} pesos. Lost City gifts are waived. The item stays in the chest.",
        Gear.Jewelry => tier == 1 ? "Give to a Confidant as a keepsake. The ring leaves your chest." : "Give to a Confidant to strengthen your Word. The necklace leaves your chest.",
        Gear.Lockpicks => $"Opens a town jail lock after {(tier == 1 ? "half" : "a quarter of")} the term. If retained after capture at sea, escape attempts take about {20 * tier}% less time with a {13 * tier}-point advantage before difficulty and caps.",
        Gear.Signal => $"Signal a passing ship when marooned. If retained, each attempt takes about {20 * tier}% less time with a {13 * tier}-point advantage before difficulty and caps.",
        Gear.Sword => $"+{5 * tier} points to Strike in a face-off before caps. No effect on gunfire or party strength.",
        Gear.Pistol => $"+{7 * tier} points when you Strike in the first exchange. Ready once per face-off.",
        Gear.Armor => $"After losing a Strike, protection can prevent a wound {25 * tier}% of the time. Crew losses are unchanged.",
        Gear.Jacket => $"Changing from another approach to Strike gains {4 * tier} points from freedom of movement.",
        Gear.Shoes => $"Adds {tier} courtesy {(tier == 1 ? "point" : "points")} to a public welcome, which needs 2. Ordinary ports start with 1, formal ports with 0.",
        Gear.Hat => tier == 1 ? "Opens a public introduction at less formal ports."
            : "Opens a public introduction even at a port with a formal dress requirement.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
