using System.IO.Compression;
using Godot;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

/// <summary>Loads models and pictures from res://art while the game runs. Each file is read once.</summary>
public static class Art
{
    private static readonly Dictionary<string, Node3D> Models = [];
    private static readonly Dictionary<string, Texture2D> Pictures = [];

    public static bool HasModel(string name) =>
        FileAccess.FileExists($"res://art/{name}.glb.gz") || FileAccess.FileExists($"res://art/{name}.glb");

    /// <summary>A copy of a model, such as "ships/sloop". Meshes and materials are shared between copies.</summary>
    public static Node3D Model(string name)
    {
        if (!Models.TryGetValue(name, out var model))
        {
            using var document = new GltfDocument();
            using var state = new GltfState();
            var bytes = Read(name);
            if (bytes.Length == 0 || document.AppendFromBuffer(bytes, "", state) != Error.Ok || document.GenerateScene(state) is not Node3D made)
                throw new InvalidOperationException($"Could not load res://art/{name}.glb. Run tools/blender/build to make it again.");
            foreach (var mesh in Meshes(made))
                for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                    if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D material)
                    {
                        material.VertexColorUseAsAlbedo = true;
                        Surface(material);
                    }

            Models[name] = model = made;
        }

        return (Node3D)model.Duplicate();
    }

    private static byte[] Read(string name)
    {
        var packed = FileAccess.GetFileAsBytes($"res://art/{name}.glb.gz");
        if (packed.Length == 0) return FileAccess.GetFileAsBytes($"res://art/{name}.glb");
        using var from = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var to = new MemoryStream();
        from.CopyTo(to);
        return to.ToArray();
    }

    /// <summary>
    /// Lays the shared pictures of a surface on a material, going by its name: planks_colour.jpg, planks_normal.jpg and
    /// planks_rough.jpg in res://art/textures. Models only carry shapes, so all ships share one set of planks.
    /// </summary>
    private static void Surface(BaseMaterial3D material)
    {
        var name = $"textures/{material.ResourceName}";
        if (!FileAccess.FileExists($"res://art/{name}_colour.jpg"))
        {
            material.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon;
            return;
        }

        (material.AlbedoTexture, material.TextureFilter) = (Picture($"{name}_colour.jpg"), BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic);
        if (FileAccess.FileExists($"res://art/{name}_normal.jpg")) (material.NormalEnabled, material.NormalTexture) = (true, Picture($"{name}_normal.jpg"));
        if (FileAccess.FileExists($"res://art/{name}_rough.jpg")) (material.RoughnessTexture, material.Roughness) = (Picture($"{name}_rough.jpg"), 1);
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
        return Illustration(name) ?? throw new InvalidOperationException($"Could not load res://art/{name}. Run tools/blender/build to make it again.");
    }

    // Captured ImageTextures have no resource path. Identify the texture actually on screen.
    internal static string? PictureName(Texture2D texture) => Pictures.FirstOrDefault(p => p.Value == texture).Key;

    // A missing illustration must never take its text and choices with it.
    public static Texture2D? Illustration(string name)
    {
        if (Pictures.TryGetValue(name, out var picture)) return picture;
        var path = $"res://art/{name}";
        if (!FileAccess.FileExists(path)) return null;
        var bytes = FileAccess.GetFileAsBytes(path);
        if (bytes.Length == 0) return null;
        using var image = new Image();
        var read = name.EndsWith(".png") ? image.LoadPngFromBuffer(bytes) : image.LoadJpgFromBuffer(bytes);
        if (read != Error.Ok) return null;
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
