namespace Nexus.Core.Models;

public sealed record MinecraftInstance(
    string Id,
    string Name,
    string MinecraftVersion,
    string Loader,
    string Directory,
    DateTimeOffset CreatedAt);
