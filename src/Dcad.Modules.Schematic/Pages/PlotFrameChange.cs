// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// CR-36 a: one change of plot frame over some pages, measured before it is made (TB-12 for each page) and then made as one step -
/// the frame's copy into the project when it has none, every page that changes, the moves asked for, and the project default.
/// </summary>
public sealed class PlotFrameChange
{
    private readonly IReadOnlyList<(SheetId Page, PageFrameFit Fit)> _fits;

    private PlotFrameChange(PlotFrame frame, IReadOnlyList<SheetId> pages, IReadOnlyList<(SheetId Page, PageFrameFit Fit)> fits)
    {
        Frame = frame;
        Pages = pages;
        _fits = fits;
    }

    /// <summary>The frame the pages take.</summary>
    public PlotFrame Frame { get; }

    /// <summary>The pages that change (those already on the frame are left out).</summary>
    public IReadOnlyList<SheetId> Pages { get; }

    /// <summary>How many items, over all the pages, reach outside the new drawing area.</summary>
    public int Outside => _fits.Sum(f => f.Fit.Outside);

    /// <summary>How many pages have something outside.</summary>
    public int PagesOutside => _fits.Count(f => f.Fit.Outside > 0);

    /// <summary>How many pages have something outside that cannot be moved inside in one piece (too large, or locked).</summary>
    public int PagesThatStayOutside => _fits.Count(f => f.Fit is { Outside: > 0, MoveInside: null });

    /// <summary>At least one page's content can be moved inside.</summary>
    public bool CanMoveInside => _fits.Any(f => f.Fit.MoveInside is not null);

    /// <summary>Measures the change of <paramref name="pages"/> to <paramref name="frame"/> on the store's current document.</summary>
    public static PlotFrameChange Plan(DocumentStore store, PlotFrame frame, IEnumerable<SheetId> pages)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(pages);
        var document = store.Current;
        var changing = pages.Distinct().Where(id => document.Sheets.TryGetValue(id, out var s) && s.PlotFrameId != frame.Id).ToList();
        var fits = changing.Select(id => (id, PageFrameFit.Of(document.Sheets[id], document, store.Context.Parts, frame))).ToList();
        return new PlotFrameChange(frame, changing, fits);
    }

    /// <summary>Whether making the change would change anything: a page, or the default for new pages.</summary>
    public bool ChangesAnything(ProjectDocument document, bool alsoForNewPages)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Pages.Count > 0 || (alsoForNewPages && document.Settings.DefaultPlotFrameId != Frame.Id);
    }

    /// <summary>Makes the change as one step named <paramref name="description"/>; null when done, else why it failed.</summary>
    /// <param name="store">The project.</param>
    /// <param name="description">The undo step's name.</param>
    /// <param name="moveInside">Move each page's content inside the new drawing area where that is possible.</param>
    /// <param name="alsoForNewPages">Make the frame the project's default for new pages.</param>
    public string? Apply(DocumentStore store, string description, bool moveInside, bool alsoForNewPages)
    {
        ArgumentNullException.ThrowIfNull(store);
        var document = store.Current;
        var commands = new List<IDocumentCommand>();
        if (!document.PlotFrames.ContainsKey(Frame.Id))
        {
            commands.Add(new SetPlotFrame(Frame with { SourceLibrary = null }));
        }

        foreach (var (page, fit) in _fits)
        {
            commands.Add(new UpdateSheet(document.Sheets[page] with { PlotFrameId = Frame.Id }));
            if (moveInside && fit.MoveInside is { } move)
            {
                commands.Add(move);
            }
        }

        if (alsoForNewPages && document.Settings.DefaultPlotFrameId != Frame.Id)
        {
            commands.Add(new UpdateSettings(document.Settings with { DefaultPlotFrameId = Frame.Id }));
        }

        if (commands.Count == 0)
        {
            return null;
        }

        var result = store.Execute(new Transaction(description, commands));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }
}
