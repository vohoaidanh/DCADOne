// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Model;

namespace Dcad.IO.Project;

/// <summary>Which plugins own data in a document (ADR 0013: reported as "data from plugin X").</summary>
internal static class ExtensionInventory
{
    public static IReadOnlyList<string> PluginIds(ProjectDocument document)
    {
        var maps = new List<ValueDictionary<string, string>>();
        foreach (var device in document.Devices.Values)
        {
            maps.Add(device.Ext);
            maps.AddRange(device.HarnessConnectors.Values.Select(c => c.Ext));
        }

        maps.AddRange(document.Wires.Values.Select(w => w.Ext));
        maps.AddRange(document.Cables.Values.Select(c => c.Ext));
        maps.AddRange(document.Networks.Values.Select(n => n.Ext));
        foreach (var sheet in document.Sheets.Values)
        {
            maps.Add(sheet.Ext);
            maps.AddRange(sheet.Symbols.Values.Select(s => s.Ext));
        }

        maps.AddRange(document.Harnesses.Values.Select(h => h.Ext));
        foreach (var topology in document.Topologies.Values)
        {
            maps.AddRange(topology.Nodes.Values.Select(n => n.Ext));
            maps.AddRange(topology.Segments.Values.Select(s => s.Ext));
        }

        maps.AddRange(document.LocalParts.Values.Select(p => p.Ext));
        return maps.SelectMany(m => m.Keys).Where(k => !ExtensionKeys.IsAppOwned(k)).Select(ExtensionKeys.PluginIdOf)
            .Concat(document.ExtFiles.Keys.Select(ExtensionKeys.PluginIdOfFile))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
