// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>
/// Removes a symbol from the project's own symbols (CORE-F4, LB-35). Refused while a project part maps it or a placed
/// symbol names it (<c>SYMBOL_IN_USE</c>): a drawing is never left without its symbol.
/// </summary>
public sealed record RemoveLocalSymbol(SymbolRef Id) : DocumentCommand
{
    public override string Description => $"Remove symbol {Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var subject = $"symbol:{Id}";
        if (!document.LocalSymbols.ContainsKey(Id))
        {
            return CommandResult.Failure("SYMBOL_NOT_FOUND", $"The project has no symbol {Id}.", subject);
        }

        if (UsedParts.UsedSymbols(document).Contains(Id))
        {
            return CommandResult.Failure("SYMBOL_IN_USE", $"{Id} is drawn by a part or a placed symbol of the project.", subject);
        }

        return CommandResult.Success(document with { LocalSymbols = document.LocalSymbols.Remove(Id) });
    }
}
