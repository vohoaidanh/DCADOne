// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// <see cref="SymbolResolver.Find"/> remembered for one document, for walks over many symbols: a mapped role builds a
/// new <see cref="SymbolDef"/> on each call, and all symbols of a role can share one.
/// </summary>
public sealed class SymbolLookup(ProjectDocument document, IPartCatalog catalog)
{
    private readonly Dictionary<(PartId Part, string Role), SymbolDef?> _found = [];

    public SymbolDef? Find(Part part, string role)
    {
        ArgumentNullException.ThrowIfNull(part);
        var key = (part.Id, role);
        if (!_found.TryGetValue(key, out var symbol))
        {
            symbol = SymbolResolver.Find(document, catalog, part, role);
            _found[key] = symbol;
        }

        return symbol;
    }

    /// <summary><see cref="SymbolResolver.ForInstance"/>, remembered by part and role.</summary>
    public SymbolDef? ForInstance(Part part, SymbolInstance instance) =>
        SymbolResolver.ForInstance(document, catalog, part, instance, Find);

    /// <summary><see cref="SymbolResolver.DrawnRole"/>, remembered by part and role.</summary>
    public string? DrawnRole(Part part, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance.Function is { } role && (instance.Symbol is null ? Find(part, role) : ForInstance(part, instance)) is not null ? role : null;
    }

    /// <summary><see cref="SymbolResolver.ShownPins(ProjectDocument, IPartCatalog, Part, Device, SymbolInstance)"/> through this lookup.</summary>
    public IReadOnlyList<LocalPinRef> ShownPins(Part part, Device device, SymbolInstance instance) =>
        SymbolResolver.ShownPins(ForInstance(part, instance), part, device, instance);
}
