using GamesLauncher.Platforms.SyncEngines.Epic.Models;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GamesLauncher.Platforms.SyncEngines.Epic
{
    /// <summary>
    /// Reads games installed by the rewritten Epic Games Launcher, which no longer writes *.item manifests.
    /// </summary>
    internal static class EpicV2GamesReader
    {
        internal static async Task<IEnumerable<EpicGame>> GetGames()
        {
            var appDataDir = Registry.GetValue(EpicGamesConsts.V2RegKeyPath, EpicGamesConsts.V2RegKeyValueName, string.Empty) as string;

            if (string.IsNullOrEmpty(appDataDir))
                return Array.Empty<EpicGame>();

            return await GetGames(appDataDir);
        }

        internal static async Task<IEnumerable<EpicGame>> GetGames(string appDataDir)
        {
            var installationsFile = Path.Combine(appDataDir, "installations.jsonl");

            if (File.Exists(installationsFile) == false)
                return Array.Empty<EpicGame>();

            var installations = ReplayInstallationsLog(await ReadSharedAsync(installationsFile));

            if (installations.Count == 0)
                return Array.Empty<EpicGame>();

            var catalogFile = Path.Combine(appDataDir, "cache", "prod", "catalog-cache.json");
            var catalog = File.Exists(catalogFile)
                ? ParseOrNull(await ReadSharedAsync(catalogFile))?["items"] as JObject
                : null;

            return installations
                .Select(x => EpicGame.CreateFromV2(x, (catalog?[x.Value<string?>("itemId") ?? string.Empty] as JObject)?["item"] as JObject))
                .OfType<EpicGame>()
                .ToList();
        }

        // The file is an append-only log: the last entry of each installationId wins, "deleted" entries remove it
        private static ICollection<JObject> ReplayInstallationsLog(string log)
        {
            var installations = new Dictionary<string, JObject>();

            foreach (var line in log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var entry = ParseOrNull(line);
                var installationId = entry?.Value<string?>("installationId");

                if (entry == null || installationId == null) // Header or a line that is just being written
                    continue;

                if (entry.Value<bool?>("deleted") == true)
                    installations.Remove(installationId);
                else
                    installations[installationId] = entry;
            }

            return installations.Values;
        }

        private static JObject? ParseOrNull(string json)
        {
            try
            {
                return JObject.Parse(json);
            }
            catch (JsonReaderException)
            {
                return null;
            }
        }

        // Running launcher may keep these files open for writing, which File.ReadAllTextAsync does not tolerate
        private static async Task<string> ReadSharedAsync(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync();
        }
    }
}
