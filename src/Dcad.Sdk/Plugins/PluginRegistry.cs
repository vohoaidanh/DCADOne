// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Canvas;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Library;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Sdk.Plugins;

/// <summary>A plugin's entry point (docs/15-extensibility.md section 1): registers its contributions once at start-up.</summary>
public interface IDcadPlugin
{
    /// <summary>Reverse-DNS id, e.g. "org.example.plc"; namespaces the plugin's extension data.</summary>
    string Id { get; }

    void Register(IPluginRegistry registry);
}

/// <summary>Where a plugin adds its contributions. Built-in features register through the same lists (dogfooding).</summary>
public interface IPluginRegistry
{
    ICollection<ICommandContribution> Commands { get; }

    ICollection<IPanelContribution> Panels { get; }

    ICollection<ISettingsPage> SettingsPages { get; }

    ICollection<IPropertyEditorContribution> PropertyEditors { get; }

    /// <summary>The sections of the Properties column (D-72), asked by order for every selection.</summary>
    ICollection<IPropertySectionContribution> PropertySections { get; }

    ICollection<IToolContribution> Tools { get; }

    ICollection<IDrcRule> DrcRules { get; }

    // Module contracts (docs/ui/representations.md section 5, U2.1).
    ICollection<IWorkspaceContribution> Workspaces { get; }

    ICollection<IRibbonContribution> Ribbons { get; }

    ICollection<IDocumentKind> DocumentKinds { get; }

    ICollection<INavigationTabContribution> NavigationTabs { get; }

    ICollection<IRepresentationProvider> Representations { get; }

    ICollection<IEntityKindContribution> EntityKinds { get; }

    /// <summary>File formats of Export tables beside the built-in CSV (RP-05), e.g. the Excel plugin's xlsx.</summary>
    ICollection<IReportRenderer> ReportRenderers { get; }

    /// <summary>P9: the tabs of a part's detail on the Parts page (dcad's own and a plugin's for its kind of part).</summary>
    ICollection<IPartSectionContribution> PartSections { get; }
}

/// <summary>
/// Stage-1 plugin loading (ADR 0007): the host builds one registry from a fixed list of plugins at start-up. Ids of
/// document kinds, panels, settings pages and property editors must be unique; a clash is a plugin bug and fails loudly
/// (command names and aliases are checked by the host's command registry the same way).
/// </summary>
public sealed class PluginRegistry : IPluginRegistry
{
    public ICollection<ICommandContribution> Commands { get; } = new List<ICommandContribution>();

    public ICollection<IPanelContribution> Panels { get; } = new List<IPanelContribution>();

    public ICollection<ISettingsPage> SettingsPages { get; } = new List<ISettingsPage>();

    public ICollection<IPropertyEditorContribution> PropertyEditors { get; } = new List<IPropertyEditorContribution>();

    public ICollection<IPropertySectionContribution> PropertySections { get; } = new List<IPropertySectionContribution>();

    public ICollection<IToolContribution> Tools { get; } = new List<IToolContribution>();

    public ICollection<IDrcRule> DrcRules { get; } = new List<IDrcRule>();

    public ICollection<IWorkspaceContribution> Workspaces { get; } = new List<IWorkspaceContribution>();

    public ICollection<IRibbonContribution> Ribbons { get; } = new List<IRibbonContribution>();

    public ICollection<IDocumentKind> DocumentKinds { get; } = new List<IDocumentKind>();

    public ICollection<INavigationTabContribution> NavigationTabs { get; } = new List<INavigationTabContribution>();

    public ICollection<IRepresentationProvider> Representations { get; } = new List<IRepresentationProvider>();

    public ICollection<IEntityKindContribution> EntityKinds { get; } = new List<IEntityKindContribution>();

    public ICollection<IReportRenderer> ReportRenderers { get; } = new List<IReportRenderer>();

    public ICollection<IPartSectionContribution> PartSections { get; } = new List<IPartSectionContribution>();

    /// <summary>Registers every plugin, in order, and checks the contribution ids.</summary>
    public static PluginRegistry Build(IEnumerable<IDcadPlugin> plugins)
    {
        ArgumentNullException.ThrowIfNull(plugins);
        var registry = new PluginRegistry();
        var pluginIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var plugin in plugins)
        {
            if (!pluginIds.Add(plugin.Id))
            {
                throw new InvalidOperationException($"Plugin '{plugin.Id}' is registered twice.");
            }

            plugin.Register(registry);
        }

