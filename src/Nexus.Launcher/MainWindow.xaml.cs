using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Nexus.Core.Services;

namespace Nexus.Launcher;

public partial class MainWindow : Window
{
    private readonly HttpClient _httpClient = new();
    private readonly MinecraftVersionService _versionService;
    private readonly InstanceService _instanceService;
    private readonly ModrinthClient _modrinthClient;
    private readonly ModrinthInstallService _modrinthInstallService;
    private readonly ModManagerService _modManagerService = new();
    private readonly MinecraftDirectoryService _directoryService = new();
    private readonly FolderSyncService _folderSyncService = new();

    public MainWindow()
    {
        InitializeComponent();
        _versionService = new MinecraftVersionService(_httpClient);
        _instanceService = new InstanceService();
        _modrinthClient = new ModrinthClient(_httpClient);
        _modrinthInstallService = new ModrinthInstallService(_httpClient);
        Loaded += MainWindow_Loaded;
        Closed += (_, _) => _httpClient.Dispose();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LauncherWebView.EnsureCoreWebView2Async();
            LauncherWebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            LauncherWebView.CoreWebView2.Settings.IsWebMessageEnabled = true;

            var assembly = Assembly.GetExecutingAssembly();
            var html = ReadEmbeddedText(assembly, ".UI.index.html");
            var css = ReadEmbeddedText(assembly, ".UI.styles.css");
            var javascript = ReadEmbeddedText(assembly, ".UI.app.js");

            html = html.Replace("<link rel=\"stylesheet\" href=\"styles.css\">", "<style>\n" + css + "\n</style>", StringComparison.Ordinal);
            html = html.Replace("<script src=\"app.js\"></script>", "<script>\n" + javascript + "\n</script>", StringComparison.Ordinal);
            LauncherWebView.NavigateToString(html);
        }
        catch (Exception ex)
        {
            MessageBox.Show("NEXUS could not initialize its interface. Please install or repair the Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NEXUS Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? requestId = null;
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            requestId = root.GetProperty("id").GetString();
            var action = root.GetProperty("action").GetString();
            var parameters = root.TryGetProperty("parameters", out var p) ? p : default;
            object result = action switch
            {
                "getVersions" => await GetVersionsAsync(),
                "searchMods" => await SearchModsAsync(parameters),
                "installMod" => await InstallModAsync(parameters),
                "getManagedMods" => await GetManagedModsAsync(parameters),
                "setModEnabled" => await SetModEnabledAsync(parameters),
                "removeMod" => await RemoveModAsync(parameters),
                "getInstances" => await _instanceService.GetInstancesAsync(),
                "getDefaultMinecraftDirectory" => new { path = _directoryService.GetDefaultMinecraftDirectory() },
                "previewSync" => await PreviewSyncAsync(parameters),
                "importSync" => await ImportSyncAsync(parameters),
                "createInstance" => await CreateInstanceAsync(parameters),
                _ => throw new InvalidOperationException("Unknown launcher action.")
            };
            await SendResponseAsync(requestId, result, null);
        }
        catch (Exception ex)
        {
            if (requestId is not null)
                await SendResponseAsync(requestId, null, ex.Message);
        }
    }

    private async Task<object> GetVersionsAsync()
    {
        var manifest = await _versionService.GetManifestAsync();
        return new { latestRelease = manifest.Latest.Release, versions = manifest.Versions
            .Where(v => v.Type == "release")
            .Select(v => new { v.Id, v.ReleasedAt })
            .ToArray() };
    }

    private async Task<object> SearchModsAsync(JsonElement p)
    {
        var query = p.TryGetProperty("query", out var q) ? q.GetString() ?? "" : "";
        var version = p.TryGetProperty("version", out var v) ? v.GetString() : null;
        var loader = p.TryGetProperty("loader", out var l) ? l.GetString() : null;
        var result = await _modrinthClient.SearchModsAsync(query, version, loader);
        return new { result.TotalHits, hits = result.Hits.Select(x => new {
            x.ProjectId, x.Slug, x.Title, x.Description, x.Author, x.Categories,
            x.Downloads, iconUrl = x.IconUrl?.ToString()
        }).ToArray() };
    }

