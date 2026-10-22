// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Canvas;
using Dcad.Sdk.Drc;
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

    ICollection<IViewContribution> Views { get; }

    ICollection<IPanelContribution> Panels { get; }

    ICollection<ISettingsPage> SettingsPages { get; }

    ICollection<IPropertyEditorContribution> PropertyEditors { get; }

    ICollection<IToolContribution> Tools { get; }

    ICollection<IDrcRule> DrcRules { get; }
}

/// <summary>
/// Stage-1 plugin loading (ADR 0007): the host builds one registry from a fixed list of plugins at start-up. Ids of
/// views, panels, settings pages and property editors must be unique; a clash is a plugin bug and fails loudly
/// (command names and aliases are checked by the host's command registry the same way).
/// </summary>
public sealed class PluginRegistry : IPluginRegistry
{
    public ICollection<ICommandContribution> Commands { get; } = new List<ICommandContribution>();

    public ICollection<IViewContribution> Views { get; } = new List<IViewContribution>();

    public ICollection<IPanelContribution> Panels { get; } = new List<IPanelContribution>();

    public ICollection<ISettingsPage> SettingsPages { get; } = new List<ISettingsPage>();

    public ICollection<IPropertyEditorContribution> PropertyEditors { get; } = new List<IPropertyEditorContribution>();

    public ICollection<IToolContribution> Tools { get; } = new List<IToolContribution>();

    public ICollection<IDrcRule> DrcRules { get; } = new List<IDrcRule>();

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

        RequireUnique("view", registry.Views.Select(v => v.Id));
        RequireUnique("panel", registry.Panels.Select(p => p.Id));
        RequireUnique("settings page", registry.SettingsPages.Select(p => p.Id));
        RequireUnique("property editor", registry.PropertyEditors.Select(p => p.Id));
        return registry;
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
