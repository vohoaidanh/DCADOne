// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Canvas.Rendering;

/// <summary>Render items of one sheet plus a spatial index over their bounds. See docs/03-architecture.md section 4.</summary>
public sealed class Scene
{
    public Scene(IReadOnlyList<RenderItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = items;
        Index = new SpatialIndex<RenderItem>();
        foreach (var item in items)
        {
            Index.Insert(item.Bounds, item);
        }
    }

    public IReadOnlyList<RenderItem> Items { get; }

    public SpatialIndex<RenderItem> Index { get; }
}
