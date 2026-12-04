namespace Nexus.Core.Services;

public sealed class MinecraftDirectoryService
{
    public string GetDefaultMinecraftDirectory()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(roaming))
            throw new InvalidOperationException("Windows roaming application data folder could not be located.");

        return Path.Combine(roaming, ".minecraft");
    }

    public bool Exists(string path) =>
        !string.IsNullOrWhiteSpace(path) && Directory.Exists(Path.GetFullPath(path));

    public IReadOnlyList<string> GetImportableFolders(string minecraftDirectory)
    {
        var root = Path.GetFullPath(minecraftDirectory);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException("The selected Minecraft directory does not exist.");

        return new[] { "config", "mods", "resourcepacks", "shaderpacks", "saves", "screenshots" }
            .Where(folder => Directory.Exists(Path.Combine(root, folder)))
            .ToArray();
    }
}
