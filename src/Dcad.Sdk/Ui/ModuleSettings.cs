// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;

namespace Dcad.Sdk.Ui;

/// <summary>
/// Small values a module or plugin keeps between runs (D-71): favourites, pane sizes. The shell stores them in its own
/// settings file under the given key, so the App never needs to know a module's settings. Keys are namespaced by the
/// module ("library.favourites"). Values are text; <see cref="ModuleSettingsExtensions"/> reads and writes JSON.
/// </summary>
public interface IModuleSettings
{
    /// <summary>The stored text, or null when the key has none.</summary>
    string? Read(string key);

    /// <summary>Stores the text (null removes the key). A store that cannot be written loses only this value.</summary>
    void Write(string key, string? value);
}

public static class ModuleSettingsExtensions
{
    /// <summary>The value stored as JSON under <paramref name="key"/>; <paramref name="fallback"/> when there is none or it
    /// cannot be read (an older or damaged value never breaks the module).</summary>
    public static T Get<T>(this IModuleSettings settings, string key, T fallback)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Read(key) is not { } text)
        {
            return fallback;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(text) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    public static void Set<T>(this IModuleSettings settings, string key, T value)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Write(key, JsonSerializer.Serialize(value));
    }
}

/// <summary>Module settings kept only while the app runs: a host without a settings file, and tests.</summary>
public sealed class InMemoryModuleSettings : IModuleSettings
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public string? Read(string key) => _values.GetValueOrDefault(key);

    public void Write(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (value is null)
        {
            _values.Remove(key);
        }
        else
        {
            _values[key] = value;
        }
    }
}
