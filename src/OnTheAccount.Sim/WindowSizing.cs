namespace OnTheAccount.Sim;

public readonly record struct SafeRecoveryRequest(bool Active, bool LowCost);

public static class WindowSizing
{
    public const int SafeWidth = 1280;
    public const int SafeHeight = 720;

    public static bool IsExplicit(int width, int height) => width >= 800 && height >= 600;

    /// <summary>Detects startup display-recovery switches (--safe-window, --safe-mode, /SAFEMODE).</summary>
    public static SafeRecoveryRequest InspectRecoveryArgs(IEnumerable<string> args)
    {
        var active = false;
        var lowCost = false;
        foreach (var raw in args)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var trimmed = raw.Trim();
            if (trimmed.Equals("--safe-window", StringComparison.OrdinalIgnoreCase))
                active = true;
            else if (trimmed.Equals("--safe-mode", StringComparison.OrdinalIgnoreCase) ||
                     trimmed.Equals("/SAFEMODE", StringComparison.OrdinalIgnoreCase))
                (active, lowCost) = (true, true);
        }
        return new SafeRecoveryRequest(active, lowCost);
    }

    /// <summary>Fits a preferred window to a display's working area at its requested aspect ratio.</summary>
    public static (int Width, int Height) Fit(
        int width, int height, int startupWidth, int startupHeight, int usableWidth, int usableHeight)
    {
        if (!IsExplicit(width, height))
            (width, height) = startupWidth > 0 && startupHeight > 0 ? (startupWidth, startupHeight) : (1440, 900);

        if (usableWidth <= 0 || usableHeight <= 0) return (width, height);

        // Integer math keeps the limiting axis exact and rounds the other down to fit.
        if (width > usableWidth && (long)usableWidth * height <= (long)usableHeight * width)
            return (usableWidth, Math.Max(1, (int)((long)height * usableWidth / width)));
        if (height > usableHeight)
            return (Math.Max(1, (int)((long)width * usableHeight / height)), usableHeight);
        return (width, height);
    }
}
