// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Variants;

/// <summary>Sets (or clears, with null/blank) the variant expression of a device, wire, cable or harness.</summary>
public sealed record SetVariantExpr(EntityRef Target, string? Expression) : DocumentCommand
{
    public override string Description => "Set variant expression";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Target.Sub is not null)
        {
            return CommandResult.Failure("VARIANT_TARGET_UNSUPPORTED", $"{Target} is a part of an entity and has no variant expression.", Target.ToString());
        }

        var expression = string.IsNullOrWhiteSpace(Expression) ? null : Expression.Trim();
        switch (Target.Kind)
        {
            case EntityKind.Device when document.Devices.TryGetValue(new DeviceId(Target.Id), out var device):
                return CommandResult.Success(document with { Devices = document.Devices.SetItem(device.Id, device with { VariantExpr = expression }) });
            case EntityKind.Wire when document.Wires.TryGetValue(new WireId(Target.Id), out var wire):
                return CommandResult.Success(document with { Wires = document.Wires.SetItem(wire.Id, wire with { VariantExpr = expression }) });
            case EntityKind.Cable when document.Cables.TryGetValue(new CableId(Target.Id), out var cable):
                return CommandResult.Success(document with { Cables = document.Cables.SetItem(cable.Id, cable with { VariantExpr = expression }) });
            case EntityKind.Harness when document.Harnesses.TryGetValue(new HarnessId(Target.Id), out var harness):
                return CommandResult.Success(document with { Harnesses = document.Harnesses.SetItem(harness.Id, harness with { VariantExpr = expression }) });
            case EntityKind.Device or EntityKind.Wire or EntityKind.Cable or EntityKind.Harness:
                return CommandResult.Failure("ENTITY_NOT_FOUND", $"{Target} does not exist.", Target.ToString());
            default:
                return CommandResult.Failure("VARIANT_TARGET_UNSUPPORTED", $"{Target.Kind} entities have no variant expression.", Target.ToString());
        }
    }
}