        RequireUnique("panel", registry.Panels.Select(p => p.Id));
        RequireUnique("settings page", registry.SettingsPages.Select(p => p.Id));
        RequireUnique("property editor", registry.PropertyEditors.Select(p => p.Id));
        RequireUnique("property section", registry.PropertySections.Select(p => p.Id));
        RequireUnique("part section", registry.PartSections.Select(p => p.Id));
        RequireUnique("workspace", registry.Workspaces.Select(w => w.Id));
        RequireUnique("document kind", registry.DocumentKinds.Select(d => d.Id));
        RequireUnique("navigation tab", registry.NavigationTabs.Select(n => n.Id));
        RequireUnique("view kind", registry.Representations.Select(r => r.ViewKind));
        RequireUnique("entity kind", registry.EntityKinds.Select(e => e.Kind));
        RequireUnique("report renderer", registry.ReportRenderers.Select(r => r.Id).Append(CsvReportRenderer.RendererId));
        RequireModuleReferences(registry);
        return registry;
    }

    /// <summary>Prefix of every plugin entity kind (REP-15): "ext:&lt;plugin id&gt;/&lt;name&gt;".</summary>
    private const string EntityKindPrefix = "ext:";

    /// <summary>Workspaces, document kinds, navigation tabs and ribbon tabs refer to each other by id; a dangling id
    /// is a plugin bug, reported at start-up like a duplicate id (REP-12).</summary>
    private static void RequireModuleReferences(PluginRegistry registry)
    {
        var workspaces = registry.Workspaces.Select(w => w.Id).ToHashSet(StringComparer.Ordinal);
        var documentKinds = registry.DocumentKinds.ToDictionary(d => d.Id, StringComparer.Ordinal);
        var navigationTabs = registry.NavigationTabs.ToDictionary(n => n.Id, StringComparer.Ordinal);

        foreach (var workspace in registry.Workspaces)
        {
            if (workspace.DocumentKinds.FirstOrDefault(id => !documentKinds.ContainsKey(id)) is { } kind)
            {
                throw new InvalidOperationException($"Workspace '{workspace.Id}' lists the unknown document kind '{kind}'.");
            }

            // The two sides of the ownership must agree, or a kind shows in a workspace that does not own it.
            if (workspace.DocumentKinds.FirstOrDefault(id => documentKinds[id].Workspace != workspace.Id) is { } foreign)
            {
                throw new InvalidOperationException(
                    $"Workspace '{workspace.Id}' lists the document kind '{foreign}' of workspace '{documentKinds[foreign].Workspace}'.");
            }

            if (workspace.NavigationTabs.FirstOrDefault(id => !navigationTabs.ContainsKey(id)) is { } tab)
            {
                throw new InvalidOperationException($"Workspace '{workspace.Id}' lists the unknown navigation tab '{tab}'.");
            }

            if (workspace.NavigationTabs.FirstOrDefault(id =>
                    navigationTabs[id].Workspace != workspace.Id && navigationTabs[id].Workspace != UiScopes.AllWorkspaces) is { } foreignTab)
            {
                throw new InvalidOperationException(
                    $"Workspace '{workspace.Id}' lists the navigation tab '{foreignTab}' of workspace '{navigationTabs[foreignTab].Workspace}'.");
            }
        }

        bool Known(string workspace) =>
            workspaces.Contains(workspace) || workspace == UiScopes.AllWorkspaces;

        if (registry.DocumentKinds.FirstOrDefault(d => !Known(d.Workspace)) is { } document)
        {
            throw new InvalidOperationException($"Document kind '{document.Id}' belongs to the unknown workspace '{document.Workspace}'.");
        }

        // A kind of one workspace is listed by it; a kind of every workspace (a plugin's own document, SH-26) is not.
        if (registry.DocumentKinds.FirstOrDefault(d => d.Workspace != UiScopes.AllWorkspaces
                && !registry.Workspaces.Any(w => w.Id == d.Workspace && w.DocumentKinds.Contains(d.Id)))
            is { } orphan)
        {
            throw new InvalidOperationException($"Document kind '{orphan.Id}' is not listed by its workspace '{orphan.Workspace}'.");
        }

        if (registry.EntityKinds.FirstOrDefault(e => !e.Kind.StartsWith(EntityKindPrefix, StringComparison.Ordinal)) is { } entityKind)
        {
            throw new InvalidOperationException($"Entity kind '{entityKind.Kind}' must be named '{EntityKindPrefix}<plugin id>/<name>'.");
        }

        if (registry.NavigationTabs.FirstOrDefault(n => !Known(n.Workspace)) is { } navigation)
        {
            throw new InvalidOperationException($"Navigation tab '{navigation.Id}' belongs to the unknown workspace '{navigation.Workspace}'.");
        }

        if (registry.Ribbons.SelectMany(r => r.Tabs).FirstOrDefault(t => !Known(t.Workspace)) is { } ribbonTab)
        {
            throw new InvalidOperationException($"Ribbon tab '{ribbonTab.Id}' belongs to the unknown workspace '{ribbonTab.Workspace}'.");
        }
    }

    private static void RequireUnique(string kind, IEnumerable<string> ids)
    {
        var duplicate = ids.GroupBy(id => id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Two plugins register the {kind} '{duplicate.Key}'.");
        }
    }
}
