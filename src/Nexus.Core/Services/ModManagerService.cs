using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed record ManagedMod(string FileName, bool Enabled, long SizeBytes);
public sealed record ModManagerResult(string InstanceName, IReadOnlyList<ManagedMod> Mods);

public sealed class ModManagerService
{
    public Task<ModManagerResult> GetModsAsync(MinecraftInstance instance, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var directory = GetModsDirectory(instance);
        if (!Directory.Exists(directory))
            return Task.FromResult(new ModManagerResult(instance.Name, Array.Empty<ManagedMod>()));

        var mods = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
            .Where(path => !IsLink(path))
            .Select(path => new FileInfo(path))
            .Where(file => file.Exists &&
                (file.Extension.Equals(".jar", StringComparison.OrdinalIgnoreCase) ||
                 file.Name.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => new ManagedMod(file.Name,
                file.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase), file.Length))
            .ToArray();

        return Task.FromResult(new ModManagerResult(instance.Name, mods));
    }

    public async Task<ManagedMod> SetEnabledAsync(MinecraftInstance instance, string fileName, bool enabled,
        CancellationToken token = default)
    {
        var path = ResolveModPath(instance, fileName);
        if (!File.Exists(path) || IsLink(path))
            throw new FileNotFoundException("The selected mod file does not exist or is not a regular file.");

        var currentlyEnabled = path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
        if (currentlyEnabled == enabled)
            return ToManagedMod(path);

        var destination = enabled ? path[..^".disabled".Length] : path + ".disabled";
        if (File.Exists(destination))
            throw new IOException("A mod with the destination file name already exists. Nothing was changed.");

        await Task.Run(() => File.Move(path, destination, false), token);
        return ToManagedMod(destination);
    }

    public async Task RemoveAsync(MinecraftInstance instance, string fileName, CancellationToken token = default)
    {
        var path = ResolveModPath(instance, fileName);
        if (!File.Exists(path) || IsLink(path))
            throw new FileNotFoundException("The selected mod file does not exist or is not a regular file.");
        await Task.Run(() => File.Delete(path), token);
    }

    private static string GetModsDirectory(MinecraftInstance instance)
    {
        var root = Path.GetFullPath(instance.Directory);
        if (!Directory.Exists(root) || IsLink(root))
            throw new InvalidOperationException("The instance directory is unavailable or is a link.");
        var mods = Path.GetFullPath(Path.Combine(root, "mods"));
        if (!mods.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid mods directory.");
        if (Directory.Exists(mods) && IsLink(mods))
            throw new InvalidOperationException("The mods folder is a link; NEXUS will not follow it.");
        return mods;
    }

    private static string ResolveModPath(MinecraftInstance instance, string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName != Path.GetFileName(fileName) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            !(fileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
              fileName.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Invalid mod file name.", nameof(fileName));

        var directory = GetModsDirectory(instance);
        Directory.CreateDirectory(directory);
        var path = Path.GetFullPath(Path.Combine(directory, fileName));
        if (!path.StartsWith(directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The mod path is outside the instance.");
        return path;
    }

    private static bool IsLink(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static ManagedMod ToManagedMod(string path)
    {
        var file = new FileInfo(path);
        return new ManagedMod(file.Name, file.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase), file.Length);
    }
}