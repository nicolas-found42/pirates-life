namespace OnTheAccount.Sim;

/// <summary>Staged validation and atomic application of custom flag and sail images (#238 / SYT-010).</summary>
public sealed class CustomArtStaging(string? appliedFlag = null, string? appliedSail = null)
{
    public static readonly string[] SupportedExtensions = [".png", ".tga", ".dds", ".jpg", ".jpeg", ".webp"];

    public string? AppliedFlag { get; private set; } = appliedFlag;
    public string? AppliedSail { get; private set; } = appliedSail;
    public string? StagedFlag { get; private set; } = appliedFlag;
    public string? StagedSail { get; private set; } = appliedSail;

    public static bool IsSupportedExtension(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public void Stage(string? flagPath, string? sailPath) => (StagedFlag, StagedSail) = (flagPath, sailPath);

    public void ResetStagedToDefaults() => (StagedFlag, StagedSail) = (null, null);

    public void Cancel() => (StagedFlag, StagedSail) = (AppliedFlag, AppliedSail);

    public static string? ValidatePair(string? flagPath, string? sailPath, Func<string, bool> canLoad)
    {
        var flagInvalid = !string.IsNullOrWhiteSpace(flagPath) && !canLoad(flagPath);
        var sailInvalid = !string.IsNullOrWhiteSpace(sailPath) && !canLoad(sailPath);
        if (flagInvalid && sailInvalid)
            return $"Cannot read custom flag ({Path.GetFileName(flagPath)}) or custom sail ({Path.GetFileName(sailPath)}). Replace the files or choose other images.";
        if (flagInvalid)
            return $"Cannot read custom flag ({Path.GetFileName(flagPath)}). Replace the file or choose another image.";
        if (sailInvalid)
            return $"Cannot read custom sail ({Path.GetFileName(sailPath)}). Replace the file or choose another image.";
        return null;
    }

    public string? TryApply(Func<string, bool> canLoad)
    {
        if (ValidatePair(StagedFlag, StagedSail, canLoad) is { } problem) return problem;
        (AppliedFlag, AppliedSail) = (StagedFlag, StagedSail);
        return null;
    }
}

/// <summary>3D point used by pure-Sim preview framing math.</summary>
public readonly record struct PreviewPoint(float X, float Y, float Z);

/// <summary>Orthographic camera pose and horizontal flag visibility ratio for the custom artwork preview.</summary>
public readonly record struct PreviewCamera(
    PreviewPoint Position,
    PreviewPoint Target,
    float OrthographicSize,
    float FlagHorizontalProjection);

/// <summary>
/// Frames a ship model and its masthead flag inside an orthographic fitting-room preview viewport (#238 / SYT-010).
/// </summary>
public static class CustomArtPreviewFraming
{
    /// <summary>Port-bow breeze so the masthead flag streams aft-starboard, broadside to the camera and clear of rigging, while all sails billow.</summary>
    public const double PreviewWindFromDegrees = -50;
    public const double PreviewWindStrength = 0.75;

    /// <summary>Unit direction from target toward the starboard-bow three-quarter camera.</summary>
    public static readonly PreviewPoint CameraDirection = Normalize(new PreviewPoint(2.0f, 0.72f, -0.78f));

    /// <summary>Viewport padding multiplier so hull, bowsprit, masthead and flag stay cleanly inside the frame.</summary>
    public const float Margin = 1.12f;

    /// <summary>World-space direction along which a ShipView masthead flag streams at heading 0.</summary>
    public static PreviewPoint FlagDirection(double windFromDegrees)
    {
        // ShipView rotates local -Z around +Y by (180 - side), mapping (0, 0, -1) to (-sin(side), 0, +cos(side)).
        var rad = windFromDegrees * (Math.PI / 180.0);
        return new((float)-Math.Sin(rad), 0f, (float)Math.Cos(rad));
    }

    public static float HorizontalProjection(PreviewPoint direction, PreviewPoint cameraDirection)
    {
        var (right, _, _) = Basis(cameraDirection);
        return MathF.Abs(Dot(direction, right));
    }

    public static PreviewCamera Fit(
        IEnumerable<PreviewPoint> points,
        float aspect,
        float fallbackLength,
        float margin = Margin)
        => Fit(points, CameraDirection, PreviewWindFromDegrees, aspect, fallbackLength, margin);

