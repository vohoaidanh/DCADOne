// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Variants;

namespace Dcad.Engine.Connectivity;

/// <summary>
/// Builds nets by union-find over wires and part internal links (docs/06-harness-engine.md section 1).
/// Deterministic: same document (and catalog content) always yields the same nets and ids. Every pin is
/// indexed to a dense int once; union-find and grouping then run on plain int arrays (not PinRef-keyed
/// dictionaries) to stay inside the 50k-pin / 20 ms budget - hashing a Guid+string key repeatedly across
/// hundreds of thousands of union/find steps measured far over budget.
/// </summary>
public static class NetBuilder
{
    /// <summary>
    /// Builds all nets of <paramref name="document"/>. <paramref name="enabledOptions"/> is the active
    /// configuration (null = no filtering: every wire and device is considered present).
    /// </summary>
    public static NetSet Build(ProjectDocument document, IPartCatalog catalog, IReadOnlySet<string>? enabledOptions = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);

        var partCache = new Dictionary<PartId, Part?>();
        var pinDefCache = new Dictionary<(PartId Part, LocalPinRef Pin), PinDef?>();
        var index = new PinIndex();
        var wiresByPin = new Dictionary<int, List<WireId>>();
        var edgesA = new List<int>();
        var edgesB = new List<int>();

        // Many wires/devices share the same few expressions; parse and evaluate each distinct one once
        // per build (measured ~9 ms for 7,000 conditioned entities without this).
        var presence = new Dictionary<string, bool>(StringComparer.Ordinal);
        bool IsPresent(string? variantExpr)
        {
            if (enabledOptions is null || string.IsNullOrWhiteSpace(variantExpr))
            {
                return true;
            }

            if (!presence.TryGetValue(variantExpr, out var present))
            {
                present = VariantExpression.IsPresent(variantExpr, enabledOptions);
                presence.Add(variantExpr, present);
            }

            return present;
        }

        foreach (var wire in document.Wires.Values)
        {
            if (!IsPresent(wire.VariantExpr))
            {
                continue;
            }

            var a = index.IndexOf(wire.A);
            var b = index.IndexOf(wire.B);
            edgesA.Add(a);
            edgesB.Add(b);
            AddWire(wiresByPin, a, wire.Id);
            AddWire(wiresByPin, b, wire.Id);
        }

        foreach (var device in document.Devices.Values)
        {
            if (!IsPresent(device.VariantExpr) || ResolvePart(document, catalog, device, partCache) is not { } part)
            {
                continue;
            }

            foreach (var link in DevicePins.Links(document, catalog, device, part))
            {
                if (link.Kind == InternalLinkKind.Short)
                {
                    edgesA.Add(index.IndexOf(new PinRef(device.Id, link.A)));
                    edgesB.Add(index.IndexOf(new PinRef(device.Id, link.B)));
                }
            }
        }

        var union = new UnionFind(index.Count);
        for (var i = 0; i < edgesA.Count; i++)
        {
            union.Union(edgesA[i], edgesB[i]);
        }

        var groups = new Dictionary<int, List<int>>();
        for (var i = 0; i < index.Count; i++)
        {
            var root = union.Find(i);
            if (!groups.TryGetValue(root, out var members))
            {
                groups[root] = members = [];
            }

            members.Add(i);
        }

        var labelsByWire = BuildLabelsByWire(document);
        var pending = new List<(NetId Id, List<PinRef> Members, List<WireId> Wires, string? SignalName, bool Conflict)>();
        var wireSet = new HashSet<WireId>();
        var groupMembers = new List<PinRef>();
        foreach (var indices in groups.Values)
        {
            groupMembers.Clear();
            foreach (var i in indices)
            {
                groupMembers.Add(index.PinAt(i));
            }

            groupMembers.Sort();

            wireSet.Clear();
            foreach (var i in indices)
            {
                if (wiresByPin.TryGetValue(i, out var list))
                {
                    foreach (var wire in list)
                    {
                        wireSet.Add(wire);
                    }
                }
            }

            if (wireSet.Count == 0)
            {
                continue;
            }

            var wireIds = new List<WireId>(wireSet);
            wireIds.Sort();

            var (signal, conflict) = ResolveSignalName(document, catalog, groupMembers, wireIds, labelsByWire, partCache, pinDefCache);
            pending.Add((ComputeNetId(groupMembers), [.. groupMembers], wireIds, signal, conflict));
        }

