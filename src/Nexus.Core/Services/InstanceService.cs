using System.Text.Json;
using System.Text.RegularExpressions;
using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed class InstanceService
{
    private static readonly Regex SafeVersionId =
        new("^[A-Za-z0-9._-]{1,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _instancesRoot;

    public InstanceService(string? instancesRoot = null)
    {
        _instancesRoot = Path.GetFullPath(instancesRoot ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NEXUS", "Instances"));
    }

    public string InstancesRoot => _instancesRoot;

    public async Task<MinecraftInstance> CreateInstanceAsync(
        string name,
        string minecraftVersion,
        string loader = "Vanilla",
        CancellationToken cancellationToken = default)
    {
        var cleanName = NormalizeName(name);
        if (!SafeVersionId.IsMatch(minecraftVersion))
            throw new ArgumentException("The Minecraft version ID contains unsupported characters.", nameof(minecraftVersion));

        if (string.IsNullOrWhiteSpace(loader) || loader.Length > 32)
            throw new ArgumentException("A valid loader name is required.", nameof(loader));

        Directory.CreateDirectory(_instancesRoot);

        var id = $"{Slugify(cleanName)}-{Guid.NewGuid():N}".ToLowerInvariant();
        var instanceDirectory = Path.GetFullPath(Path.Combine(_instancesRoot, id));

        // Keep all generated paths inside the configured instances root.
        var rootPrefix = _instancesRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!instanceDirectory.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The instance path is outside the configured storage directory.");

        Directory.CreateDirectory(instanceDirectory);

        try
        {
            foreach (var folder in new[] { "mods", "config", "resourcepacks", "shaderpacks", "saves" })
                Directory.CreateDirectory(Path.Combine(instanceDirectory, folder));

            var instance = new MinecraftInstance(
                id,
                cleanName,
                minecraftVersion,
                loader.Trim(),
                instanceDirectory,
                DateTimeOffset.UtcNow);

            var metadataPath = Path.Combine(instanceDirectory, "nexus-instance.json");
            await using var file = new FileStream(
                metadataPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous);
            await JsonSerializer.SerializeAsync(file, instance, JsonOptions, cancellationToken);
            return instance;
        }
        catch
        {
            // This directory was created by this operation and contains no imported user data.
            if (Directory.Exists(instanceDirectory))
                Directory.Delete(instanceDirectory, recursive: true);
            throw;
        }
    }

    public async Task<IReadOnlyList<MinecraftInstance>> GetInstancesAsync(
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_instancesRoot))
            return Array.Empty<MinecraftInstance>();

        var instances = new List<MinecraftInstance>();
        foreach (var metadataPath in Directory.EnumerateFiles(
                     _instancesRoot, "nexus-instance.json", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var file = File.OpenRead(metadataPath);
                var instance = await JsonSerializer.DeserializeAsync<MinecraftInstance>(
                    file, JsonOptions, cancellationToken);
                if (instance is not null)
                    instances.Add(instance);
            }
            catch (JsonException)
            {
                // Ignore malformed metadata; do not modify or delete the user's files.
            }
            catch (IOException)
            {
                // A temporarily unavailable instance should not prevent listing others.
            }
        }

        return instances.OrderByDescending(instance => instance.CreatedAt).ToArray();
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("An instance name is required.", nameof(name));

        var trimmed = name.Trim();
        if (trimmed.Length > 48 || trimmed.Any(char.IsControl))
            throw new ArgumentException("Instance names must be 1–48 printable characters.", nameof(name));

        return trimmed;
    }

    private static string Slugify(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var slug = new string(value
            .Select(character => invalid.Contains(character) || character == ' ' ? '-' : character)
            .Where(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.')
            .ToArray())
            .Trim('-', '.', '_');

        return string.IsNullOrWhiteSpace(slug) ? "instance" : slug;
    }
}
