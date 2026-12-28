using System.Globalization;

namespace OnTheAccount.Sim;

public static class Csv
{
    /// <summary>One line of a CSV file. Quotes any value that would otherwise break the columns.</summary>
    public static string Row(params ReadOnlySpan<object> values)
    {
        var cells = new string[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            var text = values[i] is double number ? number.ToString("0.##", CultureInfo.InvariantCulture) : Convert.ToString(values[i], CultureInfo.InvariantCulture) ?? "";
            cells[i] = text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
        }

        return string.Join(',', cells);
    }
}
