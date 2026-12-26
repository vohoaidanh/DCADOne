// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Sdk.Ui;

// The ribbon as data (docs/ui/representations.md REP-12, shell.md SH-05/SH-06). Names end in "Spec" so they do not
// clash with the App's own view models.

/// <summary>How a ribbon item is drawn (SH-05).</summary>
public enum RibbonItemKind
{
    Large,
    Small,
    Toggle,
    Combo,
}

/// <summary>
/// One ribbon button: the typed command it runs (with arguments, "ZOOM E"; the same path as typing it), its icon, size
/// and label key, an optional KeyTip (else the host picks a letter of the label) and an optional visibility rule (a
/// host-defined condition name, e.g. "project-open"; null = always visible).
/// </summary>
/// <param name="CommandName">The command line the item runs, or null for an item that runs no command: a
/// <see cref="State"/> toggle, an item the host binds itself, or one that is not available yet.</param>
public sealed record RibbonItemSpec(
    string Id,
    string? CommandName,
    string Icon,
    RibbonItemKind Kind,
    string LabelKey,
    string? KeyTip = null,
    string? VisibleWhen = null)
{
    /// <summary>Shortcut or alias shown after the label in the tooltip ("Ctrl+V", "W").</summary>
    public string? Shortcut { get; init; }

    /// <summary>A toggle's on / off state, by a name the host defines (the drawing aids "grid", "snap", "ortho", as in
    /// <see cref="IDocumentKind.StatusFields"/>): the item shows the state and clicking it flips it.</summary>
    public string? State { get; init; }

    /// <summary>The sample value a combo's box shows ("2.5 mm") until the combo is wired to a value.</summary>
    public string? Value { get; init; }

    /// <summary>The version (or plan step) that brings the item, named in its tooltip while it does nothing yet (no
    /// command, no state, nothing the host binds) and is shown disabled.</summary>
    public string? AvailableIn { get; init; }
}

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
    IReadOnlyList<string>? ContextKinds = null)
{
    /// <summary>The caption shown above a contextual tab ("WIRE"); null = its label.</summary>
    public string? CaptionKey { get; init; }

    /// <summary>The same tab with every item passed through <paramref name="map"/> (e.g. a module binding the commands
    /// of a generated layout).</summary>
    public RibbonTabSpec MapItems(Func<RibbonItemSpec, RibbonItemSpec> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return this with { Groups = [.. Groups.Select(g => g with { Items = [.. g.Items.Select(map)] })] };
    }
}

/// <summary>The context kinds a contextual tab may list besides selected entity kinds (D-84).</summary>
public static class RibbonContexts
{
    /// <summary>Shown while a document of this kind is the active tab (the part editor's Draw tab):
    /// <c>document:&lt;kind id&gt;</c>.</summary>
    public static string Document(string documentKind) => Prefix + documentKind;

    /// <summary>Whether the context is a document of a kind, not a selection.</summary>
    public static bool IsDocument(string context) => context is not null && context.StartsWith(Prefix, StringComparison.Ordinal);

    private const string Prefix = "document:";
}

/// <summary>A group added to a tab another contribution owns (e.g. a plugin's group on the Home tab); it comes after
/// the tab's own groups, by <see cref="RibbonGroupSpec.Order"/>.</summary>
public sealed record RibbonGroupAddition(string TabId, RibbonGroupSpec Group);

/// <summary>A module's or plugin's part of the ribbon (REP-12).</summary>
public interface IRibbonContribution
{
    IReadOnlyList<RibbonTabSpec> Tabs { get; }

    IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; }

    /// <summary>The text of one of this contribution's label keys in <paramref name="culture"/> (its tabs, captions,
    /// groups and items, also those it adds to another's tab), or null when it has none in that language - no
    /// fallback to another language (the host shows the English one), or the start-up check could not see a
    /// missing translation (<see cref="RibbonLabels.Find"/> does this for .resx labels).</summary>
    string? Label(string labelKey, CultureInfo culture);

    /// <summary>The live value and options of one of this contribution's combo items (<see cref="RibbonItemKind.Combo"/>,
    /// e.g. the CSA for new wires), asked once when the host builds its ribbon; null for an item bound to a typed command
    /// or none. The host calls the source behind its fault barrier.</summary>
    IRibbonChoices? Choices(string itemId, IUiHost host) => null;

    /// <summary>The pressed look of one of this contribution's items bound to a typed command (D-104: a view toggle
    /// such as pin numbers, Lock position, Bold): the item shows <see cref="IRibbonToggle.IsOn"/> and a click runs its
    /// command, which flips the state. Asked once when the host builds its ribbon; null = no pressed look. The host
    /// reads the source behind its fault barrier.</summary>
    IRibbonToggle? Toggle(string itemId, IUiHost host) => null;
}

/// <summary>Whether a contributed item shows pressed (<see cref="IRibbonContribution.Toggle"/>); <see cref="Changed"/>
/// says it may have changed (the host re-reads it).</summary>
public interface IRibbonToggle
{
    bool IsOn { get; }

    event EventHandler? Changed;
}

/// <summary>
/// What a contributed combo item shows and does: <see cref="Current"/> in its box, <see cref="Options"/> when opened,
/// <see cref="Choose"/> when one is picked. <see cref="Changed"/> says the value or the options changed (the host
/// re-reads both).
/// </summary>
public interface IRibbonChoices
{
    /// <summary>The text in the box ("1.5 mm²").</summary>
    string Current { get; }

    /// <summary>The options, in order, as shown and as passed back to <see cref="Choose"/>.</summary>
    IReadOnlyList<string> Options { get; }

    void Choose(string choice);

    /// <summary>S9: the colour an option stands for (0xRRGGBB), shown beside it - a wire colour; null = none.</summary>
    uint? ColourOf(string choice) => null;

    event EventHandler? Changed;
}

/// <summary>Ribbon labels from .resx resources, for <see cref="IRibbonContribution.Label"/>.</summary>
public static class RibbonLabels
{
    /// <summary>The label in <paramref name="culture"/> or a more specific-to-neutral parent of it ("vi-VN", then
    /// "vi"), but never the neutral (English) resources for another language: those only for
    /// <see cref="CultureInfo.InvariantCulture"/>. Null when missing.</summary>
    public static string? Find(ResourceManager resources, string labelKey, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(labelKey);
        ArgumentNullException.ThrowIfNull(culture);
        if (culture.Equals(CultureInfo.InvariantCulture))
        {
            return resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)?.GetString(labelKey);
        }

        for (var c = culture; !c.Equals(CultureInfo.InvariantCulture); c = c.Parent)
        {
            if (resources.GetResourceSet(c, createIfNotExists: true, tryParents: false)?.GetString(labelKey) is { } label)
            {
                return label;
            }
        }

        return null;
    }
}

