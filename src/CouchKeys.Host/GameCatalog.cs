using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CouchKeys.Host;

/// <summary>
/// Finds game profiles anywhere under the Games folder next to the executable. Folder names are
/// for organization only: a profile's name and id come from its JSON. A .json file is a profile
/// when its root object has a schemaVersion. Scanned on every request, so new profiles appear
/// without a restart.
/// </summary>
internal static class GameCatalog
{
    private const long MaxProfileBytes = 1024 * 1024;

    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Games");

    public static GameListing Scan()
    {
        var games = new List<GameSummary>();
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in Enumerate())
        {
            var label = Path.GetRelativePath(Folder, entry.Path);
            if (entry.Game is null)
            {
                errors.Add($"{label}: {entry.Error}");
                continue;
            }

            var profile = entry.Game.Profile;
            if (!seen.Add(profile.Id))
            {
                errors.Add($"{label}: another profile already uses id '{profile.Id}'.");
                continue;
            }

            games.Add(new GameSummary(profile.Id, profile.Name, profile.Description, profile.Version));
        }

        games.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return new GameListing(games, errors);
    }

    /// <summary>Returns the first valid profile with this id, with its JSON text, or null.</summary>
    public static GameFile? Find(string id)
    {
        foreach (var entry in Enumerate())
        {
            if (entry.Game is { } game && game.Profile.Id == id)
            {
                return game;
            }
        }

        return null;
    }

    private static IEnumerable<CatalogEntry> Enumerate()
    {
        if (!Directory.Exists(Folder))
        {
            yield break;
        }

        var files = Directory.EnumerateFiles(Folder, "*.json", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            CatalogEntry? entry = null;
            try
            {
                if (new FileInfo(file).Length > MaxProfileBytes)
                {
                    throw new InvalidDataException("The file is larger than 1 MB.");
                }

                var json = File.ReadAllText(file);
                if (IsProfileCandidate(json))
                {
                    entry = new CatalogEntry(file, new GameFile(GameProfile.Parse(json), json), null);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                entry = new CatalogEntry(file, null, ex.Message);
            }

            if (entry is not null)
            {
                yield return entry;
            }
        }
    }

    private static bool IsProfileCandidate(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("schemaVersion", out _);
        }
        catch (JsonException)
        {
            // Not valid JSON. Report it as a broken profile so the user can see the error.
            return true;
        }
    }

    private sealed record CatalogEntry(string Path, GameFile? Game, string? Error);
}

internal sealed record GameFile(GameProfile Profile, string Json);

internal sealed record GameSummary(string Id, string Name, string Description, string Version);

internal sealed record GameListing(IReadOnlyList<GameSummary> Games, IReadOnlyList<string> Errors);
