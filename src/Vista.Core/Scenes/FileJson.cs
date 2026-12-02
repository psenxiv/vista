using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vista.Core.Scenes;

/// <summary>What Vista's JSON files share: how they're read and written, their format number, lists and vectors.</summary>
internal static class FileJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    /// <summary>The file as indented JSON.</summary>
    public static string Write<T>(T file) => JsonSerializer.Serialize(file, Options);

    /// <summary>The file in <paramref name="json"/>; throws InvalidDataException when it's malformed or another format.</summary>
    public static T Parse<T>(string json, int format)
        where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (FormatOf(root) != format)
                throw new InvalidDataException($"Not a format {format} file.");
            return root.Deserialize<T>(Options) ?? throw new InvalidDataException("The file is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }

    /// <summary>The format number of the file in <paramref name="json"/>; throws InvalidDataException when it has none.</summary>
    public static int FormatOf(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return FormatOf(document.RootElement);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }

    /// <summary>The format number of a file; throws InvalidDataException when it has none.</summary>
    private static int FormatOf(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("format", out var format)
        && format.ValueKind == JsonValueKind.Number
        && format.TryGetInt32(out var version)
            ? version
            : throw new InvalidDataException("The file has no format number.");

    /// <summary>Each of <paramref name="items"/> mapped; throws InvalidDataException for a null one.</summary>
    public static List<T> Each<TDto, T>(IReadOnlyList<TDto?> items, Func<TDto, T> map)
        where TDto : class =>
        items.Select(i => i is null ? throw new InvalidDataException("A list holds a null.") : map(i)).ToList();

    public static VectorDto FromVector(Vector3 v) => new(v.X, v.Y, v.Z);

    public static Vector3 ToVector(VectorDto v) => new(v.X, v.Y, v.Z);

    /// <summary>A vector in a file.</summary>
    public sealed record VectorDto(float X, float Y, float Z);
}
