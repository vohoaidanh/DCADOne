// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>
/// Replaces the project's copy of a symbol (CORE-F4, LB-30): the update from the library writes the newer revision. The
/// symbol must be in the project (<c>SYMBOL_NOT_FOUND</c>) and valid; maps it breaks are caught by the validator.
/// </summary>
public sealed record UpdateLocalSymbol(LibrarySymbol Symbol) : DocumentCommand
{
    public override string Description => $"Update symbol {Symbol.Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Symbol.Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var subject = $"symbol:{Symbol.Id}";
        if (!document.LocalSymbols.ContainsKey(Symbol.Id))
        {
            return CommandResult.Failure("SYMBOL_NOT_FOUND", $"The project has no symbol {Symbol.Id}.", subject);
        }

        if (SymbolValidator.Validate(Symbol) is { Count: > 0 } errors)
        {
            return CommandResult.Failure("SYMBOL_INVALID", errors[0].Message, subject);
        }

        return CommandResult.Success(document with { LocalSymbols = document.LocalSymbols.SetItem(Symbol.Id, Symbol) });
    }
}
