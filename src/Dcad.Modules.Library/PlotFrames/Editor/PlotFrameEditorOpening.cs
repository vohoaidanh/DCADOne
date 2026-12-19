// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// CR-35: how a plot frame editor tab is named and opened. A tab is one frame in one place (the project, or a library), so its key is
/// <c>&lt;library id&gt;|&lt;frame id&gt;</c>, the library id empty for the project's own copy.
/// </summary>
public static class PlotFrameEditorOpening
{
    /// <summary>The place of a frame that only dcad itself has: it opens read-only (CR-36 g).</summary>
    public const string ShippedSource = "(dcad)";

    public static string Key(PlotFrameTarget target, string frameId)
    {
        ArgumentNullException.ThrowIfNull(target);
        return (target.SourceId ?? string.Empty) + "|" + frameId;
    }

    /// <summary>The place and the id a key names; null for a key that is neither.</summary>
    public static (string? SourceId, string FrameId)? ParseKey(string? key)
    {
        if (key is null || key.IndexOf('|', StringComparison.Ordinal) is not (>= 0 and var cut) || cut == key.Length - 1)
        {
            return null;
        }

        return (cut == 0 ? null : key[..cut], key[(cut + 1)..]);
    }

    /// <summary>Opens the editor on <paramref name="frameId"/> as it is held at <paramref name="target"/>.</summary>
    public static void Open(IUiHost host, PlotFrameTarget target, string frameId)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.OpenView(PlotFrameEditorDocumentKind.KindId, Key(target, frameId));
    }

    /// <summary>The command <c>EDITPLOTFRAME &lt;id&gt;</c>: the project's copy when it has one, else the first library that can be
    /// written to, else where it is, read-only.</summary>
    public static void OpenById(IUiHost host, string? frameId)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (string.IsNullOrWhiteSpace(frameId))
        {
            host.Report(PlotFrameStrings.NeedAnId, MessageSeverity.Warning);
            return;
        }

        var id = frameId.Trim();
        var targets = PlotFrameOperations.Targets(host);
        var target = host.Store?.Current.PlotFrames.ContainsKey(id) == true
            ? targets.FirstOrDefault(t => t.IsProject)
            : targets.FirstOrDefault(t => !t.IsProject && host.Library.SourcesHavingPlotFrame(id).Contains(t.SourceId!));
        if (target is null && (host.Library.SourcesHavingPlotFrame(id) is [var source, ..] ? source : PlotFrameDefaults.Shipped.ContainsKey(id) ? ShippedSource : null) is { } readOnly)
        {
            target = new PlotFrameTarget(readOnly, readOnly);
        }

        if (target is null)
        {
            host.Report(PlotFrameStrings.Format(PlotFrameStrings.NoSuchPlotFrame, id), MessageSeverity.Warning);
            return;
        }

        Open(host, target, id);
    }

    /// <summary>The session a tab starts with: the frame as it is held there, or a new one when it is gone (it is then dirty, so it can be saved again).</summary>
    public static FrameEditSession Session(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var (sourceId, id) = ParseKey(key) ?? (null, "new/frame");
        var targets = PlotFrameOperations.Targets(host);
        var target = targets.FirstOrDefault(t => t.SourceId == sourceId);
        var readOnly = target is null;
        target ??= new PlotFrameTarget(sourceId, sourceId is null ? PlotFrameStrings.FormThisProject
            : sourceId == ShippedSource ? PlotFrameStrings.WhereShipped
            : host.Library.Sources.FirstOrDefault(s => s.Id == sourceId)?.Name ?? sourceId);
        var held = sourceId is null
            ? host.Store?.Current.PlotFrames.GetValueOrDefault(id)
            : host.Library.PlotFrames.FirstOrDefault(t => t.Id == id && t.SourceLibrary == sourceId);
        var isNew = held is null && !readOnly;
        var frame = held ?? PlotFrameDefaults.Shipped.GetValueOrDefault(id) ?? PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with { Id = id };
        return new FrameEditSession(frame with { SourceLibrary = null }, target, readOnly, isNew);
    }

    internal static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
}
