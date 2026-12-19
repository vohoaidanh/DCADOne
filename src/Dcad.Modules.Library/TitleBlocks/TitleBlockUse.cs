// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>What an update of the plot frames did.</summary>
/// <param name="Saved">Library frames written with the new block.</param>
/// <param name="Changed">Open editors that took the block and still have to be saved.</param>
/// <param name="Skipped">Frames that could not take it, each with the reason.</param>
public sealed record TitleBlockUpdate(int Saved, int Changed, IReadOnlyList<string> Skipped)
{
    /// <summary>The result in words; empty when there was nothing to update.</summary>
    public string Text => string.Join(" ", new[]
    {
        Saved > 0 ? PlotFrameStrings.Format(PlotFrameStrings.FramesUpdated, Saved) : string.Empty,
        Changed > 0 ? PlotFrameStrings.Format(PlotFrameStrings.FramesOpenUpdated, Changed) : string.Empty,
        Skipped.Count > 0 ? PlotFrameStrings.Format(PlotFrameStrings.FramesNotUpdated, string.Join("; ", Skipped)) : string.Empty,
    }.Where(t => t.Length > 0));
}

/// <summary>
/// CR-36 f: the plot frames that place a library title block, and what a save of the block does to them. A library's frame is written
/// with the new block; one open in an editor changes there too, and is written only when it had nothing else unsaved. A frame of the
/// project changes only in its open editor: what a project prints is never changed behind its back (the project's notice offers it).
/// </summary>
public static class TitleBlockUse
{
    /// <summary>The frames of libraries that can be written to which place the block.</summary>
    public static IReadOnlyList<PlotFrame> LibraryFrames(IUiHost host, string blockId)
    {
        ArgumentNullException.ThrowIfNull(host);
        var writable = PlotFrameOperations.Targets(host).Where(t => !t.IsProject).Select(t => t.SourceId!).ToHashSet(StringComparer.Ordinal);
        return [.. host.Library.PlotFrames.Where(f => f.SourceLibrary is { } source && writable.Contains(source) && Places(f, blockId))];
    }

    /// <summary>Brings the frames up to <paramref name="block"/>, which was just saved.</summary>
    /// <param name="host">The app.</param>
    /// <param name="block">The block as saved.</param>
    /// <param name="libraryFrames">The libraries' frames too, not only a project's frame being edited.</param>
    public static TitleBlockUpdate Update(IUiHost host, TitleBlock block, bool libraryFrames)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(block);
        var edit = FrameEdits.ReplaceTitleBlock([block.Id], block);
        var skipped = new List<string>();
        var (saved, changed) = (0, 0);
        var done = new HashSet<PlotFrameEditorViewModel>();
        if (libraryFrames)
        {
            using var once = host.Library.DeferReload();
            foreach (var frame in LibraryFrames(host, block.Id))
            {
                var target = new PlotFrameTarget(frame.SourceLibrary, frame.SourceLibrary!);
                if (FrameEditors.Find(host, PlotFrameEditorDocumentKind.KindId, PlotFrameEditorOpening.Key(target, frame.Id)) is PlotFrameEditorViewModel { IsDirty: true } edited)
                {
                    done.Add(edited);
                    changed += Change(edited, edit, skipped) ? 1 : 0;
                    continue;
                }

                var plain = frame with { SourceLibrary = null };
                var next = edit.Apply(plain);
                if (next == plain)
                {
                    continue;
                }

                var failed = FrameValidator.Validate(next, forLibrary: true) is [var problem, ..] ? problem.Message : PlotFrameOperations.Save(host, next, target);
                if (failed is not null)
                {
                    skipped.Add($"{frame.Id} ({failed})");
                    continue;
                }

                saved++;
                if (FrameEditors.Find(host, PlotFrameEditorDocumentKind.KindId, PlotFrameEditorOpening.Key(target, frame.Id)) is PlotFrameEditorViewModel open)
                {
                    done.Add(open);
                    open.Session.Apply(edit);
                    open.Session.MarkSaved();
                }
            }
        }

        foreach (var editor in FrameEditors.PlotFrames(host).Where(e => !done.Contains(e) && e.Session.Target.IsProject && Places(e.Frame, block.Id)))
        {
            changed += Change(editor, edit, skipped) ? 1 : 0;
        }

        return new TitleBlockUpdate(saved, changed, skipped);
    }

    private static bool Change(PlotFrameEditorViewModel editor, IFrameEdit edit, List<string> skipped)
    {
        if (FrameValidator.Validate(edit.Apply(editor.Frame)) is [var problem, ..])
        {
            skipped.Add($"{editor.Title} ({problem.Message})");
            return false;
        }

        return editor.Session.Apply(edit);
    }

    private static bool Places(PlotFrame frame, string blockId) => frame.TitleBlocks.Any(p => p.Block.Id == blockId);
}
