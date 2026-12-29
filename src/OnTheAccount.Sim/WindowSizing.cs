namespace OnTheAccount.Sim;

public static class WindowSizing
{
    public static bool IsExplicit(int width, int height) => width >= 800 && height >= 600;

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
