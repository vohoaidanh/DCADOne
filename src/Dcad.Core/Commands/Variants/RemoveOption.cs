// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Core.Variants;

namespace Dcad.Core.Commands.Variants;

/// <summary>Removes an option that no variant expression uses; it is also removed from configurations.</summary>
public sealed record RemoveOption(string Code) : DocumentCommand
{
    public override string Description => $"Remove option {Code}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Code}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Options.ContainsKey(Code))
        {
            return CommandErrors.NotFound("Option", Code);
        }

        var expressions = document.Devices.Values.Select(d => d.VariantExpr)
            .Concat(document.Wires.Values.Select(w => w.VariantExpr))
            .Concat(document.Cables.Values.Select(c => c.VariantExpr))
            .Concat(document.Harnesses.Values.Select(h => h.VariantExpr));
        if (expressions.Any(e => VariantExpression.TryParse(e, out var parsed, out _) && parsed.ReferencedCodes.Contains(Code)))
        {
            return CommandResult.Failure("OPTION_IN_USE", $"Option '{Code}' is used by variant expressions.", $"option:{Code}");
        }

        return CommandResult.Success(document with
        {
            Options = document.Options.Remove(Code),
            Configurations = document.Configurations.UpdateAll(c => c with { OptionCodes = c.OptionCodes.Remove(Code) }),
        });
    }
}
