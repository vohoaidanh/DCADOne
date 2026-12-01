// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// CR-35: where a thing keeps its drawn elements (a plot frame's <c>Elements</c>, a title block's) and the named edits of them. The
/// drawing host, the element fields and the tools work through this, so a plot frame and a title block are edited by the same code.
/// </summary>
public sealed class ElementList<T>(Func<T, ValueList<FrameElement>> get, Func<T, ValueList<FrameElement>, T> set)
{
    public ValueList<FrameElement> Of(T state) => get(state);

    public FrameElement? Find(T state, string id) => get(state).FirstOrDefault(e => e.Id == id);

    /// <summary>New elements, drawn on top (a tool's shape, copies).</summary>
    public IEdit<T> Add(string description, IReadOnlyList<FrameElement> elements) =>
        new Edit<T>(description, s => set(s, [.. get(s), .. elements]));

    /// <summary>Elements replaced by id (moved, turned, mirrored); an id the state lacks changes nothing.</summary>
    public IEdit<T> Change(string description, IReadOnlyDictionary<string, FrameElement> changed) =>
        new Edit<T>(description, s => set(s, [.. get(s).Select(e => changed.TryGetValue(e.Id, out var with) ? with : e)]));

    /// <summary>Elements drawn over the others (<paramref name="toFront"/>) or under them, in their order among themselves.</summary>
    public IEdit<T> Reorder(string description, IReadOnlySet<string> ids, bool toFront) =>
        new Edit<T>(description, s =>
        {
            var all = get(s);
            ValueList<FrameElement> moved = [.. all.Where(e => ids.Contains(e.Id))];
            ValueList<FrameElement> others = [.. all.Where(e => !ids.Contains(e.Id))];
            return set(s, toFront ? [.. others, .. moved] : [.. moved, .. others]);
        });

    public IEdit<T> Delete(string description, IReadOnlySet<string> ids) =>
        new Edit<T>(description, s => set(s, [.. get(s).Where(e => !ids.Contains(e.Id))]));

    /// <summary>One property of one element, typed in the Properties column ("Text: {Project.Name}").</summary>
    public IEdit<T> Element(string id, string label, string value, Func<FrameElement, FrameElement> change) =>
        new Edit<T>(PlotFrameStrings.Format(PlotFrameStrings.EditDescription, label, value), s => set(s, [.. get(s).Select(e => e.Id == id ? change(e) : e)]));
}
