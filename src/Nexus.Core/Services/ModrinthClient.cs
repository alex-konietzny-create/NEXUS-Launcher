using System.Net.Http.Headers;
using System.Text.Json;
using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed class ModrinthClient
{
    private static readonly Uri ApiBaseUri = new("https://api.modrinth.com/v2/");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;

    public ModrinthClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("NEXUS-Launcher", "0.1.0"));
    }

    public async Task<ModrinthSearchResult> SearchModsAsync(
        string query,
        string? minecraftVersion = null,
        string? loader = null,
        int limit = 20,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        if (query is null || query.Length > 200)
            throw new ArgumentException("Search text must be 0–200 characters.", nameof(query));
        if (limit is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(limit), "Search page size must be between 1 and 100.");
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        var facets = new List<string[]> { new[] { "project_type:mod" } };

        if (!string.IsNullOrWhiteSpace(minecraftVersion))
        {
            if (minecraftVersion.Length > 32 || minecraftVersion.Any(char.IsControl))
                throw new ArgumentException("Invalid Minecraft version filter.", nameof(minecraftVersion));
            facets.Add(new[] { "versions:" + minecraftVersion });
        }

        if (!string.IsNullOrWhiteSpace(loader))
        {
            var normalizedLoader = loader.Trim().ToLowerInvariant();
            if (normalizedLoader is not ("fabric" or "forge" or "neoforge" or "quilt"))
                throw new ArgumentException("Unsupported mod loader filter.", nameof(loader));
            facets.Add(new[] { "categories:" + normalizedLoader });
        }

        var facetJson = JsonSerializer.Serialize(facets, JsonOptions);
        var queryString = $"search?query={Uri.EscapeDataString(query)}" +
                          $"&facets={Uri.EscapeDataString(facetJson)}" +
                          $"&limit={limit}&offset={offset}";
        var requestUri = new Uri(ApiBaseUri, queryString);

        using var response = await _httpClient.GetAsync(
            requestUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var result = await JsonSerializer.DeserializeAsync<ModrinthSearchResult>(
            stream, JsonOptions, cancellationToken);

        return result ?? throw new InvalidDataException("Modrinth returned an empty search response.");
    }
}
