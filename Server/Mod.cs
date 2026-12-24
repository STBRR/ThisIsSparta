using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Web;
using SPTarkov.Server.Web.Models.Configs;
using SPTarkov.Server.Web.Services;

namespace ThisIsSparta.Server;

/// <summary>IModBlazorMetadata with a HomePage is what lists the mod in SIC's "Mods" section.</summary>
public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "com.socat.sparta";
    public string Name { get; init; } = "ThisIsSparta";
    public string Author { get; init; } = "Socat";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("1.0.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";

    // No wwwroot folder: the page only uses MudBlazor, which SIC already serves.
    public string? WWWRootUrl { get; init; }
    public string? HomePage { get; init; } = "/thisissparta";
    public string? HomePageDescription { get; init; } = "Set how hard locked doors are to kick open, and how much Strength helps.";
}

[Injectable(InjectionType.Singleton)]
public class KickConfigStore
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public string FilePath { get; } = Path.Combine(Path.GetDirectoryName(typeof(KickConfigStore).Assembly.Location)!, "config.json");

    /// <summary>Never replaced, only changed in place: SIC keeps a reference to it.</summary>
    public KickConfig Config { get; } = new();

    public KickConfigStore(ISptLogger<KickConfigStore> logger)
    {
        try
        {
            if (File.Exists(FilePath))
            {
                if (JsonSerializer.Deserialize<KickConfig>(File.ReadAllText(FilePath)) is { } loaded)
                {
                    Config.CopyFrom(loaded);
                }
            }
            else
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Config, Indented));
            }
        }
        catch (Exception ex)
        {
            logger.Error($"[ThisIsSparta] config.json could not be used, using defaults: {ex.Message}");
        }
    }

    public async Task SaveAndApplyAsync(KickConfig edited, CancellationToken cancellationToken)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(edited, Indented), cancellationToken);
            if (!ReferenceEquals(edited, Config))
            {
                Config.CopyFrom(edited);
            }
        }
        finally
        {
            _fileLock.Release();
        }
    }
}

/// <summary>Also lists the settings under Configs, like XP Rates does.</summary>
[Injectable]
public class KickConfigProvider(KickConfigStore store) : IConfigEditorConfigProvider
{
    public IEnumerable<ConfigEditorConfigRegistration> GetConfigs()
    {
        yield return ConfigEditorConfigRegistration.Create("com.socat.sparta", "ThisIsSparta", store.Config, store.FilePath) with
        {
            SaveToDiskAsync = async (edited, cancellationToken) => await store.SaveAndApplyAsync((KickConfig)edited, cancellationToken),
        };
    }
}

[Injectable]
public class KickRouter(JsonUtil json, KickConfigStore store) : StaticRouter(json,
[
    new RouteAction<EmptyRequestData>("/thisissparta/config",
        (_, _, _, _, _) => new ValueTask<string>(JsonSerializer.Serialize(store.Config))),
]);

[Injectable]
public class KickMod(ISptLogger<KickMod> logger, KickConfigStore store) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        logger.Info($"[ThisIsSparta] loaded{(store.Config.Enabled ? "" : " (disabled in its config)")}");
        return Task.CompletedTask;
    }
}
