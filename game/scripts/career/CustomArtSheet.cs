using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Both pieces of cloth are tried on the same hull. The ship at sea keeps its previous colours until Apply.</summary>
public partial class CustomArtSheet(string hull) : Sheet
{
    private string? flag = Options.Now.CustomFlagPath, sail = Options.Now.CustomSailPath;
    private readonly string[] hulls = [.. Session.Rules.Ships.Keys];

    protected override string Title => "Flag and sail";
    protected override string Subtitle => "Try both designs before fitting them. Only your personal ensign changes.";
    protected override (float Left, float Right) Place => (0.16f, 0.84f);

    private string? Problem(Texture2D? flagArt, Texture2D? sailArt) =>
        CustomArtStaging.ValidatePair(flag, sail, path =>
            string.Equals(path, flag, StringComparison.Ordinal) ? flagArt is not null
            : string.Equals(path, sail, StringComparison.Ordinal) ? sailArt is not null
            : Flags.ReadTexture(path) is not null);

    protected override void Fill()
    {
        var type = Session.Rules.Ships[hull];
        var row = Row();
        if (row.Button("‹ Previous", () => Turn(-1), 17) is InkButton prevBtn) prevBtn.SetCompact(104 * Ui.Scale);
        row.Text(type.Name, 21).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (row.Button("Next ›", () => Turn(1), 17) is InkButton nextBtn) nextBtn.SetCompact(90 * Ui.Scale);
        var custom = Flags.ReadTexture(flag);
        var flagArt = custom ?? Flags.DefaultYours;
        var sailArt = Flags.ReadTexture(sail);
        var preview = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 240) };
        Body.AddChild(preview);
        var view = new SubViewport { OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        preview.AddChild(view);
        view.FindWorld3D().Environment = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("fff2d8"), AmbientLightEnergy = .85f,
        };
        var ship = new Ship(0, type, default, 0) { Kind = hull };
        var model = new ShipView(ship, hull, new Livery(new Color("a8472c"), flagArt, sailArt));
        view.AddChild(model);
        model.Show(1, 0, 0, CustomArtPreviewFraming.PreviewWindFromDegrees, CustomArtPreviewFraming.PreviewWindStrength, 1);
        var length = (float)type.Length;
        var boundsPoints = VisibleBoundsPoints(model);
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal };
        view.AddChild(camera);
        void FitCamera()
        {
            if (view.Size.X <= 0 || view.Size.Y <= 0) return;
            var aspect = (float)view.Size.X / view.Size.Y;
            var framed = CustomArtPreviewFraming.Fit(boundsPoints, aspect, length);
            camera.Size = framed.OrthographicSize;
            camera.LookAtFromPosition(
                new Vector3(framed.Position.X, framed.Position.Y, framed.Position.Z),
                new Vector3(framed.Target.X, framed.Target.Y, framed.Target.Z),
                Vector3.Up);
            view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        FitCamera();
        view.SizeChanged += FitCamera;
        view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 120, 0), LightEnergy = 1.25f });
        var cloth = Row();
        cloth.Icon(flagArt, 40);
        ClothName(Path.GetFileName(flag) ?? "Hourglass");
        if (sailArt is not null) cloth.Icon(sailArt, 40);
        ClothName(Path.GetFileName(sail) ?? "Plain sail");

        void ClothName(string name)
        {
            var label = cloth.Text(name, 16);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        if (Options.Now.ClearFlags) Write("High-contrast national flags remain on. Your own flag shows only under personal colours.", 16);
        if (Problem(custom, sailArt) is { } error) Write(error, 17, Ui.Red);
        Choice("Apply both designs", () =>
        {
            if (Problem(Flags.ReadTexture(flag), Flags.ReadTexture(sail)) is { } message) { Say(Reply.No(message)); return; }
            Flags.ClearCustomCache();
            Options.Change(o => (o.CustomFlagPath, o.CustomSailPath) = (flag, sail));
            Back();
        });
        Choice("Cancel", Back);
        Choice("Preview plain sails and the hourglass", () => Select(null, null));
        Choice("Try the compass and sun samples", () =>
        {
            var pair = Flags.CreateSampleCustomArt();
            Select(pair.FlagPath, pair.SailPath);
        });
        Write($"Add PNG, TGA, DDS, JPG or WebP images to {Flags.CustomArtDirectory}", 16, Ui.Faded);
        foreach (var file in Flags.ListCustomImages())
        {
            var choice = Row();
            var name = choice.Text(Path.GetFileName(file), 17);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (choice.Button(flag == file ? "✓ Flag" : "Flag", () => Select(file, sail), 17) is InkButton flagBtn) flagBtn.SetCompact(78 * Ui.Scale);
            if (choice.Button(sail == file ? "✓ Sail" : "Sail", () => Select(flag, file), 17) is InkButton sailBtn) sailBtn.SetCompact(78 * Ui.Scale);
        }
    }

    private static List<PreviewPoint> VisibleBoundsPoints(Node3D model)
    {
        var points = new List<PreviewPoint>();
        foreach (var mesh in Art.Meshes(model))
        {
            if (!mesh.IsVisibleInTree() || mesh.Mesh is null || mesh.Mesh.GetSurfaceCount() == 0) continue;
            var box = mesh.GetAabb();
            var xform = mesh.GlobalTransform;
            for (var i = 0; i < 8; i++)
            {
                var p = xform * box.GetEndpoint(i);
                points.Add(new PreviewPoint(p.X, p.Y, p.Z));
            }
        }
        return points;
    }

    private void Select(string? nextFlag, string? nextSail)
    {
        (flag, sail) = (nextFlag, nextSail);
        Hush();
        RefreshPage();
    }

    public override void Turn(int by)
    {
        hull = hulls[(Array.IndexOf(hulls, hull) + by + hulls.Length) % hulls.Length];
        RefreshPage();
    }
}
