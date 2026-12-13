// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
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
            registry.Commands.Add(new GreetCommand());
            registry.Commands.Add(new CrashCommand());
            registry.DocumentKinds.Add(new HelloView());
            registry.Panels.Add(new HelloPanel());
            registry.SettingsPages.Add(new HelloSettings());
            registry.PropertyEditors.Add(new HelloEditor());
            registry.PropertySections.Add(new HelloSection());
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

    /// <summary>A command asking two questions, through its own session.</summary>
    private sealed class GreetCommand : ICommandContribution
    {
        public string Name => "GREET";

        public IReadOnlyList<string> Aliases => [];

        public List<string?> ActiveCommandSeen { get; } = [];

        public IUiHost? LastHost { get; private set; }

        public ICommandSession CreateSession(IUiHost host) => new Session(this, LastHost = host);

        private sealed class Session(GreetCommand command, IUiHost host) : ICommandSession
        {
            private string? _first;

            public string? Start(string arguments)
            {
                command.ActiveCommandSeen.Add(host.ActiveCommand);
                return "First name:";
            }

            public string? HandleInput(string input)
            {
                if (_first is null)
                {
                    _first = input;
                    return "Last name:";
                }

                host.Report($"Hello, {_first} {input}");
                return null;
            }
        }
    }

    /// <summary>A buggy plugin command: throws when started with "start", else at its prompt's answer.</summary>
    private sealed class CrashCommand : ICommandContribution
    {
        public string Name => "CRASH";

        public IReadOnlyList<string> Aliases => [];

        public string? Prompt => "Anything:";

        public string? Execute(IUiHost host, string arguments) => throw new InvalidOperationException("plugin bug");

        public ICommandSession CreateSession(IUiHost host) =>
            new ThrowingAtStart(new PromptedCommandSession(this, host));

        private sealed class ThrowingAtStart(ICommandSession inner) : ICommandSession
        {
            public string? Start(string arguments) =>
                arguments == "start" ? throw new InvalidOperationException("broken start") : inner.Start(arguments);

            public string? HandleInput(string input) => inner.HandleInput(input);
        }
    }

    private sealed class HelloView : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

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

    /// <summary>
    /// D-72: a plugin's own Properties section for a single device - a note kept in the device's extension data. One
    /// edit is two commands (the note and the description), so it proves the shell runs them as one undo step.
    /// </summary>
    private sealed class HelloSection : IPropertySectionContribution
    {
        public const string NoteKey = "test.hello.note";

        public int Applied { get; private set; }

        public string Id => "test.hello-section";

        public int Order => 900;

        public PropertyContent? Create(PropertyContext context)
        {
            var devices = context.Selection.Where(e => e.Kind == EntityKind.Device).Select(e => new DeviceId(e.Id)).ToList();
            if (devices.Count != 1)
            {
                return null;
            }

            var id = devices[0];
            return new PropertyContent
            {
                Sections =
                [
                    new PropertySection("Hello", [
                        new PropertyField(
                            "Note",
                            d => d.Devices.TryGetValue(id, out var device) ? [device.Description] : [],
                            (d, v) => PropertyEdit.Of([
                                new UpdateDevice(d.Devices[id] with { Description = v }),
                                new Dcad.Core.Commands.Extensions.SetExtensionData(EntityRef.Of(id), NoteKey, $"\"{v}\""),
                            ]) with { Applied = () => Applied++ }),
                    ]),
                ],
            };
        }
    }

    private sealed class BrokenSection : IPropertySectionContribution
    {
        public string Id => "test.broken-section";

        public int Order => 0;

        public PropertyContent? Create(PropertyContext context) => throw new InvalidOperationException("section bug");
    }

    private sealed class SectionPlugin(IPropertySectionContribution section) : IDcadPlugin
    {
        public string Id => "test.section";

        public void Register(IPluginRegistry registry) => registry.PropertySections.Add(section);
    }

    [AvaloniaFact]
    public void APluginsPropertySection_ComesAfterTheModulesSections_AndOneEditIsOneUndoStep()
    {
        var (shell, e1) = NewShell();
        var store = shell.Session.Store!;
        var section = (HelloSection)shell.Plugins.PropertySections.Single(s => s.Id == "test.hello-section");

        new DesignTabViewModel(shell.Host).SelectDevice(e1);

        Assert.Equal("Hello", shell.Properties.Sections[^1].Title);
        Assert.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, shell.Properties.Sections[0].Title, StringComparison.Ordinal);
        var note = Assert.Single(shell.Properties.Sections[^1].Fields);
        var before = store.Current;

        note.Value = "checked";

        Assert.Equal("checked", store.Current.Devices[e1].Description);
        Assert.Equal(1, section.Applied);
        Assert.True(store.Undo());
        Assert.Equal(before, store.Current);
        Assert.Equal(string.Empty, note.Value);
    }

    [AvaloniaFact]
    public void APropertySectionThatThrows_IsSaid_AndTheOtherSectionsStillShow()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var shell = new MainWindowViewModel(settings, plugins: [new SectionPlugin(new BrokenSection())]);
        var e1 = DeviceId.New();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        shell.Session.Store = store;

        new DesignTabViewModel(shell.Host).SelectDevice(e1);

        Assert.Contains("section bug", shell.Properties.Error, StringComparison.Ordinal);
        Assert.Contains(shell.Properties.Sections, s => s.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, StringComparison.Ordinal));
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

    [AvaloniaFact]
    public void APluginNavigationTabForEveryWorkspace_FollowsTheWorkspacesOwnTabs_AndItsFailureStaysInIt()
    {
        var settings = new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));
        var shell = new MainWindowViewModel(settings, plugins: [new NavigationPlugin()]);

        // A plugin cannot add to the Schematic workspace's own list; its Schematic-only tab still shows, by Order.
        Assert.Equal(["schematic.project", "schematic.design", "test.nav", "test.nav.schematic"], shell.NavTabs.Take(4).Select(t => t.Id));
        var placeholder = Assert.IsType<PlaceholderViewModel>(shell.NavTabs[2].Content);
        Assert.Contains("tab exploded", placeholder.Text, StringComparison.Ordinal);
        Assert.Equal("Schematic only", Assert.IsType<TextBlock>(shell.NavTabs[3].Content).Text);
    }

    [AvaloniaFact]
    public void TheNavigators_OpenAPage_AndArmPlaceDevice_ThroughTheSchematicPages()
    {
        var (shell, e1) = NewShell();
        var sheet = SheetId.New();
        Assert.True(shell.Session.Store!.Execute(
            new AddSheet(new Sheet { Id = sheet, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var tab = shell.ProjectTab;

        tab.OpenSheetCommand.Execute(tab.Sheets.Single());
        var devices = new DesignTabViewModel(shell.Host);
        devices.PlaceDeviceCommand.Execute(devices.Groups.SelectMany(g => g.Devices).Single(d => d.Id == e1));

        var page = Assert.IsType<SheetEditorViewModel>(shell.ActiveSheet);
        Assert.Equal(sheet, page.SheetId);
        Assert.Equal("PLACEDEVICE", page.ActiveToolName);
    }

    private sealed class NavigationPlugin : IDcadPlugin
    {
        public string Id => "test.nav";

        public void Register(IPluginRegistry registry)
        {
            registry.NavigationTabs.Add(new SchematicOnlyTab());
            registry.NavigationTabs.Add(new BrokenTab());
        }

        private sealed class SchematicOnlyTab : INavigationTabContribution
        {
            public string Id => "test.nav.schematic";

            public string Workspace => Dcad.Modules.Schematic.SchematicModule.WorkspaceId;

            public string Title => "Schematic only";

            public string Icon => "widgets";

            public int Order => 1;

            public object CreateContent(IUiHost host) => new TextBlock { Text = "Schematic only" };
        }

        private sealed class BrokenTab : INavigationTabContribution
        {
            public string Id => "test.nav";

            public string Workspace => UiScopes.AllWorkspaces;

            public string Title => "Nav";

            public string Icon => "widgets";

            public int Order => 0;

            public object CreateContent(IUiHost host) => throw new InvalidOperationException("tab exploded");
        }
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
        Assert.True(store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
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
    public void APluginCommand_CanAskSeveralQuestions_ThroughItsOwnSession()
    {
        var (shell, _) = NewShell();

        shell.CommandLine.Invoke("GREET");
        Assert.Equal("First name:", shell.CommandLine.ActivePrompt);
        shell.CommandLine.InputText = "Ann";
        shell.CommandLine.SubmitCommand.Execute(null);
        Assert.Equal("Last name:", shell.CommandLine.ActivePrompt);
        shell.CommandLine.InputText = "Lee";
        shell.CommandLine.SubmitCommand.Execute(null);

        Assert.Equal("Hello, Ann Lee", shell.CommandLine.History[^1]);
        Assert.Null(shell.CommandLine.ActiveCommandName);
    }

    [AvaloniaFact]
    public void APluginCommandThatThrows_IsReportedAsFailed_AndTheCommandLineKeepsWorking()
    {
        var (shell, _) = NewShell();

        shell.CommandLine.Invoke("CRASH start");
        Assert.Equal(Failed("CRASH", "broken start"), shell.CommandLine.History[^1]);
        Assert.Null(shell.CommandLine.ActiveCommandName);

        shell.CommandLine.Invoke("CRASH");
        shell.CommandLine.InputText = "x";
        shell.CommandLine.SubmitCommand.Execute(null);
        Assert.Equal(Failed("CRASH", "plugin bug"), shell.CommandLine.History[^1]);
        Assert.Null(shell.CommandLine.ActivePrompt);

        shell.CommandLine.Invoke("HELLO again");
        Assert.Equal("Hello, again - 1 device(s)", shell.CommandLine.History[^1]);
    }

    [AvaloniaFact]
    public void TheHost_SaysWhichCommandWaitsForInput_AndAsksOnACommandsBehalf()
    {
        var greet = new GreetCommand();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new CommandPlugin(greet)]);

        shell.CommandLine.Invoke("GREET");
        var host = greet.LastHost!;
        Assert.Equal(["GREET"], greet.ActiveCommandSeen); // already the active command while it starts
        Assert.Equal("GREET", host.ActiveCommand);
        var changes = 0;
        host.ActiveCommandChanged += (_, _) => changes++;
        shell.CommandLine.CancelCommand.Execute(null);
        Assert.Null(host.ActiveCommand);
        Assert.Equal(1, changes);

        string? answered = null;
        host.Ask("WIRE", "[S]plice / [A]llow:", answer =>
        {
            answered = answer;
            return null;
        });
        Assert.Equal("WIRE", host.ActiveCommand);
        Assert.Equal("[S]plice / [A]llow:", shell.CommandLine.ActivePrompt);
        shell.CommandLine.InputText = "A";
        shell.CommandLine.SubmitCommand.Execute(null);

        Assert.Equal("A", answered);
        Assert.Null(host.ActiveCommand);
    }

    [AvaloniaFact]
    public void AQuestionAskedFromInsideACommandsStep_WaitsForItsAnswer()
    {
        string? answered = null;
        var confirm = new ConfirmCommand(answer => answered = answer);
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new CommandPlugin(confirm)]);

        shell.CommandLine.Invoke("CONFIRM now");
        Assert.Equal("Sure? [Y/N]:", shell.CommandLine.ActivePrompt);
        Assert.Equal("CONFIRM", shell.CommandLine.ActiveCommandName);
        shell.CommandLine.InputText = "Y";
        shell.CommandLine.SubmitCommand.Execute(null);

        Assert.Equal("Y", answered);
        Assert.Null(shell.CommandLine.ActiveCommandName);
    }

    private static string Failed(string command, string error) =>
        Strings.CommandFailed.Replace("{0}", command, StringComparison.Ordinal).Replace("{1}", error, StringComparison.Ordinal);

    /// <summary>A one-step command whose Execute asks for confirmation through the host.</summary>
    private sealed class ConfirmCommand(Action<string> confirmed) : ICommandContribution
    {
        public string Name => "CONFIRM";

        public IReadOnlyList<string> Aliases => [];

        public string? Execute(IUiHost host, string arguments)
        {
            host.Ask(Name, "Sure? [Y/N]:", answer =>
            {
                confirmed(answer);
                return null;
            });
            return null;
        }
    }

    private sealed class CommandPlugin(ICommandContribution command) : IDcadPlugin
    {
        public string Id => "test.command";

        public void Register(IPluginRegistry registry) => registry.Commands.Add(command);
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
    public void ABottomPanel_BecomesAnOutputTab_AfterTheBuiltInOnes()
    {
        // docs/ui SH-26: Bottom → an Output tab, not a left-column tab.
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new PanelPlugin(new BottomPanel())]);

        Assert.Equal([OutputViewModel.OutputTabId, OutputViewModel.DrcTabId], shell.Output.Tabs.Take(2).Select(t => t.Id));
        Assert.Equal("Panel:test.bottom-panel", shell.Output.Tabs[^1].Id);
        Assert.DoesNotContain(shell.NavTabs, t => t.Id == "Panel:test.bottom-panel");
        Assert.Equal("Bottom content", Assert.IsType<TextBlock>(shell.Output.Tabs[^1].Content).Text);
    }

    [AvaloniaFact]
    public void APluginsRibbonGroup_AppearsInItsDeclaredTab_AfterTheBuiltInGroups()
    {
        // docs/ui SH-26: plugin ribbon groups appear in their declared tab after the built-in groups.
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new RibbonPlugin()]);

        var home = shell.Ribbon.Tabs.Single(t => t.Id == "home");
        Assert.Equal("Plugin group", home.Groups[^1].Label);
        Assert.True(home.Groups.Count > 1);
        var item = Assert.Single(home.Groups[^1].Items);
        Assert.Equal("Plugin zoom", item.Label);
        Assert.True(item.IsAvailable); // bound to a typed command, like a built-in item
        Assert.DoesNotContain(shell.CommandLine.History, line => line.Contains("Ribbon", StringComparison.Ordinal)); // validation found nothing
    }

    private sealed class BottomPanel : IPanelContribution
    {
        public string Id => "test.bottom-panel";

        public string Title => "Bottom";

        public PanelPlacement Placement => PanelPlacement.Bottom;

        public object CreateContent(IUiHost host) => new TextBlock { Text = "Bottom content" };
    }

    private sealed class RibbonPlugin : IDcadPlugin
    {
        public string Id => "test.ribbon";

        public void Register(IPluginRegistry registry) => registry.Ribbons.Add(new Contribution());

        private sealed class Contribution : IRibbonContribution
        {
            public IReadOnlyList<RibbonTabSpec> Tabs => [];

            public IReadOnlyList<RibbonGroupAddition> GroupAdditions =>
                [new("home", new RibbonGroupSpec("test.ribbon.group", "TEST_GROUP", 0, [new RibbonItemSpec("TEST-RIBBON-01", "ZOOM E", "widgets", RibbonItemKind.Small, "TEST_ITEM")]))];

            public string? Label(string labelKey, System.Globalization.CultureInfo culture) => labelKey switch
            {
                "TEST_GROUP" => culture.TwoLetterISOLanguageName == "vi" ? "Nhóm plugin" : "Plugin group",
                "TEST_ITEM" => culture.TwoLetterISOLanguageName == "vi" ? "Thu phóng plugin" : "Plugin zoom",
                _ => null,
            };
        }
    }

    [AvaloniaFact]
    public void ThePluginsRightPanel_BecomesATabOfTheRightColumn()
    {
        // docs/ui SH-26, CR-10: a Left panel is a tab of the left column, a Right one of the right column (beside
        // Properties); Bottom is an Output tab.
        var (shell, _) = NewShell();

        Assert.DoesNotContain(shell.NavTabs, t => t.Id == "Panel:test.hello-panel");
        var panel = Assert.Single(shell.RightTabs, t => t.Id == "Panel:test.hello-panel");
        shell.ShowRightTabCommand.Execute(panel);
        Assert.Same(panel, shell.SelectedRightTab);
        Assert.False(shell.ShowsPropertiesContent);
        Assert.Equal("Hello panel", panel.Label);
        Assert.Equal("Hello panel content", Assert.IsType<TextBlock>(panel.Content).Text);
    }

    [AvaloniaFact]
    public void ThePluginsSettingsPageAndPropertyEditor_AppearWhereTheyBelong()
    {
        var (shell, e1) = NewShell();

        using (var settings = shell.CreateSettingsDialog())
        {
            // the plugin's page after the bundled application pages (CR-25: the project's pages come last)
            Assert.Equal(["Libraries", "Hello"], settings.Pages.Where(p => p.Scope == Dcad.Sdk.Ui.SettingsScope.Application).TakeLast(2).Select(p => p.Title));
        }

        Assert.Empty(shell.Properties.Editors);
        new DesignTabViewModel(shell.Host).SelectDevice(e1);
        var editor = Assert.Single(shell.Properties.Editors);
        Assert.Equal("Hello editor", editor.Title);
        Assert.Equal("E1", Assert.IsType<TextBlock>(editor.Content).Text);
    }

    [AvaloniaFact]
    public void TheBuiltInDocuments_AndBasicDrc_RegisterThroughTheSameInterfaces()
    {
        var (shell, _) = NewShell();

        // One contract for every document tab (SH-26): the plugin's own view is a document kind of every workspace.
        Assert.Equal(["library.manager", "library.plotframes", "library.plotframe", "library.titleblock", "library.parts", "library.productgroups", "library.functiontypes", "library.part", "library.symbol", "test.hello-view"], shell.Plugins.DocumentKinds.Where(k => k.Workspace == UiScopes.AllWorkspaces).Select(k => k.Id));
        Assert.Equal(BasicDrcRules.All.Count, shell.Plugins.DrcRules.Count);
        Assert.IsType<DeviceGridView>(Content(Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + DevicesDocumentKind.KindId))); // open on start
        Assert.Equal(
            [
                Dcad.Modules.Schematic.Pages.PageDocumentKind.KindId, DevicesDocumentKind.KindId, WiresDocumentKind.KindId, Dcad.Modules.Schematic.Bom.BomDocumentKind.KindId,
                Dcad.Modules.Schematic.Electrical.IoListDocumentKind.KindId, Dcad.Modules.Schematic.Electrical.PinoutDocumentKind.KindId,
                Dcad.Modules.Schematic.Electrical.NetworksDocumentKind.KindId,
            ],
            shell.Plugins.DocumentKinds.Where(k => k.Workspace == Dcad.Modules.Schematic.SchematicModule.WorkspaceId).Select(k => k.Id)); // the Schematic module's (U2.5)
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
    public void InTheWindow_ATabWhoseContentFails_OrIsNotAControl_RendersWithoutBreakingTheShell()
    {
        var model = new ViewModelContent { Title = "Model title" };
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new ViewsPlugin(
                new ObjectView("test.broken-view", () => throw new InvalidOperationException("view exploded")),
                new ObjectView("test.model-view", () => model))]);
        var window = new MainWindow { DataContext = shell };
        try
        {
            window.Show();
            shell.OpenView("test.broken-view");
            Dispatcher.UIThread.RunJobs(); // Dock lays the tab out: content that is not a control must not throw here
            shell.OpenView("test.model-view");
            Dispatcher.UIThread.RunJobs();

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("view exploded", StringComparison.Ordinal) == true);
            Assert.True(model.IsShown); // a view model given as content is told it is shown, as a view's data context is
            Assert.Equal("Model title", Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:test.model-view").Title);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class ViewsPlugin(params IDocumentKind[] views) : IDcadPlugin
    {
        public string Id => "test.views";

        public void Register(IPluginRegistry registry)
        {
            foreach (var view in views)
            {
                registry.DocumentKinds.Add(view);
            }
        }
    }

    /// <summary>A view whose content is whatever <paramref name="create"/> gives: a failure, or a plain view model.</summary>
    private sealed class ObjectView(string id, Func<object> create) : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

        public string Id => id;

        public string Title => id;

        public bool IsPerItem => false;

        public bool OpenOnStart => false;

        public object CreateContent(IUiHost host, string? key) => create();
    }

    private sealed class ViewModelContent : IVisibilityAware, IDocumentTitle
    {
        public event EventHandler? TitleChanged;

        public bool IsShown { get; set; }

        public required string Title { get; init; }

        public void Touch() => TitleChanged?.Invoke(this, EventArgs.Empty);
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
    public void AClosedTab_IsNoLongerTracked_EvenIfItsControlIsShownElsewhere()
    {
        var view = new ProbeView();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new ViewPlugin(view)]);
        var window = new MainWindow { DataContext = shell };
        var elsewhere = new Window();
        try
        {
            window.Show();
            shell.OpenView(view.Id);
            Dispatcher.UIThread.RunJobs();
            Assert.True(view.Probe.IsShown);

            var tab = Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + view.Id);
            ((IDock)tab.Owner!).Factory!.CloseDockable(tab);
            Dispatcher.UIThread.RunJobs();
            Assert.False(view.Probe.IsShown);

            // The shell let go of the closed tab: showing its old control again tells its view model nothing.
            var control = view.Content!;
            elsewhere.Content = control;
            elsewhere.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.False(view.Probe.IsShown);
        }
        finally
        {
            elsewhere.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ATabsTitle_FollowsItsContentsDataContext_EvenOneSetLater()
    {
        var view = new LateTitleView();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new ViewPlugin(view)]);
        shell.OpenView(view.Id);
        var tab = Assert.Single(AllDockables(shell.Layout), d => d.Id == "View:" + view.Id);
        var content = (TextBlock)Content(tab);
        Assert.Equal("Late view", tab.Title);

        var title = new TitleSource { Title = "Page 7" };
        content.DataContext = title;
        Assert.Equal("Page 7", tab.Title);

        title.Rename("Page 8");
        Assert.Equal("Page 8", tab.Title);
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

    private sealed class ViewPlugin(IDocumentKind view) : IDcadPlugin
    {
        public string Id => "test.view";

        public void Register(IPluginRegistry registry) => registry.DocumentKinds.Add(view);
    }

    private sealed class CountingView : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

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

    private sealed class TitleSource : IDocumentTitle
    {
        public event EventHandler? TitleChanged;

        public required string Title { get; set; }

        public void Rename(string title)
        {
            Title = title;
            TitleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class LateTitleView : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

        public string Id => "test.late-title";

        public string Title => "Late view";

        public bool IsPerItem => false;

        public bool OpenOnStart => false;

        public object CreateContent(IUiHost host, string? key) => new TextBlock { Text = "Late" };
    }

    private sealed class VisibilityProbe : IVisibilityAware
    {
        public bool IsShown { get; set; } = true;
    }

    private sealed class ProbeView : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

        public VisibilityProbe Probe { get; } = new();

        public TextBlock? Content { get; private set; }

        public string Id => "test.probe-view";

        public string Title => "Probe view";

        public bool IsPerItem => false;

        public bool OpenOnStart => false;

        public object CreateContent(IUiHost host, string? key) => Content = new TextBlock { Text = "Probe", DataContext = Probe };
    }

    /// <summary>A plugin view holding resources (event subscriptions, caches) it releases on Dispose.</summary>
    private sealed class DisposableContent : TextBlock, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
