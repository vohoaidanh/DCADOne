// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Variants;

/// <summary>Adds a variant option code.</summary>
public sealed record AddOption(VariantOption Option) : DocumentCommand
{
    public override string Description => $"Add option {Option.Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Option.Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Options.ContainsKey(Option.Code)
            ? CommandErrors.AlreadyExists("Option", Option.Code)
            : CommandResult.Success(document with { Options = document.Options.Add(Option.Code, Option) });
    }
}
