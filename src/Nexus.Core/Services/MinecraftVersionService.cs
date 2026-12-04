using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed class MinecraftVersionService
{
    private static readonly Uri ManifestUri =
        new("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;

    public MinecraftVersionService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("NEXUS-Launcher", "0.1.0"));
        }
    }

    public async Task<MinecraftVersionManifest> GetManifestAsync(
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(
            ManifestUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var manifest = await JsonSerializer.DeserializeAsync<MinecraftVersionManifest>(
            stream, JsonOptions, cancellationToken);

        return manifest ?? throw new InvalidDataException(
            "The Minecraft version manifest was empty or could not be read.");
    }

    public async Task<IReadOnlyList<MinecraftVersion>> GetReleasesAsync(
        CancellationToken cancellationToken = default)
    {
        var manifest = await GetManifestAsync(cancellationToken);
        return manifest.Versions
            .Where(version => string.Equals(version.Type, "release", StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
