// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// Cross-references (sheet.zone texts) per document snapshot, shared by every open sheet editor: a change rebuilds
/// each open sheet's scene, but the whole-project cross-references are computed once per snapshot. Unlike
/// <c>DerivedModel</c>, this does not also build the nets, which drawing does not need.
/// </summary>
public static class CrossReferenceCache
{
    private static readonly ConditionalWeakTable<ProjectDocument, Entry> Cache = new();

    public static CrossReferenceSet For(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (Cache.TryGetValue(document, out var entry) && ReferenceEquals(entry.Catalog, catalog.Revision))
        {
            return entry.References;
        }

        var revision = catalog.Revision;
        var references = CrossReferenceBuilder.Build(document, catalog);
        Cache.AddOrUpdate(document, new Entry(revision, references));
        return references;
    }

    private sealed record Entry(object Catalog, CrossReferenceSet References);
}
