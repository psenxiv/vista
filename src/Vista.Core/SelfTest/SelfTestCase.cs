#if DEBUG
using System.Text.Json;

namespace Vista.Core.SelfTest;

/// <summary>One case of the camera regression scene: its track's name, and how many snaps it has by design over every pass its playlist entry plays.</summary>
public sealed record SelfTestCase(string Name, int Snaps)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>The cases listed in <paramref name="json"/>, in playlist order; throws JsonException when it's malformed.</summary>
    public static IReadOnlyList<SelfTestCase> Read(string json) =>
        JsonSerializer.Deserialize<List<SelfTestCase>>(json, Options) ?? throw new JsonException("The file is empty.");
}
#endif
