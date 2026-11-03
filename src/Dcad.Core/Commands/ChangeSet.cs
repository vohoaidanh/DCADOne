// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>What changed between two snapshots, per entity collection, so views can update incrementally.</summary>
public sealed record ChangeSet
{
    public required EntityChanges<DeviceId> Devices { get; init; }

    public required EntityChanges<WireId> Wires { get; init; }

    public required EntityChanges<CableId> Cables { get; init; }

    public required EntityChanges<NetworkId> Networks { get; init; }

    public required EntityChanges<SheetId> Sheets { get; init; }

    public required EntityChanges<HarnessId> Harnesses { get; init; }

    public required EntityChanges<TopologyId> Topologies { get; init; }

    public required EntityChanges<PartId> LocalParts { get; init; }

    public required EntityChanges<SymbolRef> LocalSymbols { get; init; }

    /// <summary>Meta, settings, locations, colors, templates, options, configurations or revisions changed.</summary>
    public required bool ProjectChanged { get; init; }

    public bool IsEmpty =>
        !ProjectChanged && Devices.IsEmpty && Wires.IsEmpty && Cables.IsEmpty && Networks.IsEmpty
        && Sheets.IsEmpty && Harnesses.IsEmpty && Topologies.IsEmpty && LocalParts.IsEmpty && LocalSymbols.IsEmpty;

    public static ChangeSet Compute(ProjectDocument before, ProjectDocument after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return new ChangeSet
        {
            Devices = EntityChanges<DeviceId>.Compute(before.Devices, after.Devices),
            Wires = EntityChanges<WireId>.Compute(before.Wires, after.Wires),
            Cables = EntityChanges<CableId>.Compute(before.Cables, after.Cables),
            Networks = EntityChanges<NetworkId>.Compute(before.Networks, after.Networks),
            Sheets = EntityChanges<SheetId>.Compute(before.Sheets, after.Sheets),
            Harnesses = EntityChanges<HarnessId>.Compute(before.Harnesses, after.Harnesses),
            Topologies = EntityChanges<TopologyId>.Compute(before.Topologies, after.Topologies),
            LocalParts = EntityChanges<PartId>.Compute(before.LocalParts, after.LocalParts),
            LocalSymbols = EntityChanges<SymbolRef>.Compute(before.LocalSymbols, after.LocalSymbols),
            ProjectChanged = !Equals(before.Meta, after.Meta) || !Equals(before.Settings, after.Settings)
                || !Equals(before.Locations, after.Locations) || !Equals(before.ColorTable, after.ColorTable)
                || !Equals(before.SheetTemplates, after.SheetTemplates) || !Equals(before.Options, after.Options)
                || !Equals(before.Configurations, after.Configurations) || !Equals(before.Revisions, after.Revisions)
                || !Equals(before.ExtFiles, after.ExtFiles),
        };
    }
}
