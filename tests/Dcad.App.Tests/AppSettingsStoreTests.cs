// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Settings;

namespace Dcad.App.Tests;

/// <summary>M5-T2: shell preferences persist across restarts, and a missing/corrupt file falls back to defaults.</summary>
public sealed class AppSettingsStoreTests
{
    private static string NewTempPath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");

    [Fact]
    public void Load_WithNoFileYet_ReturnsDefaults()
    {
        var store = new AppSettingsStore(NewTempPath());

        var settings = store.Load();

        Assert.Equal(new AppSettings(), settings);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEveryField()
    {
        var store = new AppSettingsStore(NewTempPath());
        var saved = new AppSettings
        {
            Theme = AppTheme.Dark,
            Language = "vi",
            ShowProjectPane = false,
            ShowPropertiesPane = false,
            OutputOpen = true,
            GridEnabled = false,
            SnapEnabled = false,
            OrthoEnabled = true,
            RecentProjects = ["C:\\projects\\a", "C:\\projects\\b"],
        };

        store.Save(saved);
        var loaded = store.Load();

        // AppSettings is a record, so its generated Equals compares RecentProjects by reference
        // (IReadOnlyList<string> has no value equality); a JSON round trip always produces a new
        // list instance, so that field is asserted separately via content instead.
        Assert.Equal(saved with { RecentProjects = [] }, loaded with { RecentProjects = [] });
        Assert.Equal(saved.RecentProjects, loaded.RecentProjects);
    }

    [Fact]
    public void Save_DoesNotLeaveATempFileBehind()
    {
        var path = NewTempPath();
        var store = new AppSettingsStore(path);

        store.Save(new AppSettings());

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"), "Save should rename the temp file into place, not leave it alongside the real one.");
    }

    [Fact]
    public void Load_WithCorruptFile_ReturnsDefaultsInsteadOfThrowing()
    {
        var path = NewTempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not valid json");
        var store = new AppSettingsStore(path);

        var settings = store.Load();

        Assert.Equal(new AppSettings(), settings);
    }

    [Fact]
    public void Load_KeepsEveryGoodValue_WhenOneValueIsBad_AndIgnoresUnknownKeys()
    {
        // docs/ui SH-21: loading tolerates missing / unknown keys - and one bad value costs only that value.
        var path = NewTempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            {
              "Theme": "Purple",
              "Language": "vi",
              "UndoLimit": "lots",
              "AutosaveMinutes": 9,
              "RecentProjects": ["/projects/a", ""],
              "SomethingFromANewerVersion": { "x": 1 }
            }
            """);

        var settings = new AppSettingsStore(path).Load();

        Assert.Equal(AppTheme.System, settings.Theme); // bad: default
        Assert.Equal(200, settings.UndoLimit); // bad: default
        Assert.Equal("vi", settings.Language);
        Assert.Equal(9, settings.AutosaveMinutes);
        Assert.Equal(["/projects/a"], settings.RecentProjects); // blank entries dropped
    }

    [Fact]
    public void Load_WithNulls_TakesTheDefaults()
    {
        var path = NewTempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{ "RecentProjects": null, "Language": null, "GridEnabled": false }""");

        var settings = new AppSettingsStore(path).Load();

        Assert.Empty(settings.RecentProjects);
        Assert.Equal("en", settings.Language);
        Assert.False(settings.GridEnabled);
    }

    [Fact]
    public void Load_WithADuplicateKey_KeepsTheLastValue_AndAFileThatDoesNotReadStillNeverThrows()
    {
        var path = NewTempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{ "UndoLimit": 5, "UndoLimit": 7 }""");

        Assert.Equal(7, new AppSettingsStore(path).Load().UndoLimit);

        File.WriteAllText(path, """{ "UndoLimit": 5, "UndoLimit": 7, "Theme": "Purple" }""");

        Assert.Equal(new AppSettings(), new AppSettingsStore(path).Load());
    }

    [Fact]
    public void Load_WithANumberOutOfRange_TakesTheDefault()
    {
        // An autosave interval the timer cannot take (> ~49 days) would otherwise fail the session at start.
        var path = NewTempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{ "AutosaveMinutes": 100000, "UndoLimit": -3 }""");

        var settings = new AppSettingsStore(path).Load();

        Assert.Equal(new AppSettings().AutosaveMinutes, settings.AutosaveMinutes);
        Assert.Equal(new AppSettings().UndoLimit, settings.UndoLimit);
    }
}
