// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Wires;
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>
/// M5-T13 done-when: "a sample test plugin adds a view + panel + command without App changes" - the plugin below
/// lives only in this test project and reaches the app through the public SDK (<see cref="IDcadPlugin"/>) alone.
/// </summary>
public sealed class SamplePluginTests
{
    private sealed class HelloPlugin : IDcadPlugin
    {
        public string Id => "test.hello";

        public void Register(IPluginRegistry registry)
        {
            registry.Commands.Add(new HelloCommand());
            registry.Views.Add(new HelloView());
            registry.Panels.Add(new HelloPanel());
            registry.SettingsPages.Add(new HelloSettings());
            registry.PropertyEditors.Add(new HelloEditor());
        }
    }

    private sealed class HelloCommand : ICommandContribution
    {
        public string Name => "HELLO";

        public IReadOnlyList<string> Aliases => ["HI"];

        public string? Prompt => "Name:";

        public string? MenuHeader => "Say hello";

        public string? Execute(IUiHost host, string arguments) =>
            $"Hello, {arguments} - {host.Store?.Current.Devices.Count ?? 0} device(s)";
    }

    private sealed class HelloView : IViewContribution
    {
        public string Id => "test.hello-view";

        public string Title => "Hello view";

        public bool IsPerItem => false;

        public bool OpenOnStart => false;

        public object CreateContent(IUiHost host, string? key) => new TextBlock { Text = "Hello view content" };
    }

    private sealed class HelloPanel : IPanelContribution
    {
        public string Id => "test.hello-panel";

        public string Title => "Hello panel";

        public PanelPlacement Placement => PanelPlacement.Right;

        public object CreateContent(IUiHost host) => new TextBlock { Text = "Hello panel content" };
    }

    private sealed class HelloSettings : ISettingsPage
    {
        public string Id => "test.hello-settings";

        public string Title => "Hello";

        public object CreateContent(IUiHost host) => new TextBlock { Text = "Hello settings" };
    }

    /// <summary>Shown for a single selected device: its tag, read through the host.</summary>
    private sealed class HelloEditor : IPropertyEditorContribution
    {
        public string Id => "test.hello-editor";

        public string Title => "Hello editor";

        public bool AppliesTo(IUiSelection selection) => selection.Devices.Count == 1;

        public object CreateContent(IUiHost host) =>
            new TextBlock { Text = host.Store!.Current.Devices[host.Selection.Devices.Single()].Tag };
    }

    [AvaloniaFact]
    public void APluginPanelThatFailsToBuild_ShowsTheErrorInItsTab_AndTheShellKeepsWorking()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var shell = new MainWindowViewModel(settings, plugins: [new PanelPlugin(new BrokenPanel())]);
        var tab = Assert.Single(shell.NavTabs, t => t.Id.EndsWith("test.broken-panel", StringComparison.Ordinal));

        var placeholder = Assert.IsType<PlaceholderViewModel>(tab.Content);

