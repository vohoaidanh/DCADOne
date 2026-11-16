// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Wires;

/// <summary>
/// Applies new wire numbers computed by Dcad.Engine.Numbering.WireNumberer (Dcad.Core cannot depend on
/// Dcad.Engine, so numbering is proposed by the caller and only applied here).
/// </summary>
public sealed record RenumberWires(ValueDictionary<WireId, string> Numbers) : DocumentCommand
{
    public override string Description => $"Renumber {Numbers.Count} wire(s)";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Numbers.Count}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        var wires = document.Wires;
        var renumbered = new List<KeyValuePair<WireId, Wire>>(Numbers.Count);
        foreach (var (id, number) in Numbers)
        {
            if (!wires.TryGetValue(id, out var wire))
            {
                return CommandErrors.NotFound("Wire", id);
            }

            if (wire.NumberLocked)
            {
                return CommandResult.Failure("WIRE_NUMBER_LOCKED", $"Wire '{id}' is locked and cannot be renumbered.", $"wire:{id}");
            }

            renumbered.Add(KeyValuePair.Create(id, wire with { Number = number }));
        }

        return CommandResult.Success(document with { Wires = wires.SetItems(renumbered) });
    }
}
