// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Sdk.Library;

/// <summary>Where the frame a card shows is held.</summary>
[Flags]
public enum PlotFrameOrigin
{
    None = 0,

    /// <summary>A copy in the open project (its pages use that one).</summary>
    Project = 1,

    /// <summary>A library source holds it.</summary>
    Library = 2,

    /// <summary>It ships with dcad (cannot be edited or deleted).</summary>
    Shipped = 4,
}

/// <summary>What stops a frame being taken out of the project.</summary>
public enum PlotFrameRemovalBlock
{
    Used,
    Default,
}

/// <summary>
/// One frame as the page of frames lists it (CR-34 T3): the frame that applies (the project's own copy, else the
/// library's, else the shipped one - the order a page takes it in), where it is held, and what the project does with it.
/// </summary>
/// <param name="Frame">The frame that applies.</param>
/// <param name="Origins">Every place that holds it.</param>
/// <param name="SourceId">The library source that supplies it (the highest-priority one holding it), or null.</param>
/// <param name="PagesUsing">How many pages of the open project use it.</param>
/// <param name="IsDefault">The project's default for new pages.</param>
/// <param name="ProjectCopyDiffers">The project holds a copy that is not the library's, nor - for a frame only dcad ships - dcad's as it
/// is now: a later change has not reached it (<see cref="PlotFrameCatalog.Current"/> is what it would become).</param>
public sealed record PlotFrameEntry(PlotFrame Frame, PlotFrameOrigin Origins, string? SourceId, int PagesUsing, bool IsDefault, bool ProjectCopyDiffers)
{
    public string Id => Frame.Id;

    public bool InProject => Origins.HasFlag(PlotFrameOrigin.Project);

    public bool InLibrary => Origins.HasFlag(PlotFrameOrigin.Library);

    public bool IsShipped => Origins.HasFlag(PlotFrameOrigin.Shipped);

    /// <summary>The frame has a revision history table.</summary>
    public bool HasRevisionTable => Frame.TitleBlocks.Any(p => RevisionHistoryBlock.IsRevisionHistory(p.Block.Id));
}

/// <summary>
/// CR-34 T3: the frames of the open project, the libraries and dcad, merged by id. Pure - a function of the project and the
/// library service's list - so the page, its filters and its actions are tested without a window.
/// </summary>
public static class PlotFrameCatalog
{
    /// <summary>Every frame once, the project's default first, then by name in <paramref name="language"/>.</summary>
    public static IReadOnlyList<PlotFrameEntry> Build(ProjectDocument? project, IEnumerable<PlotFrame> library, string? language)
    {
        ArgumentNullException.ThrowIfNull(library);
        var fromLibrary = library.GroupBy(t => t.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal); // the highest-priority copy of each
        var ids = (project?.PlotFrames.Keys ?? []).Concat(fromLibrary.Keys).Concat(PlotFrameDefaults.Shipped.Keys).Distinct(StringComparer.Ordinal);
        var entries = new List<PlotFrameEntry>();
        foreach (var id in ids)
        {
            var origins = PlotFrameOrigin.None;
            PlotFrame? own = null;
            if (project is not null && project.PlotFrames.TryGetValue(id, out var copy))
            {
                origins |= PlotFrameOrigin.Project;
                own = copy;
            }

            fromLibrary.TryGetValue(id, out var held);
            if (held is not null)
            {
                origins |= PlotFrameOrigin.Library;
            }

            PlotFrameDefaults.Shipped.TryGetValue(id, out var shipped);
            if (shipped is not null)
            {
                origins |= PlotFrameOrigin.Shipped;
            }

            var applies = own ?? held ?? shipped!;
            var differs = own is not null && Versions(id, held).ToList() is { Count: > 0 } versions && !versions.Contains(own with { SourceLibrary = null });
            entries.Add(new PlotFrameEntry(
                applies,
                origins,
                held?.SourceLibrary,
                project?.Sheets.Values.Count(s => s.PlotFrameId == id) ?? 0,
                project?.Settings.DefaultPlotFrameId == id,
                differs));
        }

        return [.. entries.OrderByDescending(e => e.IsDefault).ThenBy(e => e.Frame.NameFor(language), StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.Id, StringComparer.Ordinal)];
    }

    /// <summary>The frame a project's copy is brought up to date with: the library's, else dcad's own; null when only the project has it.</summary>
    public static PlotFrame? Current(string id, IEnumerable<PlotFrame> library)
    {
        ArgumentNullException.ThrowIfNull(library);
        return Versions(id, library.FirstOrDefault(t => t.Id == id)).FirstOrDefault();
    }

    /// <summary>What a copy may be without being out of date. A new project starts with <see cref="PlotFrameDefaults.All"/>, whose A4 has a
    /// taller title block than the one shipped under the same id, so either is dcad's.</summary>
    private static IEnumerable<PlotFrame> Versions(string id, PlotFrame? held) =>
        held is not null ? [held with { SourceLibrary = null }]
        : new[] { PlotFrameDefaults.All.GetValueOrDefault(id), PlotFrameDefaults.Shipped.GetValueOrDefault(id) }.OfType<PlotFrame>();

    /// <summary>The entries whose id, name, description or paper contain every word of <paramref name="text"/> (any case).</summary>
    public static IEnumerable<PlotFrameEntry> Search(IEnumerable<PlotFrameEntry> entries, string? text, string? language)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return entries.Where(e =>
        {
            var haystack = $"{e.Id} {e.Frame.NameFor(language)} {e.Frame.Description} {e.Frame.Format.Paper} {e.Frame.Format.Orientation}";
            return words.All(w => haystack.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        });
    }

    /// <summary>Why the frame cannot be taken out of the project, or null when it can: a page uses it, or it is the default.</summary>
    public static PlotFrameRemovalBlock? WhyNotRemovedFromProject(PlotFrameEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.PagesUsing > 0 ? PlotFrameRemovalBlock.Used : entry.IsDefault ? PlotFrameRemovalBlock.Default : null;
    }

    /// <summary>The library sources a frame can be saved to.</summary>
    public static IReadOnlyList<LibrarySource> WritableSources(IEnumerable<LibrarySource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return [.. sources.Where(s => s is { Missing: false, ReadOnly: false, Enabled: true })];
    }
}
