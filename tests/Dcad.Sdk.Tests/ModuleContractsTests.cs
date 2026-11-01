// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering;
using Dcad.Core.Model;
using Dcad.Sdk.Canvas;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.Sdk.Tests;

/// <summary>U2.1: the module contracts (docs/ui/representations.md REP-11…REP-15) register and validate like the M5-T13
/// contributions - duplicate ids and dangling references fail at start-up.</summary>
public sealed class ModuleContractsTests
{
    [Fact]
    public void Build_CollectsEveryModuleContribution()
    {
        var registry = PluginRegistry.Build([new Module(r => AddWorkspace(r, "schematic"))]);

        Assert.Single(registry.Workspaces);
        Assert.Single(registry.DocumentKinds);
        Assert.Single(registry.NavigationTabs);
        Assert.Single(registry.Ribbons);
        Assert.Single(registry.Representations);
        Assert.Single(registry.EntityKinds);
    }

    [Fact]
    public void Build_RejectsTwoWorkspacesWithTheSameId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
        [
            new Module(r => AddWorkspace(r, "schematic")),
            new Module(r => r.Workspaces.Add(new Workspace("schematic", [], [])), "second"),
        ]));

        Assert.Contains("workspace 'schematic'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsTwoProvidersOfOneViewKind()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
        [
            new Module(r => AddWorkspace(r, "schematic")),
            new Module(r => r.Representations.Add(new Representation("schematic")), "second"),
        ]));

        Assert.Contains("view kind 'schematic'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsTwoDocumentKindsWithOneId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
        [
            new Module(r => AddWorkspace(r, "schematic")),
            new Module(r => r.DocumentKinds.Add(new DocumentKind("schematic.page", UiScopes.AllWorkspaces)), "second"),
        ]));

        Assert.Contains("document kind 'schematic.page'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_AcceptsADocumentKindOfEveryWorkspace_ThatNoWorkspaceLists()
    {
        // A plugin's own document (the M5 view contribution, merged into IDocumentKind in U2.5, SH-26).
        var registry = PluginRegistry.Build(
        [
            new Module(r => AddWorkspace(r, "schematic")),
            new Module(r => r.DocumentKinds.Add(new DocumentKind("plugin.diagram", UiScopes.AllWorkspaces)), "second"),
        ]);

        Assert.Contains(registry.DocumentKinds, k => k.Id == "plugin.diagram");
    }

    [Fact]
    public void Build_RejectsAWorkspaceListingADocumentKindOfEveryWorkspace()
    {
        // A kind of every workspace is listed by none, or it would show in that workspace only.
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new Module(r =>
        {
            r.DocumentKinds.Add(new DocumentKind("plugin.diagram", UiScopes.AllWorkspaces));
            r.Workspaces.Add(new Workspace("schematic", ["plugin.diagram"], []));
        })]));

        Assert.Contains("document kind 'plugin.diagram' of workspace '*'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsAWorkspaceListingAnUnknownDocumentKind()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
            [new Module(r => r.Workspaces.Add(new Workspace("harness", ["harness.topology"], [])))]));

        Assert.Contains("unknown document kind 'harness.topology'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsADocumentKindOfAnUnknownWorkspace()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
            [new Module(r => r.DocumentKinds.Add(new DocumentKind("harness.topology", "harness")))]));

        Assert.Contains("unknown workspace 'harness'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsAWorkspaceListingAnotherWorkspacesDocumentKind()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new Module(r =>
        {
            AddWorkspace(r, "schematic");
            r.Workspaces.Add(new Workspace("harness", ["schematic.page"], []));
        })]));

        Assert.Contains("document kind 'schematic.page' of workspace 'schematic'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsADocumentKindItsWorkspaceDoesNotList()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new Module(r =>
        {
            AddWorkspace(r, "schematic");
            r.DocumentKinds.Add(new DocumentKind("schematic.devices", "schematic"));
        })]));

        Assert.Contains("'schematic.devices' is not listed", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsAWorkspaceListingAnotherWorkspacesNavigationTab()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new Module(r =>
        {
            AddWorkspace(r, "schematic");
            r.Workspaces.Add(new Workspace("harness", [], ["schematic.project"]));
        })]));

        Assert.Contains("navigation tab 'schematic.project' of workspace 'schematic'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsANavigationShareOutsideZeroToOne()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
            [new Module(r => r.Workspaces.Add(new Workspace("harness", [], []) { NavigationShare = 1.5 }))]));

        Assert.Contains("navigation share", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RejectsAnEntityKindWithoutTheExtPrefix()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
            [new Module(r => r.EntityKinds.Add(new EntityKind("wire")))]));

        Assert.Contains("Entity kind 'wire'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_AcceptsANavigationTabAndRibbonTabForEveryWorkspace()
    {
        var registry = PluginRegistry.Build([new Module(r =>
        {
            r.NavigationTabs.Add(new NavigationTab("parts", UiScopes.AllWorkspaces));
            r.Ribbons.Add(new Ribbon([Tab("view", UiScopes.AllWorkspaces, Group("view.show", Item("view.drc", "DRC")))], []));
        })]);

        Assert.Single(registry.NavigationTabs);
    }

    [Fact]
    public void Build_RejectsARibbonTabOfAnUnknownWorkspace()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build(
            [new Module(r => r.Ribbons.Add(new Ribbon([Tab("route", "harness")], [])))]));

        Assert.Contains("Ribbon tab 'route'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RibbonValidation_AcceptsAValidRibbon()
    {
        var ribbon = new Ribbon(
            [Tab("home", "schematic", Group("home.modify", Item("home.move", "MOVE"), Item("home.grid", null) with { State = "grid" }))],
            [new RibbonGroupAddition("home", Group("plugin.tools", Item("plugin.hello", "HELLO 1")))]);

        Assert.Empty(Validate(ribbon));
    }

    [Fact]
    public void RibbonValidation_ReportsEveryProblem()
    {
        var core = new Ribbon(
            [Tab("home", "schematic", Group("home.modify", Item("home.move", "MOVE") with { KeyTip = "M" }, Item("home.move", "NOPE") with { KeyTip = "m" }))],
            []);
        var plugin = new Ribbon(
            [Tab("home", "schematic", Group("plugin.aids", Item("plugin.aid", null) with { State = "nope" }))],
            [new RibbonGroupAddition("route", Group("home.modify"))],
            missing: "Label_plugin.aid");

        var errors = Validate(core, plugin);

        Assert.Contains(errors, e => e.Contains("ribbon tabs have the id 'home'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("ribbon groups have the id 'home.modify'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("ribbon items have the id 'home.move'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown tab 'route'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("command 'NOPE'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown state 'nope'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("KeyTip 'M'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("label 'Label_plugin.aid' is missing in 'vi'", StringComparison.Ordinal));
    }

    [Fact]
    public void RibbonValidation_ReportsAKeyTipThatIsNotOneLetterOrDigit_AndAThrowingLabelLookup()
    {
        var ribbon = new ThrowingLabels(
            [Tab("home", "schematic", Group("home.modify", Item("home.move", "MOVE") with { KeyTip = "MV" }, Item("home.copy", "MOVE") with { KeyTip = "C" }))]);

        var errors = Validate(ribbon);

        Assert.Contains(errors, e => e.Contains("KeyTip 'MV'", StringComparison.Ordinal));
        Assert.DoesNotContain(errors, e => e.Contains("KeyTip 'C'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("label 'Label_home.move' is missing", StringComparison.Ordinal));
    }

    [Fact]
    public void RibbonValidation_ChecksACommandInItsTabsWorkspace()
    {
        // HARNESS is a harness command: fine on a harness tab, not on a schematic one nor on a tab every workspace shows.
        var ribbon = new Ribbon(
            [
                Tab("route", "harness", Group("route.go", Item("route.go", "HARNESS"))),
                Tab("home", "schematic", Group("home.go", Item("home.go", "HARNESS"))),
                Tab("help", UiScopes.AllWorkspaces, Group("help.go", Item("help.go", "HARNESS"))),
            ],
            []);

        var errors = RibbonValidation.Validate(
            [ribbon],
            (command, workspace) => command != "HARNESS" || workspace == "harness",
            _ => true,
            [CultureInfo.InvariantCulture]);

        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, e => e.Contains("'home.go'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("'help.go'", StringComparison.Ordinal));
    }

    [Fact]
    public void RibbonTab_MapItems_ChangesEveryItemAndKeepsTheRest()
    {
        var tab = Tab("home", "schematic", Group("home.modify", Item("home.move", null), Item("home.rotate", null))) with { CaptionKey = "Caption" };

        var bound = tab.MapItems(i => i with { CommandName = i.Id.ToUpperInvariant() });

        Assert.Equal(["HOME.MOVE", "HOME.ROTATE"], bound.Groups[0].Items.Select(i => i.CommandName));
        Assert.Equal("Caption", bound.CaptionKey);
        Assert.Null(tab.Groups[0].Items[0].CommandName);
    }

    // Commands MOVE and HELLO, the state "grid", labels in en and vi.
    private static IReadOnlyList<string> Validate(params IRibbonContribution[] ribbons) =>
        RibbonValidation.Validate(ribbons, (command, _) => command is "MOVE" or "HELLO", state => state == "grid", [CultureInfo.InvariantCulture, new CultureInfo("vi")]);

    [Fact]
    public void CommandContribution_IsGlobalUnlessItNamesAScope()
    {
        ICommandContribution command = new GlobalCommand();

        Assert.Null(command.Scope);
    }

    private static void AddWorkspace(IPluginRegistry registry, string id)
    {
        registry.DocumentKinds.Add(new DocumentKind($"{id}.page", id));
        registry.NavigationTabs.Add(new NavigationTab($"{id}.project", id));
        registry.Workspaces.Add(new Workspace(id, [$"{id}.page"], [$"{id}.project"]));
        registry.Ribbons.Add(new Ribbon([Tab($"{id}.home", id)], []));
        registry.Representations.Add(new Representation(id));
        registry.EntityKinds.Add(new EntityKind($"ext:{id}/rail"));
    }

    private static RibbonTabSpec Tab(string id, string workspace, params RibbonGroupSpec[] groups) =>
        new(id, $"Label_{id}", 0, workspace, groups);

    private static RibbonGroupSpec Group(string id, params RibbonItemSpec[] items) => new(id, $"Label_{id}", 0, items);

    private static RibbonItemSpec Item(string id, string? command) => new(id, command, "open_with", RibbonItemKind.Large, $"Label_{id}");

    private sealed class Module(Action<IPluginRegistry> register, string id = "test") : IDcadPlugin
    {
        public string Id => id;

        public void Register(IPluginRegistry registry) => register(registry);
    }

    private sealed record Workspace(string Id, IReadOnlyList<string> DocumentKinds, IReadOnlyList<string> NavigationTabs) : IWorkspaceContribution
    {
        public string Title => Id;

        public string Icon => "schema";

        public int Order => 0;

        public double NavigationShare { get; init; } = 0.6;
    }

    private sealed record DocumentKind(string Id, string Workspace) : IDocumentKind
    {
        public string Title => Id;

        public string Icon => "description";

        public bool IsPerItem => true;

        public IReadOnlyList<string> ToolStrip => ["SELECT", "WIRE"];

        public IReadOnlyList<string> StatusFields => ["coordinates", "grid"];

        public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) =>
            [.. document.Sheets.Values.Select(s => new DocumentEntry(s.Id.ToString(), s.Title))];

        public object CreateContent(IUiHost host, string? key) => key ?? string.Empty;
    }

    private sealed record NavigationTab(string Id, string Workspace) : INavigationTabContribution
    {
        public string Title => Id;

        public string Icon => "account_tree";

        public int Order => 0;

        public object CreateContent(IUiHost host) => Id;
    }

    /// <summary>A ribbon with every label in every language, except <paramref name="missing"/> in Vietnamese.</summary>
    private sealed class Ribbon(IReadOnlyList<RibbonTabSpec> tabs, IReadOnlyList<RibbonGroupAddition> groupAdditions, string? missing = null)
        : IRibbonContribution
    {
        public IReadOnlyList<RibbonTabSpec> Tabs => tabs;

        public IReadOnlyList<RibbonGroupAddition> GroupAdditions => groupAdditions;

        public string? Label(string labelKey, CultureInfo culture) =>
            labelKey == missing && culture.Name == "vi" ? null : labelKey;
    }

    /// <summary>A ribbon whose label lookup throws (a plugin's bug).</summary>
    private sealed class ThrowingLabels(IReadOnlyList<RibbonTabSpec> tabs) : IRibbonContribution
    {
        public IReadOnlyList<RibbonTabSpec> Tabs => tabs;

        public IReadOnlyList<RibbonGroupAddition> GroupAdditions => [];

        public string? Label(string labelKey, CultureInfo culture) => throw new InvalidOperationException("broken");
    }

    private sealed record Representation(string ViewKind) : IRepresentationProvider
    {
        public ISymbolGenerator? SymbolGenerator => new DefaultSymbolGenerator();

        public IRenderItemProvider? RenderItems => null;
    }

    private sealed record EntityKind(string Kind) : IEntityKindContribution
    {
        public string Title => Kind;

        public IReadOnlyList<string> ContextCommands => ["DELETE"];

        public IReadOnlyList<string> Find(ProjectDocument document) => [];

        public string DisplayName(ProjectDocument document, string id) => id;

        public bool Exists(ProjectDocument document, string id) => false;

        public object? CreateProperties(IUiHost host, IReadOnlyList<string> ids) => null;
    }

    private sealed class GlobalCommand : ICommandContribution
    {
        public string Name => "HELLO";

        public IReadOnlyList<string> Aliases => [];

        public string? Prompt => null;

        public string? MenuHeader => null;

        public string? Execute(IUiHost host, string arguments) => null;
    }
}
