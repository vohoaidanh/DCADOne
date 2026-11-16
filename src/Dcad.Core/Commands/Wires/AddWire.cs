// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Wires;

/// <summary>Adds a wire between two pins.</summary>
public sealed record AddWire(Wire Wire) : DocumentCommand
{
    public override string Description => $"Add wire {Wire.Number}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Wire.Number}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Wires.ContainsKey(Wire.Id)
            ? CommandErrors.AlreadyExists("Wire", Wire.Id)
            : CommandResult.Success(document with { Wires = document.Wires.Add(Wire.Id, Wire) });
    }
}
