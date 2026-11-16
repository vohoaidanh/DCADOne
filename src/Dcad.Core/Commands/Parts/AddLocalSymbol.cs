// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Parts;

/// <summary>
/// Adds or replaces a symbol in the project's own symbols (CORE-F4, pulled forward by CR-14): the component editor saves
/// a part to the project together with the symbol it drew, in one <see cref="Transaction"/> (the symbol first).
/// </summary>
public sealed record AddLocalSymbol(LibrarySymbol Symbol) : DocumentCommand
{
    public override string Description => $"Add symbol {Symbol.Id}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Symbol.Id}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (SymbolValidator.Validate(Symbol) is { Count: > 0 } errors)
        {
            return CommandResult.Failure("SYMBOL_INVALID", errors[0].Message, $"symbol:{Symbol.Id}");
        }

        return CommandResult.Success(document with { LocalSymbols = document.LocalSymbols.SetItem(Symbol.Id, Symbol) });
    }
}