/// <summary>The start-up checks of REP-12, run by the host once its commands and states are known.</summary>
public static class RibbonValidation
{
    /// <summary>
    /// Every error in <paramref name="ribbons"/>: duplicate tab, group or item ids; a group added to a tab nobody
    /// declares; an item whose command cannot be typed in its tab's workspace; a toggle of an unknown state; two items
    /// of one tab with the same KeyTip, or a KeyTip that is not one letter or digit; a label key its contribution lacks in one of <paramref name="languages"/>.
    /// Empty = valid.
    /// </summary>
    /// <param name="isCommand">Whether a command name (or alias, the first word of the item's command line) can be
    /// typed in a workspace (the tab's; <see cref="UiScopes.AllWorkspaces"/> for a tab every workspace shows).</param>
    /// <param name="isState">Whether the host knows a toggle state name.</param>
    /// <param name="languages">The UI languages every label must exist in (en and vi).</param>
    public static IReadOnlyList<string> Validate(
        IEnumerable<IRibbonContribution> ribbons,
        Func<string, string, bool> isCommand,
        Func<string, bool> isState,
        IReadOnlyList<CultureInfo> languages)
    {
        ArgumentNullException.ThrowIfNull(ribbons);
        ArgumentNullException.ThrowIfNull(isCommand);
        ArgumentNullException.ThrowIfNull(isState);
        ArgumentNullException.ThrowIfNull(languages);

        var errors = new List<string>();
        var list = ribbons.ToList();
        var tabs = list.SelectMany(r => r.Tabs).ToList();
        var additions = list.SelectMany(r => r.GroupAdditions).ToList();
        var groups = tabs.SelectMany(t => t.Groups).Concat(additions.Select(a => a.Group)).ToList();

        Duplicates("tab", tabs.Select(t => t.Id), errors);
        Duplicates("group", groups.Select(g => g.Id), errors);
        Duplicates("item", groups.SelectMany(g => g.Items).Select(i => i.Id), errors);

        var tabIds = tabs.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        errors.AddRange(additions.Where(a => !tabIds.Contains(a.TabId))
            .Select(a => $"Ribbon group '{a.Group.Id}' is added to the unknown tab '{a.TabId}'."));

        foreach (var tab in tabs)
        {
            var items = tab.Groups.Concat(additions.Where(a => a.TabId == tab.Id).Select(a => a.Group)).SelectMany(g => g.Items).ToList();
            foreach (var item in items)
            {
                // The first word, as the host splits a command line ("ZOOM E" runs ZOOM).
                if (item.CommandName is { } line && !isCommand(line.Trim().Split(' ', 2)[0], tab.Workspace))
                {
                    errors.Add($"Ribbon item '{item.Id}' runs the command '{line}', which cannot be typed in workspace '{tab.Workspace}'.");
                }

                if (item.State is { } state && !isState(state))
                {
                    errors.Add($"Ribbon item '{item.Id}' toggles the unknown state '{state}'.");
                }

                if (item.KeyTip is { } keyTip && !(keyTip.Length == 1 && char.IsAsciiLetterOrDigit(keyTip[0])))
                {
                    errors.Add($"Ribbon item '{item.Id}' has the KeyTip '{keyTip}', which is not one letter or digit.");
                }
            }

            errors.AddRange(items.Where(i => !string.IsNullOrEmpty(i.KeyTip))
                .GroupBy(i => i.KeyTip!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
                .Select(g => $"Ribbon tab '{tab.Id}' has two items with the KeyTip '{g.Key}'."));
        }

        foreach (var ribbon in list)
        {
            var keys = ribbon.Tabs.SelectMany(t => new[] { t.LabelKey, t.CaptionKey }.Concat(t.Groups.SelectMany(GroupKeys)))
                .Concat(ribbon.GroupAdditions.SelectMany(a => GroupKeys(a.Group)))
                .OfType<string>()
                .Distinct(StringComparer.Ordinal);
            foreach (var key in keys)
            {
                errors.AddRange(languages.Where(l => string.IsNullOrEmpty(LabelOrNull(ribbon, key, l)))
                    .Select(l => $"Ribbon label '{key}' is missing in '{l.Name}'."));
            }
        }

        return errors;

        static IEnumerable<string?> GroupKeys(RibbonGroupSpec group) => group.Items.Select(i => i.LabelKey).Prepend(group.LabelKey);
    }

    /// <summary>A contribution's label behind a fault barrier: a plugin whose lookup throws is reported as missing the
    /// label, it does not stop the host's start-up.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a plugin's label lookup.")]
    private static string? LabelOrNull(IRibbonContribution ribbon, string key, CultureInfo culture)
    {
        try
        {
            return ribbon.Label(key, culture);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            return null;
        }
    }

    private static void Duplicates(string kind, IEnumerable<string> ids, List<string> errors) =>
        errors.AddRange(ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => $"Two ribbon {kind}s have the id '{g.Key}'."));
}
