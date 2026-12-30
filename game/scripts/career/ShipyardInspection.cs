using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

internal static class ShipyardInspection
{
    public static Control Picture(string kind, double length)
    {
        var frame = new SubViewportContainer
        {
            Stretch = true,
            CustomMinimumSize = new Vector2(0, Ui.Points(175)),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var modelName = $"ships/{kind}";
        if (!Art.HasModel(modelName)) return new Control();
        var viewport = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            Size = new Vector2I(600, 200),
        };
        frame.AddChild(viewport);
        var model = Art.Model(modelName);
        var scale = 3.5f / (float)length;
        model.Scale = Vector3.One * scale;
        model.RotationDegrees = new Vector3(0, -39, 0);
        viewport.AddChild(model);
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-42, -40, 0), LightEnergy = 1.35f });
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-26, 132, 0), LightEnergy = .65f });
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 4.5f, Position = new Vector3(5, 3.2f, 4), Current = true };
        viewport.AddChild(camera);
        camera.Transform = camera.Transform.LookingAt(Vector3.Up * 1.45f);
        return frame;
    }
}

public partial class YardRepairSheet(CareerStage stage, Prize? prize, bool guns) : CareerSheet(stage)
{
    protected override string Title => $"Work on the {prize?.Name ?? Career.State.Flagship}";
    protected override string Picture => "scenes/shipwright.jpg";

    protected override void Fill()
    {
        var work = Career.QuoteYardWork(prize, guns);
        var full = Career.QuoteYardWork(prize, guns, affordable: false);
        var share = Career.YardRepairShare(prize, guns);
        var afterLabour = Math.Max(0, Career.Purse - work.Labour);
        Write($"Hull and rig restoration · {work.Labour:0.##} of {full.Labour:0.##} pesos ({share:P0} of needed repair)", 19);
        if (guns)
            Write($"Replacement guns from remaining {afterLabour:0.##} pesos · {work.Guns} of {full.Guns} missing at {work.GunPrice:0.##} each", 18);
        else
            Write("The yard leaves your cannon as they are.", 16, Ui.Faded);
        Write($"Pay {work.Total:0.##} pesos · {work.Days:0} {(work.Days == 1 ? "day" : "days")} (1-day minimum for accepted work) · result {work.Hull:P0} hull and {work.Sails:P0} sails", 18);
        if (work.Total < full.Total)
            Write($"With the full {full.Total:0.##} pesos, the same service would take {full.Days:0} days.", 16, Ui.Faded);
        Choice("Confirm this work", () =>
        {
            var answer = Career.RepairVessel(prize, guns);
            if (!answer.Done) Say(answer);
            else
            {
                Stage.SaveNow();
                Back();
            }
        }, work.Closed);
        Choice("Cancel", Back);
    }
}

public partial class PrizeDisposalSheet(CareerStage stage, Prize prize, bool sale) : CareerSheet(stage)
{
    protected override string Title => $"{(sale ? "Sell" : "Scuttle")} the {prize.Name}";

    protected override void Fill()
    {
        var quote = Career.QuotePrizeDisposal(prize, sale);
        Write($"Fleet hold after departure · {quote.HoldAfter:0.##} tons", 19);
        Write($"Crew · {quote.Returned} hands return to the flagship. {quote.Discharged} {(sale ? "are paid off ashore" : "leave the company in boats")}.", 18);
        if (quote.Excess > .01)
            Write(sale ? $"Unload {quote.Excess:0.##} tons to make the sale possible."
                : $"{quote.Excess:0.##} tons go overboard, cheapest cargo first.", 18, Ui.Red);
        if (!sale)
            foreach (var (good, tons) in Career.CargoToShed(quote.Excess))
                Write($"{Career.Rules.Data.Goods[good].Name} · {tons:0.##} t overboard", 16, Ui.Red);
        if (Career.Skipper(prize) is { } officer)
            Write(sale ? $"Recall {officer.Name} before making the sale." : $"{officer.Name} returns to the flagship.", 17);
        if (sale)
        {
            Write($"Company chest receives {quote.Payout:N0} pesos.", 18);
            Write("Valued by hull class and condition alone; fittings and crown repair privileges do not raise the yard bid.", 16, Ui.Faded);
        }
        else Write("Free one fleet slot. No payment for the hull.", 17);
        Choice(sale ? "Confirm sale" : "Confirm scuttling", () =>
        {
            var answer = sale ? Career.SellPrize(prize) : Career.ScuttlePrize(prize);
            if (!answer.Done) Say(answer);
            else
            {
                Stage.SaveNow();
                Back();
            }
        }, quote.Closed);
        Choice("Cancel", Back);
    }
}

public partial class RenameShipSheet(CareerStage stage, Prize? prize) : CareerSheet(stage)
{
    private LineEdit? nameField;
    public override bool Typing => nameField?.HasFocus() == true;
    protected override string Title => $"Rename the {prize?.Name ?? Career.State.Flagship}";

    protected override void Fill()
    {
        Write("1–32 characters; spaces and punctuation allowed. Press Enter to confirm.", 16, Ui.Faded);
        var name = new LineEdit { Text = prize?.Name ?? Career.State.Flagship, MaxLength = 32 };
        nameField = name;
        Ui.StyleInput(name);
        Body.AddChild(name);
        void SaveName()
        {
            var answer = Career.RenameFleetVessel(prize, name.Text);
            if (!answer.Done) Say(answer);
            else
            {
                Stage.SaveNow();
                Back();
            }
        }

        name.TextSubmitted += _ => SaveName();
        Choice("Keep this name", SaveName);
        Choice("Cancel", Back);
    }
}
