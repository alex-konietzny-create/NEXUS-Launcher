using System.Text.Json.Serialization;

namespace Nexus.Core.Models;

public sealed record MinecraftVersionManifest(
    [property: JsonPropertyName("latest")] LatestVersions Latest,
    [property: JsonPropertyName("versions")] IReadOnlyList<MinecraftVersion> Versions);

public sealed record LatestVersions(
    [property: JsonPropertyName("release")] string Release,
    [property: JsonPropertyName("snapshot")] string Snapshot);

public sealed record MinecraftVersion(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("url")] Uri MetadataUrl,
    [property: JsonPropertyName("time")] DateTimeOffset UpdatedAt,
    [property: JsonPropertyName("releaseTime")] DateTimeOffset ReleasedAt);
