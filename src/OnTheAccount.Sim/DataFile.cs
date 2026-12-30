using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OnTheAccount.Sim;

public sealed class DataFileException(string file, string field, string problem)
    : Exception($"{file}: field '{field}' {problem}")
{
    public string File { get; } = file;
    public string Field { get; } = field;
    public string Problem { get; } = problem;
}

/// <summary>Allowed range for a number read from a data file.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class LimitsAttribute(double min, double max) : Attribute
{
    public double Min { get; } = min;
    public double Max { get; } = max;
}

/// <summary>Reads JSON data files strictly: missing, unknown, mistyped and out-of-range fields all fail.</summary>
public static class DataFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The same format that <see cref="Parse{T}"/> reads.</summary>
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Load<T>(string path) => Parse<T>(File.ReadAllText(path), Path.GetFileName(path));

    public static T Parse<T>(string json, string fileName)
    {
        T value;
        try
        {
            value = JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new DataFileException(fileName, "(whole file)", "is empty");
        }
        catch (JsonException e)
        {
            var path = e.Path is null or "$" ? "(top level)" : e.Path.Replace("$.", "");
            throw new DataFileException(fileName, path, $"could not be read. {e.Message}");
        }

        Check(value, "", fileName);
        return value;
    }

    private static void Check(object value, string path, string file)
    {
        if (value is IDictionary map)
        {
            foreach (DictionaryEntry entry in map)
                if (entry.Value is not null) Check(entry.Value, Join(path, entry.Key.ToString()!), file);
            return;
        }

        if (value is IEnumerable list and not string)
        {
            var i = 0;
            foreach (var item in list)
                if (item is not null) Check(item, $"{path}[{i++}]", file);
            return;
        }

        var type = value.GetType();
        var assemblyName = type.Assembly.GetName().Name;
        if (type.IsEnum || type.IsPrimitive || assemblyName is null || !assemblyName.StartsWith("OnTheAccount", StringComparison.Ordinal)) return;

        foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || property.GetValue(value) is not { } inner) continue;
            var name = Join(path, JsonNamingPolicy.CamelCase.ConvertName(property.Name));
            if (property.GetCustomAttribute<LimitsAttribute>() is { } limits)
            {
                foreach (var number in Numbers(inner))
                    if (!(number >= limits.Min && number <= limits.Max))
                        throw new DataFileException(file, name, $"is {number}, but must be from {limits.Min} to {limits.Max}");
            }
            else Check(inner, name, file);
        }
    }

    /// <summary>A limit on a list, a list of lists or a table covers every number in it.</summary>
    private static IEnumerable<double> Numbers(object value) => value switch
    {
        IEnumerable<double> many => many,
        IDictionary table => table.Values.Cast<object>().SelectMany(Numbers),
        IEnumerable lists => lists.Cast<object>().SelectMany(Numbers),
        _ => [Convert.ToDouble(value)],
    };

    private static string Join(string path, string name) => path == "" ? name : $"{path}.{name}";
}
