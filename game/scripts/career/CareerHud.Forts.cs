using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CareerHud
{
    private string FortHint(CareerStage fortStage)
    {
        if (World.Engagement is not null || fortStage.FortHere is not { } port) return "";
        return Career.State.Ports[port].Fort > 0 ? "[fort]  Survey the defences" : "[fort]  Plan the landing";
    }

    private bool TryShowBattery(Ship target)
    {
        if (!target.IsBattery || Career.Bombarding is not { } port)
        {
            hers.Visible = true;
            herView.AddThemeColorOverride("font_color", Ui.Ink);
            return false;
        }

        var site = Career.BatteryAt(port);
        var gap = (site.Position - Player.Position).Length;
        var shore = Career.Rules.Chart;
        var inReach = gap <= site.Range;
        var covers = site.Covers(Player.Position);
        var screened = covers && !site.HasLine(shore, Player.Position);
        var safe = !inReach ? "Outside gun range" : !covers ? "In the battery's blind spot" : screened ? "Land screens your ship" : "Within the battery's firing arc";
        var shallows = shore.FromShoal(Player.Position) <= 0 || shore.FromShoal(Player.Position + Vec2.FromBearing(Player.Heading, 42)) <= 0;
        var guns = target.Guns / 2;
        herFlag.Texture = Flags.Of(Career.RulerOf(port));
        herWhat.Text = $"Battery of {Career.PlaceName(port)}\n{gap:0} m off · {guns} guns";
        herView.Visible = true;
        herView.Text = $"{safe}\nWorks {Career.State.Ports[port].Fort}/100 · Gun crew {target.Crew:0}\n{(int)(target.Loaded / 2)} of {guns} loaded"
            + (shallows ? "\n! Shallows under or ahead of you" : "");
        herView.AddThemeColorOverride("font_color", covers && !screened ? Ui.Red : Ui.Ink);
        doubt.Visible = false;
        hers.Visible = false;
        return true;
    }
}
