// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>A ribbon group (SH-05): its items laid out as in the mockup - large items side by side first, then
/// the small / toggle / combo items in columns of three - and the caption under them.</summary>
public sealed class RibbonGroupViewModel
{
    public RibbonGroupViewModel(string label, IReadOnlyList<RibbonItemViewModel> items)
    {
        Label = label;
        Items = items;
        var small = items.Where(i => !i.IsLarge).ToList();
        Columns =
        [
            .. items.Where(i => i.IsLarge).Select(i => (IReadOnlyList<RibbonItemViewModel>)[i]),
            .. small.Chunk(3).Select(c => (IReadOnlyList<RibbonItemViewModel>)c),
        ];
    }

    public string Label { get; }

    public IReadOnlyList<RibbonItemViewModel> Items { get; }

    /// <summary>Display columns: one per large item, then one per three smaller items.</summary>
    public IReadOnlyList<IReadOnlyList<RibbonItemViewModel>> Columns { get; }
}
