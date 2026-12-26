using Flow.Launcher.Plugin;
using GamesLauncher.Platforms.SyncEngines.Common.Interfaces;
using GamesLauncher.Platforms.SyncEngines.Epic.Models;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ErrorEventArgs = Newtonsoft.Json.Serialization.ErrorEventArgs;

namespace GamesLauncher.Platforms.SyncEngines.Epic
{
    internal class EpicSyncEngine : ISyncEngine
    {
        public string PlatformName => "Epic Games Launcher";
        public IEnumerable<Game> SynchronizedGames { get; private set; } = Array.Empty<Game>();

        private readonly IPublicAPI publicApi;

        public EpicSyncEngine(IPublicAPI publicApi)
        {
            this.publicApi = publicApi;
        }

        public async Task SynchronizeGames()
        {
            // Both launchers use the same launch URI, so only the source of installed games differs
            var epicGames = (await EpicV2GamesReader.GetGames())
                .Concat(await GetEpicGamesFromMetadata())
                .DistinctBy(x => (x.CatalogNamespace, x.CatalogItemId, x.AppName));

            var syncedGames = new List<Game>();

            foreach (var epicGame in epicGames)
            {
                syncedGames.Add(new Game(
                    title: epicGame.DisplayName,
                    runTask: PrepareRunTask(epicGame.CatalogNamespace, epicGame.CatalogItemId, epicGame.AppName),
                    iconPath: PrepareIconPath(epicGame),
                    platform: PlatformName,
                    iconDelegate: null
                    ));
            }

            SynchronizedGames = syncedGames;
        }

        private static async Task<IEnumerable<EpicGame>> GetEpicGamesFromMetadata()
        {
            var metadataDir = Registry.GetValue(EpicGamesConsts.RegKeyPath, EpicGamesConsts.RegKeyValueName, string.Empty) as string;

            if (string.IsNullOrEmpty(metadataDir) || Directory.Exists(metadataDir) == false)
                return Array.Empty<EpicGame>();

            var epicGames = new List<EpicGame>();


            foreach (var metadataFile in Directory.EnumerateFiles(metadataDir, "*.item", SearchOption.AllDirectories))
            {
                var fileContent = await File.ReadAllTextAsync(metadataFile);

                var jObject = JsonConvert.DeserializeObject<JObject>(fileContent, new JsonSerializerSettings
                {
                    Error = delegate (object? sender, ErrorEventArgs args)  // When malfunctioned JSON return null
                    {
                        args.ErrorContext.Handled = true;
                    }
                });

                var game = EpicGame.CreateFromJObject(jObject);

                if (game != null)
                    epicGames.Add(game);
            }

            return epicGames;
        }

        private Func<Task> PrepareRunTask(string catalogNamespace, string catalogItemId, string appName)
        {
            var launchUriString = $"com.epicgames.launcher://apps/{catalogNamespace}%3A{catalogItemId}%3A{appName}?action=launch&silent=true";

            return () =>
            {
                publicApi.OpenAppUri(new Uri(launchUriString));
                return Task.CompletedTask;
            };
        }

        private static string PrepareIconPath(EpicGame epicGame)
        {
            if (epicGame.InstallLocation != null && epicGame.LaunchExecutable != null)
            {
                var exePath = Path.Combine(epicGame.InstallLocation, epicGame.LaunchExecutable);

                if (File.Exists(exePath))
                    return exePath;
            }

            return Path.Combine("Icons", "epic.png");
        }

    }
}