    public static PreviewCamera Fit(
        IEnumerable<PreviewPoint> points,
        PreviewPoint cameraDirection,
        double windFromDegrees,
        float aspect,
        float fallbackLength,
        float margin = Margin)
    {
        var (right, camUp, back) = Basis(cameraDirection);
        var safeAspect = aspect > 0.25f && float.IsFinite(aspect) ? aspect : 1f;
        var safeMargin = margin >= 1f && float.IsFinite(margin) ? margin : Margin;
        var safeLength = fallbackLength > 1f && float.IsFinite(fallbackLength) ? fallbackLength : 24f;
        var flagProjection = MathF.Abs(Dot(FlagDirection(windFromDegrees), right));

        var minU = float.PositiveInfinity;
        var maxU = float.NegativeInfinity;
        var minV = float.PositiveInfinity;
        var maxV = float.NegativeInfinity;
        var minW = float.PositiveInfinity;
        var maxW = float.NegativeInfinity;
        var any = false;

        foreach (var p in points)
        {
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) continue;
            var u = Dot(p, right);
            var v = Dot(p, camUp);
            var w = Dot(p, back);
            if (u < minU) minU = u;
            if (u > maxU) maxU = u;
            if (v < minV) minV = v;
            if (v > maxV) maxV = v;
            if (w < minW) minW = w;
            if (w > maxW) maxW = w;
            any = true;
        }

        if (!any || (maxU <= minU && maxV <= minV))
        {
            var fallbackTarget = new PreviewPoint(0, safeLength * 0.52f, 0);
            var fallbackSize = safeLength * 1.45f;
            var fallbackPosition = Add(fallbackTarget, Scale(back, safeLength * 2.5f));
            return new PreviewCamera(fallbackPosition, fallbackTarget, fallbackSize, flagProjection);
        }

        var centerU = (minU + maxU) * 0.5f;
        var centerV = (minV + maxV) * 0.5f;
        var centerW = (minW + maxW) * 0.5f;
        var spanU = MathF.Max(1f, maxU - minU);
        var spanV = MathF.Max(1f, maxV - minV);
        var size = MathF.Max(spanV, spanU / safeAspect) * safeMargin;
        var target = Add(Add(Scale(right, centerU), Scale(camUp, centerV)), Scale(back, centerW));
        var distance = MathF.Max(safeLength * 2.5f, (maxW - centerW) + size);
        var position = Add(target, Scale(back, distance));
        return new PreviewCamera(position, target, size, flagProjection);
    }

    /// <summary>Projects points into normalized viewport coordinates where [0, 1] x [0, 1] is visible on screen.</summary>
    public static (float MinX, float MaxX, float MinY, float MaxY) ProjectNormalized(
        IEnumerable<PreviewPoint> points,
        PreviewCamera camera,
        float aspect)
    {
        var back = Normalize(Sub(camera.Position, camera.Target));
        var (right, camUp, _) = Basis(back);
        var safeAspect = aspect > 0.25f && float.IsFinite(aspect) ? aspect : 1f;
        var halfH = camera.OrthographicSize * 0.5f;
        var halfW = halfH * safeAspect;
        var minX = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var minY = float.PositiveInfinity;
        var maxY = float.NegativeInfinity;
        foreach (var p in points)
        {
            var rel = Sub(p, camera.Target);
            var nx = 0.5f + Dot(rel, right) / (2f * halfW);
            var ny = 0.5f - Dot(rel, camUp) / (2f * halfH);
            if (nx < minX) minX = nx;
            if (nx > maxX) maxX = nx;
            if (ny < minY) minY = ny;
            if (ny > maxY) maxY = ny;
        }
        return (minX, maxX, minY, maxY);
    }

    private static (PreviewPoint Right, PreviewPoint Up, PreviewPoint Back) Basis(PreviewPoint direction)
    {
        var back = Normalize(direction);
        var worldUp = new PreviewPoint(0, 1, 0);
        var right = Normalize(Cross(worldUp, back));
        var up = Cross(back, right);
        return (right, up, back);
    }

    private static PreviewPoint Normalize(PreviewPoint v)
    {
        var len = MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return len > 1e-6f ? new(v.X / len, v.Y / len, v.Z / len) : new(1, 0, 0);
    }

