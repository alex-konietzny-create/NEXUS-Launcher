namespace Nexus.Core.Models;

public sealed record FolderSyncFolderPreview(
    string Name,
    int FileCount,
    long TotalBytes);

public sealed record FolderSyncPreview(
    string SourceDirectory,
    IReadOnlyList<FolderSyncFolderPreview> Folders,
    int TotalFiles,
    long TotalBytes);
