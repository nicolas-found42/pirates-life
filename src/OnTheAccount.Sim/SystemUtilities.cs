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
