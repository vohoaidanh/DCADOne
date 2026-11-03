// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>Render items of one sheet plus a spatial index over their bounds. See docs/03-architecture.md section 4.</summary>
public sealed class Scene
{
    private readonly Lazy<ILookup<EntityRef, RenderItem>> _byOwner;

    public Scene(IReadOnlyList<RenderItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = items;
        _byOwner = new Lazy<ILookup<EntityRef, RenderItem>>(() => items.ToLookup(item => item.Owner));
        Index = new SpatialIndex<RenderItem>();
        foreach (var item in items)
        {
            Index.Insert(item.Bounds, item);
        }
    }

    public IReadOnlyList<RenderItem> Items { get; }

    /// <summary>What an owner draws: the hover highlight asks on every pointer move, so it must not walk the scene.</summary>
    public IEnumerable<RenderItem> ItemsOf(EntityRef owner) => _byOwner.Value[owner];

    public SpatialIndex<RenderItem> Index { get; }
}