    private static float Dot(PreviewPoint a, PreviewPoint b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    private static PreviewPoint Cross(PreviewPoint a, PreviewPoint b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    private static PreviewPoint Add(PreviewPoint a, PreviewPoint b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    private static PreviewPoint Sub(PreviewPoint a, PreviewPoint b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static PreviewPoint Scale(PreviewPoint a, float s) => new(a.X * s, a.Y * s, a.Z * s);
}

/// <summary>Pure-Sim definition and preview generator for full and compact keyboard layouts (#235 / SYT-005).</summary>
public sealed record ControlLayoutEntry(
    string Action,
    string Title,
    string When,
    string[] FullKeys,
    string[] CompactKeys);

public sealed record ControlPreviewLine(
    string Action,
    string Title,
    string EffectiveKeys,
    string? LayoutDefaultOverride,
    string[] Clashes,
    bool IsCustomNonLayout)
{
    public string Format()
    {
        var parts = new List<string> { $"{Title}   ·   {EffectiveKeys}" };
        if (LayoutDefaultOverride is not null)
            parts.Add($"custom override (layout default: {LayoutDefaultOverride})");
        if (Clashes.Length > 0)
            parts.Add($"shared with {string.Join(", ", Clashes)}");
        return string.Join("   ·   ", parts);
    }
}

public static class ControlLayoutPreview
{
    public static string FormatSpec(string spec)
    {
        var (key, shift) = KeyBindingFormat.Parse(spec);
        var clean = key switch
        {
            "Bracketleft" => "[",
            "Bracketright" => "]",
            "Escape" => "Esc",
            "Key0" => "0",
            "Key1" => "1",
            "Key2" => "2",
            "Key3" => "3",
            "Key4" => "4",
            "Key5" => "5",
            "Key6" => "6",
            "Key7" => "7",
            "Key8" => "8",
            "Key9" => "9",
            _ => key,
        };
        return KeyBindingFormat.Format(clean, shift);
    }

    public static string FormatList(IEnumerable<string> specs) =>
        string.Join(" / ", specs.Select(FormatSpec));

    public static bool Overlaps(string whenA, string whenB) =>
        whenA == "everywhere" || whenB == "everywhere" ||
        whenA.Split(" and ").Intersect(whenB.Split(" and ")).Any();

    public static IReadOnlyList<ControlPreviewLine> Build(
        bool compact,
        IReadOnlyList<ControlLayoutEntry> entries,
        IReadOnlyDictionary<string, string?> customKeys)
    {
        string[] Effective(ControlLayoutEntry entry) =>
            customKeys.TryGetValue(entry.Action, out var custom) && !string.IsNullOrWhiteSpace(custom)
                ? [custom]
                : compact ? entry.CompactKeys : entry.FullKeys;

        var lines = new List<ControlPreviewLine>();
        foreach (var entry in entries)
        {
            var layoutDiffers = !entry.FullKeys.SequenceEqual(entry.CompactKeys, StringComparer.OrdinalIgnoreCase);
            var hasCustom = customKeys.TryGetValue(entry.Action, out var customKey) && !string.IsNullOrWhiteSpace(customKey);
            if (!layoutDiffers && !hasCustom) continue;

            var keys = Effective(entry);
            var layoutDefault = compact ? entry.CompactKeys : entry.FullKeys;
            var overrideNote = hasCustom ? FormatList(layoutDefault) : null;
            var clashes = entries
                .Where(other => other.Action != entry.Action && Overlaps(entry.When, other.When) &&
                    Effective(other).Any(k => keys.Any(mine => KeyBindingFormat.SameBinding(mine, k))))
                .Select(other => other.Title)
                .ToArray();

            lines.Add(new ControlPreviewLine(
                entry.Action,
                entry.Title,
                FormatList(keys),
                overrideNote,
                clashes,
                !layoutDiffers && hasCustom));
        }
        return lines;
    }
}

/// <summary>Contextual sea-lesson selector used by <c>CareerHud</c> (#239 / SYT-016).</summary>
public static class SeaLessonSelector
{
    public static (string? Key, string Text) Select(
        bool teaching,
        ICollection<string> learnt,
        bool bombarding,
        bool inEngagement,
        long worldTick,
        bool hasShipInSight,
        bool hasTarget,
        bool openPortInOffing)
    {
        if (!teaching) return (null, "");
        if (bombarding)
            return ("bombard", "Round shot breaks the battery. The dashed edge marks its reach. Keep clear of the shoals.");
        if (inEngagement)
            return learnt.Contains("fight")
                ? (null, "")
                : ("fight", "[fire] fires a broadside. Fit chain for sails or grape for crew. Sail over swimmers and gold. Touch hulls to board.");
        if (!learnt.Contains("steer"))
            return ("steer", "[helm_port] and [helm_starboard] steer. The green lobe on the dial shows which headings are fast in this wind");
        if (!learnt.Contains("chart"))
            return ("chart", "[chart] opens the chart. Choose somewhere to go, and the gold mark on the dial points the way");
        if (openPortInOffing && !learnt.Contains("port"))
            return ("port", "Between the buoys, [port] puts into port");
        if (!learnt.Contains("sail") && worldTick > 60 * 30)
            return ("sail", "[sail_reduced] takes in sail, for storms and tight corners. [sail_full] sets it again");
        if (hasShipInSight && !learnt.Contains("target"))
            return ("target", "[target] picks out a ship and tells you who she is");
        if (hasTarget && !learnt.Contains("attack"))
            return ("attack", "[attack] goes after her once you are close. Attacking a nation's ships makes an enemy of it");
        if (hasTarget && !learnt.Contains("colours"))
            return ("colours", "[colours] raises another flag. A false one lets you get close, and a black one frightens weak crews into giving up");
        return (null, "");
    }
}
