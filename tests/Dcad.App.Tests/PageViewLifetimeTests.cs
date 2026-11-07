// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>A page's editor belongs to the module and outlives a closed tab; its view must not stay subscribed to it.</summary>
public sealed class PageViewLifetimeTests
{
    private static int Listeners(object source, string eventName) =>
        (source.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(source) as Delegate)?.GetInvocationList().Length ?? 0;

    [AvaloniaFact]
    public void APageView_ListensToItsEditor_OnlyWhileOnScreen()
    {
        var page = SheetId.New();
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Lifetime", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = page, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        shell.Session.Store = store;
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var editor = SchematicPages.For(shell.Host).Open(page)!;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, Listeners(editor, nameof(SheetEditorViewModel.PlacementKeysClaimed)));

        window.Close(); // the tab's view leaves the visual tree; the editor stays with the module
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, Listeners(editor, nameof(SheetEditorViewModel.PlacementKeysClaimed)));
    }
}
