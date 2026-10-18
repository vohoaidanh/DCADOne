// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Engine.CrossReferences;

namespace Dcad.Engine;

/// <summary>
/// Everything the Engine derives from one document snapshot (docs/03-architecture.md section 3;
/// docs/04-domain-model.md section 4). Never persisted. Computed lazily and cached per snapshot:
/// calling <see cref="For"/> again with the same document and catalog returns the same instance.
/// </summary>
public sealed class DerivedModel
{
    private static readonly ConditionalWeakTable<ProjectDocument, CacheEntry> Cache = new();

    private DerivedModel(NetSet nets, CrossReferenceSet crossReferences)
    {
        Nets = nets;
        CrossReferences = crossReferences;
    }

    public NetSet Nets { get; }

    public CrossReferenceSet CrossReferences { get; }

    /// <summary>
    /// Computes (or returns the cached) derived model of <paramref name="document"/>.
    /// <paramref name="enabledOptions"/> is the active configuration passed to <see cref="NetBuilder"/>
    /// (null = no filtering).
    /// </summary>
    public static DerivedModel For(ProjectDocument document, IPartCatalog catalog, IReadOnlySet<string>? enabledOptions = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (Cache.TryGetValue(document, out var entry)
            && ReferenceEquals(entry.Catalog, catalog)
            && SetsEqual(entry.EnabledOptions, enabledOptions))
        {
            return entry.Model;
        }

        var model = new DerivedModel(NetBuilder.Build(document, catalog, enabledOptions), CrossReferenceBuilder.Build(document, catalog));
        Cache.AddOrUpdate(document, new CacheEntry(catalog, enabledOptions, model));
        return model;
    }

    private static bool SetsEqual(IReadOnlySet<string>? a, IReadOnlySet<string>? b) =>
        a is null ? b is null : b is not null && a.SetEquals(b);

    private sealed record CacheEntry(IPartCatalog Catalog, IReadOnlySet<string>? EnabledOptions, DerivedModel Model);
}
