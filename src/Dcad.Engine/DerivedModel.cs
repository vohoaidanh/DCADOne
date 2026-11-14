// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Engine.CrossReferences;

namespace Dcad.Engine;

/// <summary>
/// Everything the Engine derives from one document snapshot (docs/03-architecture.md section 3;
/// docs/04-domain-model.md section 4). Never persisted. Computed lazily and cached per snapshot:
/// calling <see cref="For"/> again with the same document, catalog and options returns the same instance. Each snapshot
/// keeps the models of its few most recent option sets (switching between vehicle configurations does not recompute
/// the nets every time) and shares one set of cross-references between them, since those do not depend on options.
/// </summary>
public sealed class DerivedModel
{
    /// <summary>How many option sets (vehicle configurations) are kept per document snapshot.</summary>
    public const int ConfigurationsPerDocument = 4;

    private static readonly ConditionalWeakTable<ProjectDocument, DocumentCache> Cache = new();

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
    /// (null = no filtering); it is copied, so changing the caller's set later does not affect the cache.
    /// </summary>
    public static DerivedModel For(ProjectDocument document, IPartCatalog catalog, IReadOnlySet<string>? enabledOptions = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return Cache.GetValue(document, _ => new DocumentCache()).Get(document, catalog, enabledOptions);
    }

    /// <summary>The models of one document snapshot, most recently used first. Locked per document, so two threads
    /// asking for the same model compute it once.</summary>
    private sealed class DocumentCache
    {
        private readonly Lock _lock = new();
        private readonly List<Entry> _entries = [];
        private (object Catalog, CrossReferenceSet CrossReferences)? _crossReferences;

        public DerivedModel Get(ProjectDocument document, IPartCatalog catalog, IReadOnlySet<string>? enabledOptions)
        {
            lock (_lock)
            {
                // The revision is read once, before building: a content swap meanwhile leaves this entry stale, not wrong.
                var revision = catalog.Revision;
                var index = _entries.FindIndex(e => ReferenceEquals(e.Catalog, revision) && SetsEqual(e.EnabledOptions, enabledOptions));
                if (index >= 0)
                {
                    var hit = _entries[index];
                    _entries.RemoveAt(index);
                    _entries.Insert(0, hit);
                    return hit.Model;
                }

                if (_crossReferences is not { } shared || !ReferenceEquals(shared.Catalog, revision))
                {
                    shared = (revision, CrossReferenceBuilder.Build(document, catalog));
                    _crossReferences = shared;
                }

                // Option codes are ordinal keys (ProjectDocument.Options), so the copy compares them ordinally too.
                var options = enabledOptions?.ToFrozenSet(StringComparer.Ordinal);
                var model = new DerivedModel(NetBuilder.Build(document, catalog, options), shared.CrossReferences);
                _entries.Insert(0, new Entry(revision, options, model));
                if (_entries.Count > ConfigurationsPerDocument)
                {
                    _entries.RemoveAt(_entries.Count - 1);
                }

                return model;
            }
        }

        private static bool SetsEqual(IReadOnlySet<string>? cached, IReadOnlySet<string>? requested) =>
            cached is null ? requested is null : requested is not null && cached.SetEquals(requested);

        private sealed record Entry(object Catalog, IReadOnlySet<string>? EnabledOptions, DerivedModel Model);
    }
}
