using Newtonsoft.Json.Linq;

namespace GamesLauncher.Platforms.SyncEngines.Epic.Models
{
    internal class EpicGame
    {
        public required string DisplayName { get; set; }
        public required string CatalogNamespace { get; set; }
        public required string CatalogItemId { get; set; }
        public required string AppName { get; set; }
        public required string? InstallLocation { get; set; }
        public required string? LaunchExecutable { get; set; }

        internal static EpicGame? CreateFromJObject(JObject? jObject)
        {
            if (jObject == null)
                return null;

            var displayName = jObject.Value<string?>(nameof(DisplayName));
            var catalogNamespace = jObject.Value<string?>(nameof(CatalogNamespace));
            var catalogItemId = jObject.Value<string?>(nameof(CatalogItemId));
            var appName = jObject.Value<string?>(nameof(AppName));
            var installLocation = jObject.Value<string?>(nameof(InstallLocation));
            var launchExecutable = jObject.Value<string?>(nameof(LaunchExecutable));
            var manifestLocation = jObject.Value<string?>("ManifestLocation");

            if (displayName == null || catalogNamespace == null || catalogItemId == null || appName == null || manifestLocation == null)
                return null;

            // Addon/DLC has MainGameCatalogItemId pointing at the base game; some base games (e.g. Dying Light) leave it empty
            var mainGameCatalogItemId = jObject.Value<string?>("MainGameCatalogItemId");
            if (!string.IsNullOrEmpty(mainGameCatalogItemId) && mainGameCatalogItemId != catalogItemId)
                return null;

            if (jObject.Value<bool?>("bIsIncompleteInstall") == true) // If game installation is not completed this flag is true
                return null;

            if (Directory.Exists(Path.Combine(manifestLocation)) == false) //When no manifest location is present we can assume game has been unisntalled
                return null;

            return new EpicGame
            {
                DisplayName = displayName,
                CatalogNamespace = catalogNamespace,
                CatalogItemId = catalogItemId,
                AppName = appName,
                InstallLocation = installLocation,
                LaunchExecutable = launchExecutable,
            };
        }

        internal static EpicGame? CreateFromV2(JObject installation, JObject? catalogItem)
        {
            var catalogNamespace = installation.Value<string?>("namespace");
            var catalogItemId = installation.Value<string?>("itemId");
            var appName = installation.Value<string?>("artifactId");
            var installLocation = installation.Value<string?>("dir");

            if (catalogNamespace == null || catalogItemId == null || appName == null || installLocation == null)
                return null;

            if (installation.Value<bool?>("complete") != true)
                return null;

            // Addon/DLC points at the base game
            var mainGameItemId = (catalogItem?["mainGameItem"] as JObject)?.Value<string?>("id");
            if (!string.IsNullOrEmpty(mainGameItemId) && mainGameItemId != catalogItemId)
                return null;

            if (Directory.Exists(installLocation) == false)
                return null;

            return new EpicGame
            {
                // The catalog is only a cache, so fall back to the folder name when it lacks the game
                // shortcut: hidden and last played games are matched by title, so they are not recognized under the fallback name; goes away once they are matched by a unique id
                DisplayName = catalogItem?.Value<string?>("title") ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(installLocation)),
                CatalogNamespace = catalogNamespace,
                CatalogItemId = catalogItemId,
                AppName = appName,
                InstallLocation = installLocation,
                LaunchExecutable = installation.Value<string?>("launchExecutable"),
            };
        }
    }
}
