// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Variants;

/// <summary>Removes a configuration.</summary>
public sealed record RemoveConfiguration(string Name) : DocumentCommand
{
    public override string Description => $"Remove configuration {Name}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Name}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Configurations.ContainsKey(Name)
            ? CommandResult.Success(document with { Configurations = document.Configurations.Remove(Name) })
            : CommandErrors.NotFound("Configuration", Name);
    }
}