        Assert.Contains("panel exploded", placeholder.Text, StringComparison.Ordinal);
        Assert.Contains(shell.CommandLine.History, h => h.Contains("panel exploded", StringComparison.Ordinal));
    }

    private sealed class BrokenPanel : IPanelContribution
    {
        public string Id => "test.broken-panel";

        public string Title => "Broken";

        public PanelPlacement Placement => PanelPlacement.Left;

        public object CreateContent(IUiHost host) => throw new InvalidOperationException("panel exploded");
    }

    private sealed class PanelPlugin(IPanelContribution panel) : IDcadPlugin
    {
        public string Id => "test.panel";

        public void Register(IPluginRegistry registry) => registry.Panels.Add(panel);
    }

    private sealed class CountingPanel : IPanelContribution
    {
        public int Created { get; private set; }

        public string Id => "test.counting-panel";

        public string Title => "Counting";

        public PanelPlacement Placement => PanelPlacement.Left;

        public object CreateContent(IUiHost host)
        {
            Created++;
            return new TextBlock { Text = "Counted" };
        }
    }

    private sealed class ClashingPlugin : IDcadPlugin
    {
        public string Id => "test.clash";

        public void Register(IPluginRegistry registry) => registry.Commands.Add(new Clash());

        private sealed class Clash : ICommandContribution
        {
            public string Name => "WIRE";

            public IReadOnlyList<string> Aliases => [];

            public string? Prompt => null;

            public string? MenuHeader => null;

            public string? Execute(IUiHost host, string arguments) => null;
        }
    }

    private static (MainWindowViewModel Shell, DeviceId E1) NewShell()
    {
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new HelloPlugin()]);
        var e1 = DeviceId.New();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", PartId = TestParts.Lamp.Id })).Succeeded);
        shell.Session.Store = store;
        return (shell, e1);
    }

    private static IEnumerable<IDockable> AllDockables(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(AllDockables))
            {
                yield return child;
            }
        }
    }

    private static object Content(IDockable dockable)
    {
        var content = dockable switch
        {
            Dock.Model.Avalonia.Controls.Document document => document.Content,
            Dock.Model.Avalonia.Controls.Tool tool => tool.Content,
            _ => null,
        };
        return Assert.IsType<Func<IServiceProvider, object>>(content)(null!);
    }

    [AvaloniaFact]
    public void ThePluginsCommand_RunsFromTheCommandLineWithArguments_ThroughItsPrompt_AndFromTheToolsMenu()
    {
        var (shell, _) = NewShell();

        shell.CommandLine.Invoke("HELLO world");
        Assert.Equal("Hello, world - 1 device(s)", shell.CommandLine.History[^1]);

        shell.CommandLine.Invoke("HI");
        Assert.Equal("Name:", shell.CommandLine.ActivePrompt);
        shell.CommandLine.InputText = "Ann";
        shell.CommandLine.SubmitCommand.Execute(null);
        Assert.Equal("Hello, Ann - 1 device(s)", shell.CommandLine.History[^1]);

        Assert.Contains(new ContributionMenuItem("Say hello", "HELLO"), shell.ToolsMenuItems);
        shell.RunContributedCommandCommand.Execute("HELLO");
        Assert.Equal("Name:", shell.CommandLine.ActivePrompt);
    }

    [AvaloniaFact]
    public void ThePluginsView_IsOfferedInTheViewMenu_AndOpensAsADocumentTab()
    {
        var (shell, _) = NewShell();
        Assert.Contains(new ContributionMenuItem("Hello view", "test.hello-view"), shell.ViewMenuItems);

        shell.OpenViewFromMenuCommand.Execute("test.hello-view");
        shell.OpenView("test.hello-view"); // again: activates the same tab

        var tab = Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:test.hello-view");
        Assert.Equal("Hello view", tab.Title);
        Assert.Equal("Hello view content", Assert.IsType<TextBlock>(Content(tab)).Text);
    }

    [AvaloniaFact]
    public void ThePluginsView_OpensFromTheCommandPalette()
    {
        // docs/ui SH-15: with the File menu gone, a contributed view is opened from the palette.
        var (shell, _) = NewShell();
        shell.Palette.OpenCommand.Execute(null);
        shell.Palette.Query = "hello view";

        var entry = Assert.Single(shell.Palette.Results);
        shell.Palette.RunEntryCommand.Execute(entry);

        Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:test.hello-view");
    }

    [AvaloniaFact]
    public void ThePluginsPanel_BecomesALeftColumnTab()
    {
        // docs/ui SH-26: a Left / Right panel is a navigation tab of the left column; Bottom is an Output tab.
        var (shell, _) = NewShell();

        var panel = Assert.Single(shell.NavTabs, t => t.Id == "Panel:test.hello-panel");
        Assert.Equal("Hello panel", panel.Label);
        Assert.Equal("Hello panel content", Assert.IsType<TextBlock>(panel.Content).Text);
    }

    [AvaloniaFact]
    public void ThePluginsSettingsPageAndPropertyEditor_AppearWhereTheyBelong()
    {
        var (shell, e1) = NewShell();

        Assert.Equal(["General", "Hello"], shell.CreateSettingsPages().Select(p => p.Title));

        Assert.Empty(shell.Properties.Editors);
        shell.ProjectTree.SelectedDevice = shell.ProjectTree.Devices.Single(d => d.Id == e1);
        var editor = Assert.Single(shell.Properties.Editors);
        Assert.Equal("Hello editor", editor.Title);
        Assert.Equal("E1", Assert.IsType<TextBlock>(editor.Content).Text);
    }

    [AvaloniaFact]
    public void TheBuiltInViews_AndBasicDrc_RegisterThroughTheSameInterfaces()
    {
        var (shell, _) = NewShell();

        Assert.Equal(
            ["dcad.sheet", "test.hello-view"],
            shell.Plugins.Views.Select(v => v.Id));
        Assert.Equal(BasicDrcRules.All.Count, shell.Plugins.DrcRules.Count);
        Assert.IsType<DeviceGridView>(Content(Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + DevicesDocumentKind.KindId))); // open on start
        Assert.Equal([DevicesDocumentKind.KindId, WiresDocumentKind.KindId], shell.Plugins.DocumentKinds.Select(k => k.Id)); // moved to the Schematic module (U2.5)
        shell.OpenView(WiresDocumentKind.KindId);
        Assert.IsType<WireListView>(Content(Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + WiresDocumentKind.KindId)));
    }

    [AvaloniaFact]
    public void APluginPanel_IsCreatedTheFirstTimeItsTabIsShown_NotAtStartUp()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var panel = new CountingPanel();

        var shell = new MainWindowViewModel(settings, plugins: [new PanelPlugin(panel)]);
        var tab = Assert.Single(shell.NavTabs, t => t.Id.EndsWith(panel.Id, StringComparison.Ordinal));

        Assert.Equal(0, panel.Created);
        Assert.Same(tab.Content, tab.Content);
        Assert.Equal(1, panel.Created);
    }

    [AvaloniaFact]
    public void APluginCommandClashingWithABuiltInOne_FailsLoudly()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));

        Assert.Throws<InvalidOperationException>(() => new MainWindowViewModel(settings, plugins: [new ClashingPlugin()]));
        Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new HelloPlugin(), new HelloPlugin()]));
    }

    [AvaloniaFact]
    public void InTheWindow_ThePluginsViewRenders()
    {
        var (shell, _) = NewShell();
        var window = new MainWindow { DataContext = shell };
        try
        {
            window.Show();
            shell.OpenView("test.hello-view");
            Dispatcher.UIThread.RunJobs();

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Hello view content");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void APluginView_IsCreatedOncePerTab_AndDisposedWhenTheTabCloses()
    {
        var view = new CountingView();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new ViewPlugin(view)]);
        var window = new MainWindow { DataContext = shell };
        try
        {
            window.Show();
            shell.OpenView(view.Id);
            Dispatcher.UIThread.RunJobs();
            shell.OpenView(DevicesDocumentKind.KindId); // another tab, then back
            Dispatcher.UIThread.RunJobs();
            shell.OpenView(view.Id);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, view.Created);

            var tab = Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + view.Id);
            Assert.Same(Content(tab), Content(tab)); // asked again (Dock rebuilding the tab): the same content
            Assert.Equal(1, view.Created);
            Assert.True(shell.ControlRecycling.TryGetValue(tab, out _)); // Dock keeps the tab's control while it is open

            ((IDock)tab.Owner!).Factory!.CloseDockable(tab);
            Dispatcher.UIThread.RunJobs();

            Assert.True(view.LastContent!.IsDisposed);
            Assert.False(shell.ControlRecycling.TryGetValue(tab, out _)); // and drops it on close
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheShell_TellsADocumentTab_WhenItIsShownOrHidden()
    {
        var (shell, _) = NewShell();
        var window = new MainWindow { DataContext = shell };
        try
        {
            window.Show();
            shell.OpenView(DevicesDocumentKind.KindId);
            Dispatcher.UIThread.RunJobs();
            var devices = shell.DeviceGrid();
            Assert.True(devices.IsShown);

            shell.OpenView(WiresDocumentKind.KindId);
            Dispatcher.UIThread.RunJobs();
            var wires = (WireListViewModel)((StyledElement)Content(Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + WiresDocumentKind.KindId))).DataContext!;

            Assert.True(wires.IsShown);
            Assert.False(devices.IsShown); // behind the Wires tab

            shell.OpenView(DevicesDocumentKind.KindId);
            Dispatcher.UIThread.RunJobs();

            Assert.True(devices.IsShown);
            Assert.False(wires.IsShown);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class ViewPlugin(IViewContribution view) : IDcadPlugin
    {
        public string Id => "test.view";

        public void Register(IPluginRegistry registry) => registry.Views.Add(view);
    }

    private sealed class CountingView : IViewContribution
    {
        public int Created { get; private set; }

        public DisposableContent? LastContent { get; private set; }

        public string Id => "test.counting-view";

        public string Title => "Counting view";

        public bool IsPerItem => false;

        public bool OpenOnStart => false;

        public object CreateContent(IUiHost host, string? key)
        {
            Created++;
            return LastContent = new DisposableContent();
        }
    }

    /// <summary>A plugin view holding resources (event subscriptions, caches) it releases on Dispose.</summary>
    private sealed class DisposableContent : TextBlock, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
