// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>Adds or updates a part in the project's local parts dictionary (CR-07, Step S2).</summary>
public sealed record AddLocalPart(Part Part) : DocumentCommand
{
    public override string Description => $"Add part {Part.Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Part.Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        return CommandResult.Success(document with
        {
            LocalParts = document.LocalParts.SetItem(Part.Id, Part),
        });
    }
}

