using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed class FolderSyncService
{
    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "mods", "config", "resourcepacks", "shaderpacks", "saves", "screenshots"
    };

    public Task<FolderSyncPreview> PreviewAsync(
        string sourceDirectory,
        IEnumerable<string> selectedFolders,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory))
            throw new ArgumentException("Choose a Minecraft folder first.", nameof(sourceDirectory));

        var root = Path.GetFullPath(sourceDirectory);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException("The selected Minecraft folder does not exist.");

        var selected = selectedFolders
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (selected.Length == 0 || selected.Any(name => !AllowedFolders.Contains(name)))
            throw new ArgumentException("Choose at least one supported Minecraft folder.", nameof(selectedFolders));

        var previews = new List<FolderSyncFolderPreview>();
        foreach (var folder in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var folderPath = Path.Combine(root, folder);
            if (!Directory.Exists(folderPath))
                continue;

            var (count, bytes) = CountFilesWithoutFollowingLinks(folderPath, cancellationToken);
            previews.Add(new FolderSyncFolderPreview(folder, count, bytes));
        }

        return Task.FromResult(new FolderSyncPreview(
            root,
            previews,
            previews.Sum(item => item.FileCount),
            previews.Sum(item => item.TotalBytes)));
    }

    private static (int Count, long Bytes) CountFilesWithoutFollowingLinks(
        string directory,
        CancellationToken cancellationToken)
    {
        var count = 0;
        long bytes = 0;
        var pending = new Stack<string>();
        pending.Push(directory);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();

            foreach (var entry in Directory.EnumerateFileSystemEntries(current))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var attributes = File.GetAttributes(entry);

                // Do not traverse junctions or symbolic links during a preview.
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    continue;

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    pending.Push(entry);
                }
                else
                {
                    var info = new FileInfo(entry);
                    count++;
                    bytes += info.Length;
                }
            }
        }

        return (count, bytes);
    }
}
