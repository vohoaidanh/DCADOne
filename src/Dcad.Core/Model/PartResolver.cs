// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>Resolves part ids: project-local parts, then the library catalog.</summary>
public static class PartResolver
{
    public static bool TryResolve(ProjectDocument document, IPartCatalog catalog, PartId id, [NotNullWhen(true)] out Part? part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return document.LocalParts.TryGetValue(id, out part) || catalog.TryGetPart(id, out part);
    }
}
