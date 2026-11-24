// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>Where a saved frame goes: a library source, or only the open project.</summary>
public sealed record PlotFrameTarget(string? SourceId, string Label)
{
    public bool IsProject => SourceId is null;

    public override string ToString() => Label;
}

/// <summary>
/// CR-34 T3: what the page of frames does to the open project and the libraries. Each method returns null when it is
/// done, else the sentence that says why not - nothing throws for a refusal, and nothing changes when it refuses. The
/// project's own changes are single commands (one undo step each).
/// </summary>
public static class PlotFrameOperations
{
    /// <summary>Saves <paramref name="page"/> to <paramref name="target"/>.</summary>
    public static string? Save(IUiHost host, PlotFrame page, PlotFrameTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsProject)
        {
            var saved = host.Library.SavePlotFrame(target.SourceId!, page with { SourceLibrary = null });
            return saved.Succeeded ? null : saved.Error;
        }

        if (host.Store is not { } store)
        {
            return PlotFrameStrings.NoProject;
        }

        var result = store.Execute(new SetPlotFrame(page with { SourceLibrary = null }));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Takes the project's copy out; refused while a page uses it or it is the default for new pages.</summary>
    public static string? RemoveFromProject(IUiHost host, PlotFrameEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return PlotFrameStrings.NoProject;
        }

        if (!entry.InProject)
        {
            return PlotFrameStrings.Format(PlotFrameStrings.NothingToDelete, entry.Id);
        }

        switch (PlotFrameCatalog.WhyNotRemovedFromProject(entry))
        {
            case PlotFrameRemovalBlock.Used:
                return PlotFrameStrings.Format(PlotFrameStrings.BlockedUsed, entry.Id, entry.PagesUsing);
            case PlotFrameRemovalBlock.Default:
                return PlotFrameStrings.Format(PlotFrameStrings.BlockedDefault, entry.Id);
        }

        var result = store.Execute(new RemovePlotFrame(entry.Id));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Deletes the library's file of the frame (the projects that took a copy keep theirs).</summary>
    public static string? DeleteFromLibrary(IUiHost host, PlotFrameEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.SourceId is not { } source)
        {
            return PlotFrameStrings.Format(PlotFrameStrings.NothingToDelete, entry.Id);
        }

        var deleted = host.Library.DeletePlotFrame(source, entry.Id);
        return deleted.Succeeded ? null : deleted.Error;
    }

    /// <summary>Makes the frame the default for new pages, putting a copy into the project first when it has none - one undo step.</summary>
    public static string? SetDefault(IUiHost host, PlotFrameEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return PlotFrameStrings.NoProject;
        }

        var commands = new List<IDocumentCommand>();
        if (!store.Current.PlotFrames.ContainsKey(entry.Id))
        {
            commands.Add(new SetPlotFrame(entry.Frame with { SourceLibrary = null }));
        }

        commands.Add(new UpdateSettings(store.Current.Settings with { DefaultPlotFrameId = entry.Id }));
        var result = store.Execute(new Transaction(PlotFrameStrings.Format(PlotFrameStrings.UndoDefault, entry.Id), commands));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Replaces the project's copy with the library's - the pages that use it change with it.</summary>
    public static string? UseLibraryVersion(IUiHost host, PlotFrameEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return PlotFrameStrings.NoProject;
        }

        if (host.Library.PlotFrames.FirstOrDefault(t => t.Id == entry.Id) is not { } held)
        {
            return PlotFrameStrings.Format(PlotFrameStrings.NothingToDelete, entry.Id);
        }

        var result = store.Execute(new SetPlotFrame(held with { SourceLibrary = null }));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Reads a frame file and saves it to <paramref name="target"/>; refused when that library has the id already.</summary>
    public static (PlotFrame? Frame, string? Error) Import(IUiHost host, byte[] file, PlotFrameTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(target);
        var (frame, error) = host.Library.ReadPlotFrameFile(file);
        if (frame is null)
        {
            return (null, PlotFrameStrings.Format(PlotFrameStrings.ImportFailed, error ?? string.Empty));
        }

        if (target.IsProject ? host.Store?.Current.PlotFrames.ContainsKey(frame.Id) == true : host.Library.SourcesHavingPlotFrame(frame.Id).Contains(target.SourceId!))
        {
            return (null, PlotFrameStrings.Format(PlotFrameStrings.ImportExists, frame.Id, target.Label));
        }

        var saved = Save(host, frame, target);
        return saved is null ? (frame, null) : (null, saved);
    }

    /// <summary>
    /// The frame an edit starts from: the copy held where the edit is saved - the library's own file, or the project's copy. Never
    /// the other one: the project's copy may be older or changed, and saving it over the library's file would overwrite that.
    /// </summary>
    public static PlotFrame EditedCopy(IUiHost host, PlotFrameEntry entry, PlotFrameTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(target);
        return target.IsProject
            ? host.Store?.Current.PlotFrames.GetValueOrDefault(entry.Id) ?? entry.Frame
            : host.Library.PlotFrames.FirstOrDefault(t => t.Id == entry.Id && t.SourceLibrary == target.SourceId) ?? entry.Frame;
    }

    /// <summary>The targets a frame can be saved to: each writable library source, then the project when one is open.</summary>
    public static IReadOnlyList<PlotFrameTarget> Targets(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return
        [
            .. PlotFrameCatalog.WritableSources(host.Library.Sources).Select(s => new PlotFrameTarget(s.Id, s.Name)),
            .. host.Store is null ? [] : new[] { new PlotFrameTarget(null, PlotFrameStrings.FormThisProject) },
        ];
    }
}