        return NetSet.Create(Finalize(pending));
    }

    private static void AddWire(Dictionary<int, List<WireId>> wiresByPin, int pin, WireId wire)
    {
        if (!wiresByPin.TryGetValue(pin, out var list))
        {
            wiresByPin[pin] = list = [];
        }

        list.Add(wire);
    }

    /// <summary>Caches part resolution per part id: many devices/pins typically share a handful of parts. A device with no part reads its own body.</summary>
    private static Part? ResolvePart(ProjectDocument document, IPartCatalog catalog, Device device, Dictionary<PartId, Part?> cache)
    {
        if (DeviceParts.MainId(device) is not { } partId)
        {
            // A device with no part has the body of its functions (ADR 0023 §3), its own per device.
            return DeviceParts.TryBody(document, catalog, device, out var body) ? body : null;
        }

        if (cache.TryGetValue(partId, out var cached))
        {
            return cached;
        }

        PartResolver.TryResolve(document, catalog, partId, out var part);
        cache[partId] = part;
        return part;
    }

    private static PinDef? FindPinDef(Part part, LocalPinRef pin, Dictionary<(PartId Part, LocalPinRef Pin), PinDef?> cache)
    {
        var key = (part.Id, pin);
        if (cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var def = PartPins.FindPinDef(part, pin);
        cache[key] = def;
        return def;
    }

    /// <summary>One pass over all sheets, built once per Build call instead of per net.</summary>
    private static Dictionary<WireId, List<string>> BuildLabelsByWire(ProjectDocument document)
    {
        var result = new Dictionary<WireId, List<string>>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var label in sheet.Labels.Values)
            {
                if (label.AttachedWireId is not { } wireId)
                {
                    continue;
                }

                var name = label.SignalName.Trim();
                if (name.Length == 0)
                {
                    continue;
                }

                if (!result.TryGetValue(wireId, out var names))
                {
                    result[wireId] = names = [];
                }

                names.Add(name);
            }
        }

        return result;
    }

    private static (string? Signal, bool Conflict) ResolveSignalName(
        ProjectDocument document, IPartCatalog catalog, List<PinRef> members, List<WireId> wireIds, Dictionary<WireId, List<string>> labelsByWire,
        Dictionary<PartId, Part?> partCache, Dictionary<(PartId Part, LocalPinRef Pin), PinDef?> pinDefCache)
    {
        string? minExplicit = null;
        var explicitConflict = false;
        foreach (var id in wireIds)
        {
            var raw = document.Wires[id].SignalName;
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var name = raw.Trim();
            if (minExplicit is null)
            {
                minExplicit = name;
            }
            else if (!string.Equals(minExplicit, name, StringComparison.Ordinal))
            {
                explicitConflict = true;
                if (string.CompareOrdinal(name, minExplicit) < 0)
                {
                    minExplicit = name;
                }
            }
        }

        if (minExplicit is not null)
        {
            return (minExplicit, explicitConflict);
        }

        string? minLabel = null;
        foreach (var id in wireIds)
        {
            if (!labelsByWire.TryGetValue(id, out var names))
            {
                continue;
            }

            foreach (var name in names)
            {
                if (minLabel is null || string.CompareOrdinal(name, minLabel) < 0)
                {
                    minLabel = name;
                }
            }
        }

        if (minLabel is not null)
        {
            return (minLabel, false);
        }

        string? minPinName = null;
        foreach (var pin in members)
        {
            if (!document.Devices.TryGetValue(pin.Device, out var device)
                || ResolvePart(document, catalog, device, partCache) is not { } part)
            {
                continue;
            }

            var def = FindPinDef(part, pin.Local, pinDefCache);
            if (def is not { Role: PinRole.Power or PinRole.Ground } || string.IsNullOrWhiteSpace(def.Name))
            {
                continue;
            }

            var name = def.Name.Trim();
            if (minPinName is null || string.CompareOrdinal(name, minPinName) < 0)
            {
                minPinName = name;
            }
        }

        return (minPinName, false);
    }

    private static IEnumerable<Net> Finalize(List<(NetId Id, List<PinRef> Members, List<WireId> Wires, string? SignalName, bool Conflict)> pending)
    {
        var fallbackOrder = pending.Where(p => p.SignalName is null).OrderBy(p => p.Id.Value, StringComparer.Ordinal).ToList();
        var fallbackNames = new Dictionary<NetId, string>();
        for (var i = 0; i < fallbackOrder.Count; i++)
        {
            fallbackNames[fallbackOrder[i].Id] = $"N{i + 1}";
        }

        foreach (var entry in pending)
        {
            yield return new Net
            {
                Id = entry.Id,
                Members = ValueList.From(entry.Members),
                WireIds = ValueList.From(entry.Wires),
                SignalName = entry.SignalName ?? fallbackNames[entry.Id],
                SignalConflict = entry.Conflict,
            };
        }
    }

    /// <summary>
    /// Stable across runs: a 64-bit FNV-1a-style hash of the sorted member keys. Not cryptographic
    /// (only run-to-run stability is required); SHA-256 measured ~4 microseconds per call, too slow
    /// for the 50k-pin / 20 ms budget when a document has many nets.
    /// </summary>
    private static NetId ComputeNetId(List<PinRef> sortedMembers)
    {
        const ulong Prime = 1099511628211UL;
        var hash = 14695981039346656037UL;
        for (var i = 0; i < sortedMembers.Count; i++)
        {
            if (i > 0)
            {
                hash = (hash ^ '|') * Prime;
            }

            foreach (var c in sortedMembers[i].ToString())
            {
                hash = (hash ^ c) * Prime;
            }
        }

        return new NetId(hash.ToString("x16", CultureInfo.InvariantCulture));
    }

    /// <summary>Maps each distinct PinRef encountered to a dense int (get-or-add), with the reverse lookup.</summary>
    private sealed class PinIndex
    {
        private readonly Dictionary<PinRef, int> _index = [];
        private readonly List<PinRef> _pins = [];

        public int Count => _pins.Count;

        public int IndexOf(PinRef pin)
        {
            if (_index.TryGetValue(pin, out var i))
            {
                return i;
            }

            i = _pins.Count;
            _index[pin] = i;
            _pins.Add(pin);
            return i;
        }

        public PinRef PinAt(int index) => _pins[index];
    }

    /// <summary>Plain array-backed union-find (path compression + union by rank); no key hashing in the hot path.</summary>
    private sealed class UnionFind(int count)
    {
        private readonly int[] _parent = CreateIdentity(count);
        private readonly byte[] _rank = new byte[count];

        private static int[] CreateIdentity(int count)
        {
            var parent = new int[count];
            for (var i = 0; i < count; i++)
            {
                parent[i] = i;
            }

            return parent;
        }

        public int Find(int x)
        {
            var root = x;
            while (_parent[root] != root)
            {
                root = _parent[root];
            }

            while (_parent[x] != root)
            {
                var next = _parent[x];
                _parent[x] = root;
                x = next;
            }

            return root;
        }

        public void Union(int a, int b)
        {
            var rootA = Find(a);
            var rootB = Find(b);
            if (rootA == rootB)
            {
                return;
            }

            if (_rank[rootA] < _rank[rootB])
            {
                (rootA, rootB) = (rootB, rootA);
            }

            _parent[rootB] = rootA;
            if (_rank[rootA] == _rank[rootB])
            {
                _rank[rootA]++;
            }
        }
    }
}
