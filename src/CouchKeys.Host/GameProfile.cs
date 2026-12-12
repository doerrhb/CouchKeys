using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CouchKeys.Host;

internal enum ControlBehavior { Tap, Hold, Repeat, Toggle }

internal enum MacroOp { Down, Up, Delay }

internal abstract record ProfileAction;
internal sealed record KeyAction(ushort Code, ControlBehavior Behavior, int RepeatDelayMs, int RepeatIntervalMs) : ProfileAction;
internal sealed record ChordAction(ushort[] Modifiers, ushort Code, ControlBehavior Behavior) : ProfileAction;
internal sealed record MacroStep(MacroOp Op, ushort Code, int Ms);
internal sealed record MacroAction(IReadOnlyList<MacroStep> Steps) : ProfileAction;
internal sealed record PageAction(string PageId) : ProfileAction;
internal sealed record SliderAction(ushort DecreaseCode, ushort IncreaseCode, double PixelsPerPulse) : ProfileAction;

internal sealed record ProfileControl(string Id, string Type, bool Enabled, ProfileAction? Action);
internal sealed record ProfilePage(string Id, IReadOnlyDictionary<string, ProfileControl> Controls);

/// <summary>
/// A validated control profile. Only the Host resolves control IDs to key actions, so
/// the iPad never sends key codes.
/// </summary>
internal sealed class GameProfile
{
    public const string KeyboardId = "builtin-keyboard";

    private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> ModifierControls = new(StringComparer.Ordinal)
    {
        "ControlLeft", "ControlRight", "ShiftLeft", "ShiftRight", "AltLeft", "AltRight", "MetaLeft", "MetaRight",
    };
    private static readonly HashSet<string> ControlTypes = new(StringComparer.Ordinal) { "button", "label", "pageLink", "slider" };
    private static GameProfile? _keyboard;

