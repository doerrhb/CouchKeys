using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CouchKeys.Designer;

/// <summary>Reads and writes game.json profile files.</summary>
internal static class ProfileStore
{
    public const string SchemaVersion = "1.0";
    public const string FileName = "game.json";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonObject Read(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException("The file does not contain a JSON object.");

        if (!(root["schemaVersion"] is JsonValue v && v.TryGetValue<string>(out var version)) || version != SchemaVersion)
        {
            throw new InvalidDataException($"Unsupported schemaVersion. This Designer reads version {SchemaVersion}.");
        }
        return root;
    }

    public static void Write(string path, JsonNode profile)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("Choose a folder for the profile.");
        Directory.CreateDirectory(directory);

        // Write to a temp file first so a failed save never leaves a half-written game.json.
        var temp = path + ".tmp";
        File.WriteAllText(temp, profile.ToJsonString(WriteOptions) + Environment.NewLine, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
