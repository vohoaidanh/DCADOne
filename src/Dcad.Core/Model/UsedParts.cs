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
            ids.UnionWith(DeviceParts.All(device));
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
    /// LB-35: the project's own parts nothing references (a template counts as used while a part derived from it is, and
    /// a derived part while its template is), and its own symbols that no project part maps and no placed symbol names.
    /// </summary>
    public static (IReadOnlyList<PartId> Parts, IReadOnlyList<SymbolRef> Symbols) Unused(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var used = new HashSet<PartId>(Referenced(document));
        foreach (var part in document.LocalParts.Values.Where(p => used.Contains(p.Id) && p.DerivedFrom is not null).ToList())
        {
            used.Add(part.DerivedFrom!.Value);
        }

        foreach (var part in document.LocalParts.Values.Where(p => p.DerivedFrom is { } t && used.Contains(t)))
        {
            used.Add(part.Id);
        }

        var parts = document.LocalParts.Keys.Where(id => !used.Contains(id)).Order().ToList();
        var kept = document.LocalParts.Values.Where(p => !parts.Contains(p.Id));
        var mapped = new HashSet<SymbolRef>(kept.SelectMany(p => SymbolResolver.References(document, InMemoryPartCatalog.Empty, p)));
        return (parts, [.. document.LocalSymbols.Keys.Where(id => !mapped.Contains(id)).Order()]);
    }

    /// <summary>The symbols the project's parts map or its placed symbols name (a symbol in use is never removed).</summary>
    public static IReadOnlySet<SymbolRef> UsedSymbols(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new HashSet<SymbolRef>(document.LocalParts.Values.SelectMany(p => SymbolResolver.References(document, InMemoryPartCatalog.Empty, p)));
    }

    /// <summary>
    /// Copies every referenced part that is neither local nor built in from <paramref name="catalog"/> into
    /// <see cref="ProjectDocument.LocalParts"/>, every library symbol a local or built-in part in use draws with into
    /// <see cref="ProjectDocument.LocalSymbols"/>, and (ADR 0023 §3) the function types of the parts and devices and the
    /// product groups of the parts, with the groups above them. Existing local copies are never replaced (updates are explicit).
    /// Returns <paramref name="document"/> itself when nothing was added.
    /// </summary>
    public static ProjectDocument Embed(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var local = document.LocalParts;
        foreach (var id in Referenced(document).Where(id => !document.LocalParts.ContainsKey(id)))
        {
            if (catalog.TryGetPart(id, out var part))
            {
                local = local.Add(id, part);
            }
        }

        var symbols = document.LocalSymbols;
        // A device with no part is drawn by its blocks' symbols (ADR 0023 §3).
        var ownTypes = document.Devices.Values.Where(d => d.Parts.Count == 0).SelectMany(d => d.Functions.Values.Select(f => f.Type)).ToHashSet();
        foreach (var id in ownTypes.Select(t => SymbolResolver.SymbolOf(document, catalog, new PartFunction { Id = string.Empty, Type = t })).OfType<SymbolRef>())
        {
            if (!symbols.ContainsKey(id) && catalog.TryGetSymbol(id, out var symbol))
            {
                symbols = symbols.Add(id, symbol);
            }
        }

        foreach (var part in local.Values)
        {
            // This runs after every command: a part whose symbols are all here needs no maps built.
            var references = SymbolResolver.References(document, catalog, part).ToList();
            if (references.All(symbols.ContainsKey))
            {
                continue;
            }

            foreach (var id in references)
            {
                if (!symbols.ContainsKey(id) && catalog.TryGetSymbol(id, out var symbol))
                {
                    symbols = symbols.Add(id, symbol);
                }
            }
        }

        var types = document.LocalFunctionTypes;
        var typeIds = new HashSet<FunctionTypeId>(local.Values.SelectMany(p => PartFunctions.Of(document, catalog, p).Select(f => f.Type)));
        typeIds.UnionWith(document.Devices.Values.SelectMany(d => d.Functions.Values.Select(f => f.Type)));
        foreach (var id in typeIds.Where(id => !types.ContainsKey(id)))
        {
            if (catalog.FunctionTypes.FirstOrDefault(t => t.Id == id) is { } type)
            {
                types = types.Add(id, type);
            }
        }

        var groups = document.LocalProductGroups;
        foreach (var group in local.Values.Select(p => p.Group).Distinct().SelectMany(g => ProductGroups.Path(catalog, g)))
        {
            if (!groups.ContainsKey(group.Id))
            {
                groups = groups.Add(group.Id, group);
            }
        }

        return ReferenceEquals(local, document.LocalParts) && ReferenceEquals(symbols, document.LocalSymbols)
               && ReferenceEquals(types, document.LocalFunctionTypes) && ReferenceEquals(groups, document.LocalProductGroups)
            ? document
            : document with { LocalParts = local, LocalSymbols = symbols, LocalFunctionTypes = types, LocalProductGroups = groups };
    }

    private static void AddIfSet(SortedSet<PartId> ids, PartId? id)
    {
        if (id is { } value)
        {
            ids.Add(value);
        }
    }
}
