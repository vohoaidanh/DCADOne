// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>Parts a document refers to, and their embedding, with the library symbols they use, into the project (ADR 0012, ADR 0018).</summary>
public static class UsedParts
{
    /// <summary>Every part id referenced by devices, connectors, cavities, wires, cables and topologies, sorted.</summary>
    public static IReadOnlyCollection<PartId> Referenced(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var ids = new SortedSet<PartId>();
        foreach (var device in document.Devices.Values)
        {
            ids.Add(device.PartId);
            foreach (var connector in device.HarnessConnectors.Values)
            {
                AddIfSet(ids, connector.HousingPartId);
                foreach (var cavity in connector.Cavities.Values)
                {
                    AddIfSet(ids, cavity.TerminalPartId);
                    AddIfSet(ids, cavity.SealPartId);
                }
            }
        }

        foreach (var wire in document.Wires.Values)
        {
            AddIfSet(ids, wire.WireTypePartId);
        }

        foreach (var cable in document.Cables.Values)
        {
            ids.Add(cable.CablePartId);
        }

        foreach (var topology in document.Topologies.Values)
        {
            foreach (var node in topology.Nodes.Values)
            {
                AddIfSet(ids, node.PartId);
            }

            foreach (var protection in topology.Segments.Values.SelectMany(s => s.Protections))
            {
                AddIfSet(ids, protection.PartId);
            }
        }

        return ids;
    }

    /// <summary>
    /// Copies every referenced part that is neither local nor built in from <paramref name="catalog"/> into
    /// <see cref="ProjectDocument.LocalParts"/>, and every library symbol a local part maps to into
    /// <see cref="ProjectDocument.LocalSymbols"/>. Existing local copies are never replaced (updates are explicit).
    /// Returns <paramref name="document"/> itself when nothing was added.
    /// </summary>
    public static ProjectDocument Embed(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var local = document.LocalParts;
        foreach (var id in Referenced(document))
        {
            if (!local.ContainsKey(id) && !BuiltInParts.Catalog.TryGetPart(id, out _) && catalog.TryGetPart(id, out var part))
            {
                local = local.Add(id, part);
            }
        }

        var symbols = document.LocalSymbols;
        foreach (var id in local.Values.SelectMany(p => p.SymbolMaps).Select(m => m.Symbol))
        {
            if (!symbols.ContainsKey(id) && catalog.TryGetSymbol(id, out var symbol))
            {
                symbols = symbols.Add(id, symbol);
            }
        }

        return ReferenceEquals(local, document.LocalParts) && ReferenceEquals(symbols, document.LocalSymbols)
            ? document
            : document with { LocalParts = local, LocalSymbols = symbols };
    }

    private static void AddIfSet(SortedSet<PartId> ids, PartId? id)
    {
        if (id is { } value)
        {
            ids.Add(value);
        }
    }
}