    private GameProfile(string id, string name, string description, string version, string defaultPageId,
        IReadOnlyDictionary<string, ProfilePage> pages)
    {
        Id = id;
        Name = name;
        Description = description;
        Version = version;
        DefaultPageId = defaultPageId;
        Pages = pages;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string Version { get; }
    public string DefaultPageId { get; }
    public IReadOnlyDictionary<string, ProfilePage> Pages { get; }

    /// <summary>The built-in keyboard: every key is a button, modifiers latch as toggles.</summary>
    public static GameProfile Keyboard => _keyboard ??= BuildKeyboard();

    public static GameProfile Parse(string json)
    {
        using var document = ParseDocument(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw Invalid("The file must contain a JSON object.");
        if (Text(root, "schemaVersion", "profile") != "1.0") throw Invalid("Unsupported schemaVersion (expected 1.0).");

        var id = Text(root, "id", "profile");
        if (!IdPattern.IsMatch(id)) throw Invalid($"Profile id '{id}' must be lowercase letters, digits and hyphens.");
        if (id == KeyboardId) throw Invalid($"Profile id '{KeyboardId}' is reserved.");

        var name = Text(root, "name", "profile");
        var description = OptionalText(root, "description") ?? "";
        var version = Text(root, "version", "profile");
        var defaultPageId = Text(root, "defaultPageId", "profile");
        Element(root, "display", "profile", JsonValueKind.Object);

        var pages = new Dictionary<string, ProfilePage>(StringComparer.Ordinal);
        foreach (var pageElement in Element(root, "pages", "profile", JsonValueKind.Array).EnumerateArray())
        {
            var pageId = Text(pageElement, "id", "page");
            var where = $"page '{pageId}'";
            Text(pageElement, "name", where);

            var controls = new Dictionary<string, ProfileControl>(StringComparer.Ordinal);
            foreach (var controlElement in Element(pageElement, "controls", where, JsonValueKind.Array).EnumerateArray())
            {
                var control = ParseControl(controlElement, where);
                if (!controls.TryAdd(control.Id, control)) throw Invalid($"{where}: two controls use id '{control.Id}'.");
            }

            if (!pages.TryAdd(pageId, new ProfilePage(pageId, controls))) throw Invalid($"Two pages use id '{pageId}'.");
        }

        if (pages.Count == 0) throw Invalid("The profile has no pages.");
        if (!pages.ContainsKey(defaultPageId)) throw Invalid($"defaultPageId '{defaultPageId}' is not a page.");
        foreach (var page in pages.Values)
            foreach (var control in page.Controls.Values)
                if (control.Action is PageAction target && !pages.ContainsKey(target.PageId))
                    throw Invalid($"Control '{control.Id}' links to missing page '{target.PageId}'.");

        return new GameProfile(id, name, description, version, defaultPageId, pages);
    }

    private static GameProfile BuildKeyboard()
    {
        var controls = new Dictionary<string, ProfileControl>(StringComparer.Ordinal);
        foreach (var id in Controls.Ids)
        {
            Controls.TryGetCode(id, out var code);
            var behavior = ModifierControls.Contains(id) ? ControlBehavior.Toggle : ControlBehavior.Hold;
            controls[id] = new ProfileControl(id, "button", true, new KeyAction(code, behavior, 0, 0));
        }

        var pages = new Dictionary<string, ProfilePage>(StringComparer.Ordinal)
        {
            ["main"] = new ProfilePage("main", controls),
        };
        return new GameProfile(KeyboardId, "Full Keyboard", "All Keyboard keys in one page, no game profile", "1.0.0", "main", pages);
    }

    private static ProfileControl ParseControl(JsonElement element, string pageWhere)
    {
        var id = Text(element, "id", pageWhere);
        var where = $"{pageWhere}, control '{id}'";
        var type = Text(element, "type", where);
        if (!ControlTypes.Contains(type)) throw Invalid($"{where}: unknown type '{type}'.");

        var bounds = Element(element, "bounds", where, JsonValueKind.Object);
        Number(bounds, "x", where, 0, 1);
        Number(bounds, "y", where, 0, 1);
        Number(bounds, "width", where, 1e-6, 1);
        Number(bounds, "height", where, 1e-6, 1);

        var enabled = !(element.TryGetProperty("enabled", out var enabledElement) && enabledElement.ValueKind == JsonValueKind.False);

        ProfileAction? action = null;
        if (type == "pageLink")
        {
            action = new PageAction(Text(element, "targetPageId", where));
        }
        else if (type != "label" && element.TryGetProperty("action", out var actionElement)
            && actionElement.ValueKind != JsonValueKind.Null)
        {
            action = ParseAction(actionElement, where);
        }

        return new ProfileControl(id, type, enabled, action);
    }

    private static ProfileAction ParseAction(JsonElement action, string where)
    {
        var type = Text(action, "type", where);
        switch (type)
        {
            case "key":
            {
                var code = ParseKey(Element(action, "key", where, JsonValueKind.Object), where);
                var behavior = ParseBehavior(action, where, allowRepeat: true, allowToggle: true);
                var delay = 0;
                var interval = 0;
                if (behavior == ControlBehavior.Repeat)
                {
                    var repeat = Element(action, "repeat", where, JsonValueKind.Object);
                    delay = Integer(repeat, "initialDelayMs", where, 0, 5000);
                    interval = Integer(repeat, "intervalMs", where, 10, 5000);
                }
                return new KeyAction(code, behavior, delay, interval);
            }
            case "keyChord":
            {
                var modifiers = new List<ushort>();
                foreach (var modifier in Element(action, "modifiers", where, JsonValueKind.Array).EnumerateArray())
                {
                    var name = modifier.ValueKind == JsonValueKind.String ? modifier.GetString() : null;
                    if (name == null || !ModifierControls.Contains(name) || !Controls.TryGetCode(name, out var modifierCode))
                        throw Invalid($"{where}: unknown modifier '{name}'.");
                    modifiers.Add(modifierCode);
                }
                if (modifiers.Count == 0 || modifiers.Count > 4) throw Invalid($"{where}: a chord needs 1 to 4 modifiers.");
                var code = ParseKey(Element(action, "key", where, JsonValueKind.Object), where);
                var behavior = ParseBehavior(action, where, allowRepeat: false, allowToggle: false);
                return new ChordAction(modifiers.ToArray(), code, behavior);
            }
            case "macro":
            {
                var steps = new List<MacroStep>();
                foreach (var step in Element(action, "steps", where, JsonValueKind.Array).EnumerateArray())
                {
                    var op = Text(step, "op", where);
                    switch (op)
                    {
                        case "down":
                            steps.Add(new MacroStep(MacroOp.Down, ParseKey(Element(step, "key", where, JsonValueKind.Object), where), 0));
                            break;
                        case "up":
                            steps.Add(new MacroStep(MacroOp.Up, ParseKey(Element(step, "key", where, JsonValueKind.Object), where), 0));
                            break;
                        case "delay":
                            steps.Add(new MacroStep(MacroOp.Delay, 0, Integer(step, "ms", where, 0, 10000)));
                            break;
                        default:
                            throw Invalid($"{where}: unknown macro op '{op}'.");
                    }
                }
                if (steps.Count == 0 || steps.Count > 128) throw Invalid($"{where}: a macro needs 1 to 128 steps.");
                return new MacroAction(steps);
            }
            case "pageNavigation":
                return new PageAction(Text(action, "pageId", where));
            case "relativeSlider":
            {
                var decrease = ParseKey(Element(action, "decreaseKey", where, JsonValueKind.Object), where);
                var increase = ParseKey(Element(action, "increaseKey", where, JsonValueKind.Object), where);
                var pixels = Number(action, "pixelsPerPulse", where, 1e-6, 1000);
                return new SliderAction(decrease, increase, pixels);
            }
            default:
                throw Invalid($"{where}: unknown action type '{type}'.");
        }
    }

    private static ushort ParseKey(JsonElement key, string where)
    {
        if (Text(key, "mode", where) != "physicalKey") throw Invalid($"{where}: only physicalKey keys are supported.");
        var code = Text(key, "code", where);
        if (!Controls.TryGetCode(code, out var scanCode)) throw Invalid($"{where}: unknown key code '{code}'.");
        return scanCode;
    }

    private static ControlBehavior ParseBehavior(JsonElement action, string where, bool allowRepeat, bool allowToggle)
    {
        var behavior = Text(action, "behavior", where);
        switch (behavior)
        {
            case "tap": return ControlBehavior.Tap;
            case "hold": return ControlBehavior.Hold;
            case "repeat" when allowRepeat: return ControlBehavior.Repeat;
            case "toggle" when allowToggle: return ControlBehavior.Toggle;
            default: throw Invalid($"{where}: behavior '{behavior}' is not allowed here.");
        }
    }

    private static JsonDocument ParseDocument(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw Invalid($"Not valid JSON: {ex.Message}");
        }
    }

    private static InvalidDataException Invalid(string message) => new(message);

    private static string Text(JsonElement element, string property, string where)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw Invalid($"{where}: missing text '{property}'.");
        }
        return value.GetString()!;
    }

    private static string? OptionalText(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static JsonElement Element(JsonElement element, string property, string where, JsonValueKind kind)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != kind)
            throw Invalid($"{where}: '{property}' must be a {kind.ToString().ToLowerInvariant()}.");
        return value;
    }

    private static int Integer(JsonElement element, string property, string where, int min, int max)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number) || number < min || number > max)
        {
            throw Invalid($"{where}: '{property}' must be a whole number from {min} to {max}.");
        }
        return number;
    }

    private static double Number(JsonElement element, string property, string where, double min, double max)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Number)
            throw Invalid($"{where}: '{property}' must be a number.");
        var number = value.GetDouble();
        if (number < min || number > max) throw Invalid($"{where}: '{property}' must be from {min} to {max}.");
        return number;
    }
}
