// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Wires;

/// <summary>Replaces a wire; drawings anchored to an end that moved are removed.</summary>
public sealed record UpdateWire(Wire Wire) : DocumentCommand
{
    public override string Description => $"Edit wire {Wire.Number}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Wire.Number}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Wires.TryGetValue(Wire.Id, out var old))
        {
            return CommandErrors.NotFound("Wire", Wire.Id);
        }

        var result = document with { Wires = document.Wires.SetItem(Wire.Id, Wire) };
        foreach (var end in new[] { WireEnd.A, WireEnd.B }.Where(e => old.End(e) != Wire.End(e)))
        {
            result = DocumentEdits.RemoveGraphicsAtPin(result, Wire.Id, old.End(end));
        }

        return CommandResult.Success(result);
    }
}
