// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.App.ViewModels;

namespace Dcad.App.Settings;

/// <summary>
/// Loads and saves <see cref="AppSettings"/> as JSON at <see cref="FilePath"/> (by default, a
/// per-user file under the OS application-data folder). A missing or unreadable file is treated as
/// "use defaults" rather than an error, since this is a convenience boundary, not project data.
/// </summary>
public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public AppSettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dcad", "settings.json"))
    {
    }

    public AppSettingsStore(string filePath) => FilePath = filePath;

    public string FilePath { get; }

    /// <summary>Raised after the settings were written, with what was written, so a setting that applies at once (CR-05) can follow.</summary>
    public event EventHandler<AppSettings>? Saved;

    /// <summary>
    /// Reads the settings, tolerating what an older or newer version, or a hand edit, left behind (docs/ui SH-21): a
    /// missing key keeps its default, an unknown key is ignored, and a value of the wrong type or a null resets only that
    /// key - the rest of the file (recent projects, theme, ...) is kept rather than every setting falling back together.
    /// </summary>
    public AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new AppSettings();
        }

        try
        {
            // The common case reads the text once; only a file that does not read as a whole is taken apart key by key.
            var text = File.ReadAllText(FilePath);
            return Normalize(TryDeserialize(text) ?? (JsonNode.Parse(text) is JsonObject json ? WithoutBadValues(json) : new AppSettings()));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
            or ArgumentException) // a duplicate key: JsonObject refuses it where the serializer keeps the last value
        {
            return new AppSettings();
        }
    }

    private static AppSettings? TryDeserialize(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(text, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AppSettings? TryDeserialize(JsonObject json)
    {
        try
        {
            return json.Deserialize<AppSettings>(JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The settings from every key that reads on its own; a key that does not is left at its default.</summary>
    private static AppSettings WithoutBadValues(JsonObject json)
    {
        var good = new JsonObject();
        foreach (var (name, value) in json)
        {
            if (TryDeserialize(new JsonObject { [name] = value?.DeepClone() }) is not null)
            {
                good[name] = value?.DeepClone();
            }
        }

        return TryDeserialize(good) ?? new AppSettings();
    }

    /// <summary>A null where a value is required ("RecentProjects": null) or a number out of range (an autosave interval
    /// the timer cannot take) takes the default, never a value the shell would trip over.</summary>
    private static AppSettings Normalize(AppSettings settings)
    {
        var defaults = new AppSettings();
        return settings with
        {
            Language = string.IsNullOrWhiteSpace(settings.Language) ? defaults.Language : settings.Language,
            AutosaveMinutes = settings.AutosaveMinutes is >= 0 and <= GeneralSettingsViewModel.MaxAutosaveMinutes ? settings.AutosaveMinutes : defaults.AutosaveMinutes,
            UndoLimit = settings.UndoLimit is >= 1 and <= GeneralSettingsViewModel.MaxUndoLimit ? settings.UndoLimit : defaults.UndoLimit,
            RecentProjects = settings.RecentProjects is null ? defaults.RecentProjects : [.. settings.RecentProjects.Where(p => !string.IsNullOrWhiteSpace(p))],
            LibrarySources = settings.LibrarySources is null ? null : [.. settings.LibrarySources.Where(l => l is { Path.Length: > 0 }).DistinctBy(l => l.Path, StringComparer.OrdinalIgnoreCase)],
            LeftColumnWidth = settings.LeftColumnWidth is >= AppSettings.MinLeftColumnWidth and <= AppSettings.MaxLeftColumnWidth ? settings.LeftColumnWidth : defaults.LeftColumnWidth,
            RightColumnWidth = settings.RightColumnWidth is >= AppSettings.MinRightColumnWidth and <= AppSettings.MaxRightColumnWidth ? settings.RightColumnWidth : defaults.RightColumnWidth,
            MainWindow = settings.MainWindow is { Width: > 0 and < 100_000, Height: > 0 and < 100_000 } bounds ? bounds : null,
            ProjectTabs = (settings.ProjectTabs ?? defaults.ProjectTabs)
                .Where(p => p.Value is { Documents: not null } && !string.IsNullOrWhiteSpace(p.Key))
                .DistinctBy(p => p.Key, StringComparer.OrdinalIgnoreCase) // keys read from the file may differ only by case
                .ToDictionary(
                    p => p.Key,
                    p => p.Value with { Documents = [.. p.Value.Documents.Where(d => d is { Kind.Length: > 0 })] },
                    StringComparer.OrdinalIgnoreCase) is { Count: > 0 } layouts ? layouts : AppSettings.NoProjectTabs,
            Dialogs = (settings.Dialogs ?? defaults.Dialogs)
                .Where(d => d.Value is { Width: > 0 and < 100_000, Height: > 0 and < 100_000 })
                .ToDictionary(d => d.Key, d => d.Value, StringComparer.Ordinal) is { Count: > 0 } dialogs ? dialogs : AppSettings.NoDialogs,
            Modules = (settings.Modules ?? defaults.Modules)
                .Where(m => !string.IsNullOrWhiteSpace(m.Key) && m.Value is not null)
                .ToDictionary(m => m.Key, m => m.Value, StringComparer.Ordinal) is { Count: > 0 } modules ? modules : AppSettings.NoModules,
        };
    }

    /// <summary>Load, change, save - for what the shell keeps as it goes (layout, recent projects). A settings file that
    /// cannot be written loses only this update: it never fails the action that triggered it.</summary>
    public void TryUpdate(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        try
        {
            Save(change(Load()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A convenience boundary, like Load.
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Write-then-rename (same pattern as Dcad.IO.Project.ProjectStorage, ADR 0004) so a crash or
        // power loss mid-write never leaves settings.json truncated or holding invalid JSON.
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tempPath, FilePath, overwrite: true);
        Saved?.Invoke(this, settings);
    }
}
