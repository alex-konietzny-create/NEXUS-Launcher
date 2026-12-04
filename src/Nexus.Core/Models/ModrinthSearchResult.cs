using System.Text.Json.Serialization;

namespace Nexus.Core.Models;

public sealed record ModrinthSearchResult(
    [property: JsonPropertyName("hits")] IReadOnlyList<ModrinthProjectHit> Hits,
    [property: JsonPropertyName("offset")] int Offset,
    [property: JsonPropertyName("limit")] int Limit,
    [property: JsonPropertyName("total_hits")] int TotalHits);

public sealed record ModrinthProjectHit(
    [property: JsonPropertyName("project_id")] string ProjectId,
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("project_type")] string ProjectType,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("author")] string Author,
    [property: JsonPropertyName("categories")] IReadOnlyList<string> Categories,
    [property: JsonPropertyName("versions")] IReadOnlyList<string> Versions,
    [property: JsonPropertyName("downloads")] long Downloads,
    [property: JsonPropertyName("follows")] long Follows,
    [property: JsonPropertyName("icon_url")] Uri? IconUrl,
    [property: JsonPropertyName("latest_version")] string? LatestVersion,
    [property: JsonPropertyName("license")] string? License);
