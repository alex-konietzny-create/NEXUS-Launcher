using Nexus.Core.Models;

namespace Nexus.Core.Services;

public sealed record FolderSyncImportResult(string DestinationDirectory, int CopiedFiles, int SkippedExistingFiles, long CopiedBytes);

public sealed class FolderSyncService
{
    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
        { "mods", "config", "resourcepacks", "shaderpacks", "saves", "screenshots" };

    public Task<FolderSyncPreview> PreviewAsync(string sourceDirectory, IEnumerable<string> selectedFolders, CancellationToken cancellationToken = default)
    {
        var root = ValidateRoot(sourceDirectory);
        var selected = ValidateFolders(selectedFolders);
        var previews = new List<FolderSyncFolderPreview>();
        foreach (var folder in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.Combine(root, folder);
            if (!Directory.Exists(path)) continue;
            var (count, bytes) = CountFiles(path, cancellationToken);
            previews.Add(new FolderSyncFolderPreview(folder, count, bytes));
        }
        return Task.FromResult(new FolderSyncPreview(root, previews, previews.Sum(x => x.FileCount), previews.Sum(x => x.TotalBytes)));
    }

    public async Task<FolderSyncImportResult> ImportAsync(string sourceDirectory, string destinationInstanceDirectory,
        IEnumerable<string> selectedFolders, CancellationToken cancellationToken = default)
    {
        var source = ValidateRoot(sourceDirectory);
        var destination = Path.GetFullPath(destinationInstanceDirectory);
        if (!Directory.Exists(destination)) throw new DirectoryNotFoundException("The selected NEXUS instance does not exist.");
        EnsureNotLink(destination);
        if (SameOrNested(source, destination) || SameOrNested(destination, source))
            throw new InvalidOperationException("Source and destination folders must be separate.");

        var copied = 0; var skipped = 0; long bytes = 0;
        foreach (var folder in ValidateFolders(selectedFolders))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceFolder = Path.Combine(source, folder);
            if (!Directory.Exists(sourceFolder)) continue;
            EnsureNotLink(sourceFolder);
            var targetFolder = Path.Combine(destination, folder);
            Directory.CreateDirectory(targetFolder);
            EnsureNotLink(targetFolder);
            foreach (var file in EnumerateSafeFiles(sourceFolder, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.GetFullPath(Path.Combine(targetFolder, Path.GetRelativePath(sourceFolder, file)));
                var prefix = Path.GetFullPath(targetFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("A file path escaped the selected folder.");
                var parent = Path.GetDirectoryName(target)!;
                EnsureNoLinkedParents(targetFolder, parent);
                Directory.CreateDirectory(parent);
                var length = new FileInfo(file).Length;
                var temporary = target + ".nexus-import-" + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    await using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true))
                    await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                        await input.CopyToAsync(output, cancellationToken);
                    try { File.Move(temporary, target, overwrite: false); copied++; bytes += length; }
                    catch (IOException) when (File.Exists(target)) { skipped++; }
                }
                finally
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
            }
        }
        return new FolderSyncImportResult(destination, copied, skipped, bytes);
    }

    private static string ValidateRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Choose a Minecraft folder first.", nameof(path));
        var root = Path.GetFullPath(path);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("The selected Minecraft folder does not exist.");
        EnsureNotLink(root);
        return root;
    }

    private static string[] ValidateFolders(IEnumerable<string> folders)
    {
        var selected = folders.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (selected.Length == 0 || selected.Any(x => !AllowedFolders.Contains(x)))
            throw new ArgumentException("Choose at least one supported Minecraft folder.", nameof(folders));
        return selected;
    }

    private static (int Count, long Bytes) CountFiles(string root, CancellationToken token)
    {
        var count = 0; long bytes = 0;
        foreach (var file in EnumerateSafeFiles(root, token)) { count++; bytes += new FileInfo(file).Length; }
        return (count, bytes);
    }

    private static IEnumerable<string> EnumerateSafeFiles(string root, CancellationToken token)
    {
        var pending = new Stack<string>(); pending.Push(root);
        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            foreach (var entry in Directory.EnumerateFileSystemEntries(pending.Pop()))
            {
                token.ThrowIfCancellationRequested();
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                else yield return entry;
            }
        }
    }

    private static void EnsureNotLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Symbolic links and junctions are not supported for folder sync.");
    }

    private static void EnsureNoLinkedParents(string root, string parent)
    {
        var current = parent;
        while (current.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            if (Directory.Exists(current)) EnsureNotLink(current);
            if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase)) break;
            current = Path.GetDirectoryName(current)!;
        }
    }

    private static bool SameOrNested(string parent, string child)
    {
        var prefix = parent.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return string.Equals(parent, child, StringComparison.OrdinalIgnoreCase) || child.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
