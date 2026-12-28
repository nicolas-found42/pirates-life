using Godot;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>Loads models and pictures from res://art while the game runs. Each file is read once.</summary>
public static class Art
{
    private static readonly Dictionary<string, Node3D> Models = [];
    private static readonly Dictionary<string, Texture2D> Pictures = [];

    /// <summary>A copy of a model, such as "ships/sloop". Meshes and materials are shared between copies.</summary>
    public static Node3D Model(string name)
    {
        if (!Models.TryGetValue(name, out var model))
        {
            using var document = new GltfDocument();
            using var state = new GltfState();
            var bytes = FileAccess.GetFileAsBytes($"res://art/{name}.glb");
            if (bytes.Length == 0 || document.AppendFromBuffer(bytes, "", state) != Error.Ok || document.GenerateScene(state) is not Node3D made)
                throw new InvalidOperationException($"Could not load res://art/{name}.glb. Run tools/blender/build to make it again.");
            foreach (var mesh in Meshes(made))
                for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                    if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D material)
                    {
                        material.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon;
                        material.VertexColorUseAsAlbedo = true;
                    }

            Models[name] = model = made;
        }

        return (Node3D)model.Duplicate();
    }

    /// <summary>Lets go of everything, so that the game closes cleanly.</summary>
    public static void Forget()
    {
        foreach (var model in Models.Values) model.Free();
        Models.Clear();
        Pictures.Clear();
    }

    public static IEnumerable<MeshInstance3D> Meshes(Node under)
    {
        if (under is MeshInstance3D mesh) yield return mesh;
        foreach (var child in under.GetChildren())
            foreach (var found in Meshes(child)) yield return found;
    }

    /// <summary>A picture, such as "scenes/tavern.jpg".</summary>
    public static Texture2D Picture(string name)
    {
        if (Pictures.TryGetValue(name, out var picture)) return picture;
        var image = new Image();
        var bytes = FileAccess.GetFileAsBytes($"res://art/{name}");
        var read = name.EndsWith(".png") ? image.LoadPngFromBuffer(bytes) : image.LoadJpgFromBuffer(bytes);
        if (read != Error.Ok) throw new InvalidOperationException($"Could not load res://art/{name}. Run tools/blender/build to make it again.");
        image.GenerateMipmaps();
        return Pictures[name] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Gives every surface that uses a material a repainted copy of it.</summary>
    public static void Repaint(Node model, string material, Action<BaseMaterial3D> change)
    {
        BaseMaterial3D? copy = null;
        foreach (var mesh in Meshes(model))
            for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D found && found.ResourceName == material)
                {
                    if (copy is null) change(copy = (BaseMaterial3D)found.Duplicate());
                    mesh.SetSurfaceOverrideMaterial(i, copy);
                }
    }
}
