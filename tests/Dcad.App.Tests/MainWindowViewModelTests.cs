// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>M5-T2: panel open/close, theme, language and status-bar toggles, each persisted.</summary>
public sealed class MainWindowViewModelTests
{
    private static string NewTempPath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");

    private static bool ContainsId(IRootDock root, string id) =>
        Flatten(root).Contains(id);

    private static IEnumerable<string> Flatten(IDockable dockable)
    {
        yield return dockable.Id;

        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var id in children.SelectMany(Flatten))
            {
                yield return id;
            }
        }
    }

    [Fact]
    public void HidingAPane_RemovesItFromTheVisibleLayout_AndShowingItRestoresIt()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));
        Assert.True(ContainsId(viewModel.Layout, "ProjectPane"));

        viewModel.IsProjectPaneVisible = false;
        Assert.False(ContainsId(viewModel.Layout, "ProjectPane"));

        viewModel.IsProjectPaneVisible = true;
        Assert.True(ContainsId(viewModel.Layout, "ProjectPane"));
    }

    [Fact]
    public void LoadingSettings_WithAPaneHidden_StartsWithItHidden()
    {
        var path = NewTempPath();
        new AppSettingsStore(path).Save(new AppSettings { ShowMessagesPane = false });

        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        Assert.False(ContainsId(viewModel.Layout, "MessagesPane"));
    }

    [Fact]
    public void TogglingAPane_PersistsTheNewState()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.IsCommandPaneVisible = false;

        Assert.False(new AppSettingsStore(path).Load().ShowCommandPane);
    }

    [AvaloniaFact]
    public void SettingTheme_PersistsIt()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.SetThemeDarkCommand.Execute(null);

        Assert.Equal(AppTheme.Dark, viewModel.Theme);
        Assert.Equal(AppTheme.Dark, new AppSettingsStore(path).Load().Theme);
    }

    [Fact]
    public void SettingLanguage_PersistsItAndShowsARestartNotice()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));
        Assert.Null(viewModel.LanguageChangeNotice);

        viewModel.SetLanguageVietnameseCommand.Execute(null);

        Assert.Equal("vi", viewModel.Language);
        Assert.NotNull(viewModel.LanguageChangeNotice);
        Assert.Equal("vi", new AppSettingsStore(path).Load().Language);
    }

    [Fact]
    public void SettingLanguage_ToTheCurrentLanguage_DoesNotShowARestartNotice()
    {
        var viewModel = new MainWindowViewModel(new AppSettingsStore(NewTempPath()));

        viewModel.SetLanguageEnglishCommand.Execute(null);

        Assert.Null(viewModel.LanguageChangeNotice);
    }

    [Fact]
    public void TogglingGridSnapOrtho_Persists()
    {
        var path = NewTempPath();
        var viewModel = new MainWindowViewModel(new AppSettingsStore(path));

        viewModel.IsGridEnabled = false;
        viewModel.IsSnapEnabled = false;
        viewModel.IsOrthoEnabled = true;

        var saved = new AppSettingsStore(path).Load();
        Assert.False(saved.GridEnabled);
        Assert.False(saved.SnapEnabled);
        Assert.True(saved.OrthoEnabled);
    }
}
