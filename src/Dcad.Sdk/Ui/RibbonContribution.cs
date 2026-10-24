// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Ui;

// The ribbon as data (docs/ui/representations.md REP-12, shell.md SH-05/SH-06). Names end in "Spec" so they do not
// clash with the App's generated catalogue types.

/// <summary>How a ribbon item is drawn (SH-05).</summary>
public enum RibbonItemKind
{
    Large,
    Small,
    Toggle,
    Combo,
}

/// <summary>One ribbon button: the command it runs, its icon, size, label key, KeyTip and an optional visibility rule
/// (a host-defined condition name, e.g. "project-open"; null = always visible).</summary>
public sealed record RibbonItemSpec(
    string Id,
    string CommandName,
    string Icon,
    RibbonItemKind Kind,
    string LabelKey,
    string? KeyTip = null,
    string? VisibleWhen = null);

/// <summary>A ribbon group: id, label key, order inside its tab and items in display order.</summary>
public sealed record RibbonGroupSpec(string Id, string LabelKey, int Order, IReadOnlyList<RibbonItemSpec> Items);

/// <summary>A ribbon tab: id, label key, order, the workspace that shows it (or <see cref="UiScopes.AllWorkspaces"/>)
/// and its groups. A contextual tab (SH-06) lists the entity kinds ("wire", "symbol"…) whose selection shows it.</summary>
public sealed record RibbonTabSpec(
    string Id,
    string LabelKey,
    int Order,
    string Workspace,
    IReadOnlyList<RibbonGroupSpec> Groups,
    IReadOnlyList<string>? ContextKinds = null);

/// <summary>A group added to a tab another contribution owns (e.g. a plugin's group on the Home tab).</summary>
public sealed record RibbonGroupAddition(string TabId, RibbonGroupSpec Group);

/// <summary>A module's or plugin's part of the ribbon (REP-12).</summary>
public interface IRibbonContribution
{
    IReadOnlyList<RibbonTabSpec> Tabs { get; }

    IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; }
}

/// <summary>The start-up checks of REP-12, run by the host once its commands and resources are known.</summary>
public static class RibbonValidation
{
    /// <summary>
    /// Every error in <paramref name="ribbons"/>: duplicate tab, group or item ids; a group added to a tab nobody
    /// declares; an item whose command is not registered; a label key missing in a language. Empty = valid.
    /// </summary>
    /// <param name="isCommand">Whether a command name (or alias) is registered.</param>
    /// <param name="hasLabel">Whether a label key exists in every UI language (en and vi).</param>
    public static IReadOnlyList<string> Validate(
        IEnumerable<IRibbonContribution> ribbons,
        Func<string, bool> isCommand,
        Func<string, bool> hasLabel)
    {
        ArgumentNullException.ThrowIfNull(ribbons);
        ArgumentNullException.ThrowIfNull(isCommand);
        ArgumentNullException.ThrowIfNull(hasLabel);

        var errors = new List<string>();
        var list = ribbons.ToList();
        var tabs = list.SelectMany(r => r.Tabs).ToList();
        var groups = tabs.SelectMany(t => t.Groups).Concat(list.SelectMany(r => r.GroupAdditions).Select(a => a.Group)).ToList();
        var items = groups.SelectMany(g => g.Items).ToList();

        Duplicates("tab", tabs.Select(t => t.Id), errors);
        Duplicates("group", groups.Select(g => g.Id), errors);
        Duplicates("item", items.Select(i => i.Id), errors);

        var tabIds = tabs.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        errors.AddRange(list.SelectMany(r => r.GroupAdditions)
            .Where(a => !tabIds.Contains(a.TabId))
            .Select(a => $"Ribbon group '{a.Group.Id}' is added to the unknown tab '{a.TabId}'."));

        errors.AddRange(items.Where(i => !isCommand(i.CommandName))
            .Select(i => $"Ribbon item '{i.Id}' runs the unregistered command '{i.CommandName}'."));

        var labelKeys = tabs.Select(t => t.LabelKey).Concat(groups.Select(g => g.LabelKey)).Concat(items.Select(i => i.LabelKey));
        errors.AddRange(labelKeys.Distinct(StringComparer.Ordinal).Where(k => !hasLabel(k))
            .Select(k => $"Ribbon label '{k}' is missing in a UI language."));
        return errors;
    }

    private static void Duplicates(string kind, IEnumerable<string> ids, List<string> errors) =>
        errors.AddRange(ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => $"Two ribbon {kind}s have the id '{g.Key}'."));
}
