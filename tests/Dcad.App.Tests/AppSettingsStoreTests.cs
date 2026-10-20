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
            ShowMessagesPane = false,
            ShowCommandPane = false,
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
}
