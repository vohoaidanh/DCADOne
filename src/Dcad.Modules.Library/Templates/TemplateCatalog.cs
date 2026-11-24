// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Templates;

/// <summary>Where the template a card shows is held.</summary>
[Flags]
public enum TemplateOrigin
{
    None = 0,

    /// <summary>A copy in the open project (its pages use that one).</summary>
    Project = 1,

    /// <summary>A library source holds it.</summary>
    Library = 2,

    /// <summary>It ships with dcad (cannot be edited or deleted).</summary>
    Shipped = 4,
}

/// <summary>What stops a template being taken out of the project.</summary>
public enum TemplateRemovalBlock
{
    Used,
    Default,
}

/// <summary>
/// One template as the page of templates lists it (CR-34 T3): the template that applies (the project's own copy, else the
/// library's, else the shipped one - the order a page takes it in), where it is held, and what the project does with it.
/// </summary>
/// <param name="Template">The template that applies.</param>
/// <param name="Origins">Every place that holds it.</param>
/// <param name="SourceId">The library source that supplies it (the highest-priority one holding it), or null.</param>
/// <param name="PagesUsing">How many pages of the open project use it.</param>
/// <param name="IsDefault">The project's default for new pages.</param>
/// <param name="ProjectCopyDiffers">The project holds a copy that is not the library's - a later change of the library has not reached it.</param>
public sealed record TemplateEntry(SheetTemplate Template, TemplateOrigin Origins, string? SourceId, int PagesUsing, bool IsDefault, bool ProjectCopyDiffers)
{
    public string Id => Template.Id;

    public bool InProject => Origins.HasFlag(TemplateOrigin.Project);

    public bool InLibrary => Origins.HasFlag(TemplateOrigin.Library);

    public bool IsShipped => Origins.HasFlag(TemplateOrigin.Shipped);

    /// <summary>The template has a revision history table.</summary>
    public bool HasRevisionTable => Template.EffectiveBlocks.OfType<TableBlock>().Any(t => t.Source == TableBlock.RevisionsSource);
}

/// <summary>
/// CR-34 T3: the templates of the open project, the libraries and dcad, merged by id. Pure - a function of the project and the
/// library service's list - so the page, its filters and its actions are tested without a window.
/// </summary>
public static class TemplateCatalog
{
    /// <summary>Every template once, the project's default first, then by name in <paramref name="language"/>.</summary>
    public static IReadOnlyList<TemplateEntry> Build(ProjectDocument? project, IEnumerable<SheetTemplate> library, string? language)
    {
        ArgumentNullException.ThrowIfNull(library);
        var fromLibrary = library.ToDictionary(t => t.Id, StringComparer.Ordinal);
        var ids = (project?.SheetTemplates.Keys ?? []).Concat(fromLibrary.Keys).Concat(SheetTemplateDefaults.Shipped.Keys).Distinct(StringComparer.Ordinal);
        var entries = new List<TemplateEntry>();
        foreach (var id in ids)
        {
            var origins = TemplateOrigin.None;
            SheetTemplate? own = null;
            if (project is not null && project.SheetTemplates.TryGetValue(id, out var copy))
            {
                origins |= TemplateOrigin.Project;
                own = copy;
            }

            fromLibrary.TryGetValue(id, out var held);
            if (held is not null)
            {
                origins |= TemplateOrigin.Library;
            }

            SheetTemplateDefaults.Shipped.TryGetValue(id, out var shipped);
            if (shipped is not null)
            {
                origins |= TemplateOrigin.Shipped;
            }

            var applies = own ?? held ?? shipped!;
            var differs = own is not null && held is not null && own with { SourceLibrary = null } != held with { SourceLibrary = null };
            entries.Add(new TemplateEntry(
                applies,
                origins,
                held?.SourceLibrary,
                project?.Sheets.Values.Count(s => s.TemplateId == id) ?? 0,
                project?.Settings.DefaultSheetTemplateId == id,
                differs));
        }

        return [.. entries.OrderByDescending(e => e.IsDefault).ThenBy(e => e.Template.NameFor(language), StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.Id, StringComparer.Ordinal)];
    }

    /// <summary>The entries whose id, name, description or paper contain every word of <paramref name="text"/> (any case).</summary>
    public static IEnumerable<TemplateEntry> Search(IEnumerable<TemplateEntry> entries, string? text, string? language)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return entries.Where(e =>
        {
            var haystack = $"{e.Id} {e.Template.NameFor(language)} {e.Template.Description} {e.Template.Paper} {e.Template.Orientation}";
            return words.All(w => haystack.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        });
    }

    /// <summary>Why the template cannot be taken out of the project, or null when it can: a page uses it, or it is the default.</summary>
    public static TemplateRemovalBlock? WhyNotRemovedFromProject(TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.PagesUsing > 0 ? TemplateRemovalBlock.Used : entry.IsDefault ? TemplateRemovalBlock.Default : null;
    }

    /// <summary>The library sources a template can be saved to.</summary>
    public static IReadOnlyList<LibrarySource> WritableSources(IEnumerable<LibrarySource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return [.. sources.Where(s => s is { Missing: false, ReadOnly: false, Enabled: true })];
    }
}
