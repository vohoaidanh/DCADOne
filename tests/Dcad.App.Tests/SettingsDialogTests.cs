// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>docs/ui SH-21: the Settings dialog lists the registered pages, creates a page when it is shown, resets one
/// page or all of them, and a failing plugin page never breaks it.</summary>
public sealed class SettingsDialogTests
{
    private static AppSettingsStore NewStore() =>
        new(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));

    private sealed class PagesPlugin(params ISettingsPage[] pages) : IDcadPlugin
    {
        public string Id => "test.settings";

        public void Register(IPluginRegistry registry)
        {
            foreach (var page in pages)
            {
                registry.SettingsPages.Add(page);
            }
        }
    }

    private sealed class TestPage(string id, bool canReset = false, Func<object>? create = null, Action? reset = null) : ISettingsPage
    {
        public int Created { get; private set; }

        public int Resets { get; private set; }

        public string Id => id;

        public string Title => id;

        public bool CanReset => canReset;

        public object CreateContent(IUiHost host)
        {
            Created++;
            return create?.Invoke() ?? new TextBlock { Text = id };
        }

        public void Reset(IUiHost host)
        {
            Resets++;
            reset?.Invoke();
        }
    }

    private sealed class DisposableContent : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    [AvaloniaFact]
    public void ThePagesAreListed_AndAPageIsCreatedOnlyWhenShown()
    {
        var plugin = new TestPage("Plugin");
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(plugin)]);

        using var dialog = shell.CreateSettingsDialog();

        // The shell's pages first (General, Appearance), then the modules' (Schematic ST-03 to ST-07, Libraries), then the plugin's;
        // CR-25: the project's pages (Drawing defaults, Units) after the application's.
        Assert.Equal(["General", "Appearance"], dialog.Pages.Take(2).Select(p => p.Title));
        Assert.Equal(["Libraries", "Plugin"], dialog.Pages.Where(p => p.Scope == Dcad.Sdk.Ui.SettingsScope.Application).TakeLast(2).Select(p => p.Title));
        Assert.Same(dialog.Pages[0], dialog.SelectedPage);
        Assert.NotNull(dialog.Pages[0].Content);
        Assert.Equal(0, plugin.Created);

        var pluginPage = dialog.Pages.Single(p => p.Title == "Plugin");
        dialog.SelectedPage = pluginPage;
        dialog.SelectedPage = dialog.Pages[0];
        dialog.SelectedPage = pluginPage;

        Assert.Equal(1, plugin.Created); // shown twice, created once
    }

    [AvaloniaFact]
    public void TheDialog_OpensOnThePageAskedFor_ElseOnTheFirst()
    {
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(new TestPage("Plugin"))]);

        using (var onSources = shell.CreateSettingsDialog("library.sources"))
        {
            Assert.Equal("Libraries", onSources.SelectedPage?.Title);
        }

        using var unknown = shell.CreateSettingsDialog("no.such.page");
        Assert.Equal("General", unknown.SelectedPage?.Title);
    }

    [AvaloniaFact]
    public void ResetThisPage_PutsTheGeneralSettingsBackToTheirDefaults_AndShowsThem()
    {
        var store = NewStore();
        store.Save(store.Load() with { AutosaveMinutes = 17, UndoLimit = 42, Language = "vi" });
        var shell = new MainWindowViewModel(store);
        using var dialog = shell.CreateSettingsDialog();
        var before = dialog.SelectedPage!.Content;

        Assert.True(dialog.ResetPageCommand.CanExecute(null));
        dialog.ResetPageCommand.Execute(null);

        var saved = store.Load();
        Assert.Equal(new AppSettings().AutosaveMinutes, saved.AutosaveMinutes);
        Assert.Equal(new AppSettings().UndoLimit, saved.UndoLimit);
        Assert.Equal("vi", saved.Language); // only this page's settings
        var shown = Assert.IsType<GeneralSettingsViewModel>(Assert.IsAssignableFrom<Control>(dialog.SelectedPage!.Content).DataContext);
        Assert.NotSame(before, dialog.SelectedPage.Content);
        Assert.Equal(new AppSettings().AutosaveMinutes, shown.AutosaveMinutes);
    }

    [AvaloniaFact]
    public void ResetThisPage_IsDisabled_ForAPageThatCannotReset()
    {
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(new TestPage("Plain"))]);
        using var dialog = shell.CreateSettingsDialog();

        dialog.SelectedPage = dialog.Pages.Single(p => p.Title == "Plain");

        Assert.False(dialog.ResetPageCommand.CanExecute(null));
        Assert.True(dialog.ResetAllCommand.CanExecute(null)); // General can
    }

    [AvaloniaFact]
    public void ResetAll_ResetsEveryPage_EvenWhenOneFails()
    {
        var store = NewStore();
        store.Save(store.Load() with { UndoLimit = 42 });
        var broken = new TestPage("Broken", canReset: true, reset: () => throw new InvalidOperationException("reset exploded"));
        var good = new TestPage("Good", canReset: true);
        var shell = new MainWindowViewModel(store, plugins: [new PagesPlugin(broken, good)]);
        using var dialog = shell.CreateSettingsDialog();

        dialog.ResetAllCommand.Execute(null);

        Assert.Equal(1, broken.Resets);
        Assert.Equal(1, good.Resets);
        Assert.Equal(new AppSettings().UndoLimit, store.Load().UndoLimit);
        Assert.Contains(shell.CommandLine.History, line => line.Contains("reset exploded", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void APageWhoseContentFails_ShowsTheErrorInsteadOfBreakingTheDialog()
    {
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(new TestPage("Broken", create: () => throw new InvalidOperationException("page exploded")))]);
        using var dialog = shell.CreateSettingsDialog();

        dialog.SelectedPage = dialog.Pages.Single(p => p.Title == "Broken");

        var placeholder = Assert.IsType<PlaceholderViewModel>(dialog.SelectedPage!.Content);
        Assert.Contains("page exploded", placeholder.Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ContentIsDisposed_WhenReplacedByAReset_AndWhenTheDialogCloses()
    {
        var made = new List<DisposableContent>();
        var page = new TestPage("Disposable", canReset: true, create: () =>
        {
            var content = new DisposableContent();
            made.Add(content);
            return content;
        });
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(page)]);
        var dialog = shell.CreateSettingsDialog();
        dialog.SelectedPage = dialog.Pages.Single(p => p.Title == "Disposable");

        dialog.ResetPageCommand.Execute(null);
        Assert.Equal(2, made.Count);
        Assert.True(made[0].Disposed);
        Assert.False(made[1].Disposed);

        dialog.Dispose();
        Assert.True(made[1].Disposed);
    }

    [AvaloniaFact]
    public void TheDialog_ListsThePagesOnTheLeft_AndShowsTheSelectedOne()
    {
        var shell = new MainWindowViewModel(NewStore(), plugins: [new PagesPlugin(new TestPage("Plugin"))]);
        using var settings = shell.CreateSettingsDialog();
        var window = new Views.SettingsDialog { DataContext = settings };
        try
        {
            window.Show();
            var list = Assert.Single(window.GetVisualDescendants().OfType<ListBox>());
            Assert.Equal(settings.Pages.Count, list.ItemCount); // General, Appearance, the module pages, Plugin
            Assert.Contains(window.GetVisualDescendants().OfType<Views.GeneralSettingsView>(), _ => true);

            list.SelectedItem = settings.Pages.Single(p => p.Title == "Plugin");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Plugin" && t.FindAncestorOfType<ListBox>() is null);
        }
        finally
        {
            window.Close();
        }
    }
}
