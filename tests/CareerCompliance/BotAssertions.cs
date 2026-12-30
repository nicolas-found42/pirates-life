namespace OnTheAccount.Tests;

// The shared career bot has one test assertion at its port departure boundary.
internal static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
