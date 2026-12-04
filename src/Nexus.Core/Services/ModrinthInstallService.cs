using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed record ModInstallResult(string InstanceName, int InstalledFiles, IReadOnlyList<string> InstalledProjects);

public sealed class ModrinthInstallService
{
    private static readonly Uri ApiBase = new("https://api.modrinth.com/v2/");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;

    public ModrinthInstallService(HttpClient http) => _http = http;

    public async Task<ModInstallResult> InstallAsync(string projectId, MinecraftInstance instance, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(projectId) || projectId.Length > 64 || projectId.Any(char.IsControl))
            throw new ArgumentException("Invalid Modrinth project ID.", nameof(projectId));
        var loader = instance.Loader.Trim().ToLowerInvariant();
        if (loader is not ("fabric" or "forge" or "neoforge" or "quilt"))
            throw new InvalidOperationException("Choose a Fabric, Forge, NeoForge, or Quilt instance before installing mods.");
        var modsDirectory = Path.Combine(instance.Directory, "mods");
        Directory.CreateDirectory(modsDirectory);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var installed = new List<string>();
        await InstallProjectAsync(projectId, instance.MinecraftVersion, loader, modsDirectory, visited, installed, token);
        return new ModInstallResult(instance.Name, installed.Count, installed);
    }

    private async Task InstallProjectAsync(string projectId, string gameVersion, string loader, string modsDirectory,
        HashSet<string> visited, List<string> installed, CancellationToken token)
    {
        if (!visited.Add(projectId)) return;
        if (visited.Count > 64) throw new InvalidDataException("Dependency graph is unexpectedly large; installation stopped.");
        var query = "project/" + Uri.EscapeDataString(projectId) + "/version?game_versions=" +
                    Uri.EscapeDataString(JsonSerializer.Serialize(new[] { gameVersion })) +
                    "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { loader }));
        using var response = await _http.GetAsync(new Uri(ApiBase, query), token);
        response.EnsureSuccessStatusCode();
        var versions = await response.Content.ReadFromJsonAsync<List<ModrinthVersion>>(JsonOptions, token)
                       ?? throw new InvalidDataException("Modrinth returned no version data.");
        var version = versions.FirstOrDefault(v => v.Status == "listed" && v.Files.Any(f => f.Primary && IsSafeJarUrl(f.Url)))
                      ?? versions.FirstOrDefault(v => v.Status == "listed" && v.Files.Any(f => IsSafeJarUrl(f.Url)));
        if (version is null) throw new InvalidOperationException("No compatible listed file was found for " + projectId + ".");

        foreach (var dependency in version.Dependencies.Where(d => d.DependencyType == "required"))
        {
            var requiredId = dependency.ProjectId;
            if (!string.IsNullOrWhiteSpace(dependency.VersionId))
            {
                var depVersion = await GetVersionAsync(dependency.VersionId, token);
                requiredId = depVersion.ProjectId;
            }
            if (!string.IsNullOrWhiteSpace(requiredId))
                await InstallProjectAsync(requiredId, gameVersion, loader, modsDirectory, visited, installed, token);
        }

        var file = version.Files.FirstOrDefault(f => f.Primary && IsSafeJarUrl(f.Url))
                   ?? version.Files.First(f => IsSafeJarUrl(f.Url));
        var fileName = Path.GetFileName(file.Filename);
        if (string.IsNullOrWhiteSpace(fileName) || fileName != file.Filename ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !fileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Modrinth returned an unsafe file name.");
        var target = Path.Combine(modsDirectory, fileName);
        if (File.Exists(target)) { installed.Add(fileName + " (already present)"); return; }
        var temp = Path.Combine(modsDirectory, "." + Guid.NewGuid().ToString("N") + ".download");
        try
        {
            using var download = await _http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, token);
            download.EnsureSuccessStatusCode();
            if (download.Content.Headers.ContentLength is > 268435456)
                throw new InvalidDataException("The selected mod file exceeds the 256 MB safety limit.");
            await using (var input = await download.Content.ReadAsStreamAsync(token))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                await input.CopyToAsync(output, token);
            if (new FileInfo(temp).Length > 268435456)
                throw new InvalidDataException("The selected mod file exceeds the 256 MB safety limit.");
            try { File.Move(temp, target, false); installed.Add(fileName); }
            catch (IOException) when (File.Exists(target)) { installed.Add(fileName + " (already present)"); }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private async Task<ModrinthVersion> GetVersionAsync(string id, CancellationToken token)
    {
        using var response = await _http.GetAsync(new Uri(ApiBase, "version/" + Uri.EscapeDataString(id)), token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ModrinthVersion>(JsonOptions, token)
               ?? throw new InvalidDataException("Modrinth dependency version was empty.");
    }

    private static bool IsSafeJarUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        (uri.Host.Equals("cdn.modrinth.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.EndsWith(".modrinth.com", StringComparison.OrdinalIgnoreCase));

    private sealed record ModrinthVersion(
        [property: JsonPropertyName("project_id")] string ProjectId,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("dependencies")] List<ModrinthDependency> Dependencies,
        [property: JsonPropertyName("files")] List<ModrinthFile> Files);
    private sealed record ModrinthDependency(
        [property: JsonPropertyName("version_id")] string? VersionId,
        [property: JsonPropertyName("project_id")] string? ProjectId,
        [property: JsonPropertyName("dependency_type")] string DependencyType);
    private sealed record ModrinthFile(
        [property: JsonPropertyName("url")] string Url,
        [property: JsonPropertyName("filename")] string Filename,
        [property: JsonPropertyName("primary")] bool Primary);
}
