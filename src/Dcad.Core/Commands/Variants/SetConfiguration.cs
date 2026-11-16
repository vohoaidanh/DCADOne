// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Variants;

/// <summary>Adds or replaces a configuration.</summary>
public sealed record SetConfiguration(VariantConfiguration Configuration) : DocumentCommand
{
    public override string Description => $"Set configuration {Configuration.Name}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Configuration.Name}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CommandResult.Success(document with { Configurations = document.Configurations.SetItem(Configuration.Name, Configuration) });
    }
}