    private async Task<object> InstallModAsync(JsonElement p)
    {
        var projectId = p.GetProperty("projectId").GetString() ?? "";
        var instanceId = p.GetProperty("instanceId").GetString() ?? "";
        var instances = await _instanceService.GetInstancesAsync();
        var instance = instances.SingleOrDefault(x => string.Equals(x.Id, instanceId, StringComparison.Ordinal));
        if (instance is null) throw new InvalidOperationException("Choose a valid NEXUS instance.");
        var root = Path.GetFullPath(_instanceService.InstancesRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var directory = Path.GetFullPath(instance.Directory);
        if (!directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The selected instance path is outside NEXUS storage.");
        return await _modrinthInstallService.InstallAsync(projectId, instance);
    }


    private async Task<object> GetManagedModsAsync(JsonElement p)
    {
        var instance = await FindInstanceAsync(p);
        return await _modManagerService.GetModsAsync(instance);
    }

    private async Task<object> SetModEnabledAsync(JsonElement p)
    {
        var instance = await FindInstanceAsync(p);
        var fileName = p.GetProperty("fileName").GetString() ?? "";
        var enabled = p.GetProperty("enabled").GetBoolean();
        return await _modManagerService.SetEnabledAsync(instance, fileName, enabled);
    }

    private async Task<object> RemoveModAsync(JsonElement p)
    {
        var instance = await FindInstanceAsync(p);
        var fileName = p.GetProperty("fileName").GetString() ?? "";
        await _modManagerService.RemoveAsync(instance, fileName);
        return new { removed = true, fileName };
    }

    private async Task<Nexus.Core.Models.MinecraftInstance> FindInstanceAsync(JsonElement p)
    {
        var instanceId = p.GetProperty("instanceId").GetString() ?? "";
        var instances = await _instanceService.GetInstancesAsync();
        var instance = instances.SingleOrDefault(x => string.Equals(x.Id, instanceId, StringComparison.Ordinal));
        if (instance is null)
            throw new InvalidOperationException("Choose a valid NEXUS instance.");
        var root = Path.GetFullPath(_instanceService.InstancesRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var directory = Path.GetFullPath(instance.Directory);
        if (!directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The selected instance path is outside NEXUS storage.");
        return instance;
    }

    private async Task<object> PreviewSyncAsync(JsonElement p)
    {
        var source = p.GetProperty("source").GetString() ?? "";
        var folders = p.GetProperty("folders").EnumerateArray()
            .Select(item => item.GetString() ?? "")
            .ToArray();
        return await _folderSyncService.PreviewAsync(source, folders);
    }

    private async Task<object> CreateInstanceAsync(JsonElement p)
    {
        var name = p.GetProperty("name").GetString() ?? "";
        var version = p.GetProperty("version").GetString() ?? "";
        var loader = p.GetProperty("loader").GetString() ?? "Vanilla";
        return await _instanceService.CreateInstanceAsync(name, version, loader);
    }

    private async Task<object> ImportSyncAsync(JsonElement p)
    {
        var source = p.GetProperty("source").GetString() ?? "";
        var instanceId = p.GetProperty("instanceId").GetString() ?? "";
        var folders = p.GetProperty("folders").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
        var instances = await _instanceService.GetInstancesAsync();
        var instance = instances.SingleOrDefault(x => string.Equals(x.Id, instanceId, StringComparison.Ordinal));
        if (instance is null) throw new InvalidOperationException("Choose a valid NEXUS instance.");
        return await _folderSyncService.ImportAsync(source, instance.Directory, folders);
    }

    private Task SendResponseAsync(string id, object? data, string? error)
    {
        if (LauncherWebView.CoreWebView2 is null) return Task.CompletedTask;
        var payload = JsonSerializer.Serialize(
            new { id, data, error },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        LauncherWebView.CoreWebView2.PostWebMessageAsJson(payload);
        return Task.CompletedTask;
    }

    private static string ReadEmbeddedText(Assembly assembly, string resourceSuffix)
    {
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resourceName is null)
            throw new InvalidOperationException("Embedded launcher resource not found: " + resourceSuffix);
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Could not open embedded launcher resource: " + resourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}