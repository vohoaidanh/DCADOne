// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A part catalog backed by a dictionary.</summary>
public sealed class InMemoryPartCatalog : IPartCatalog
{
    private readonly ValueDictionary<PartId, Part> _parts;

    /// <summary>Creates the catalog; throws on duplicate part ids.</summary>
    public InMemoryPartCatalog(IEnumerable<Part> parts) => _parts = ValueDictionary.FromValues(parts, p => p.Id);

    public static InMemoryPartCatalog Empty { get; } = new([]);

    public IEnumerable<Part> Parts => _parts.Values;

    public bool TryGetPart(PartId id, [NotNullWhen(true)] out Part? part) => _parts.TryGetValue(id, out part);
}
