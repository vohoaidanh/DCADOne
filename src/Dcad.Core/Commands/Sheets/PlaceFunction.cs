// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// ADR 0023 §3: places a symbol that draws a function of its device, first giving a device with no part that function
/// (<paramref name="NewFunction"/>, under the symbol's function id) - one step.
/// </summary>
public sealed record PlaceFunction(SheetId SheetId, SymbolInstance Symbol, DeviceFunction? NewFunction = null) : DocumentCommand
{
    public override string Description => "Place symbol";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Symbol);
        if (NewFunction is not null)
        {
            if (Symbol.Function is not { } id)
            {
                return CommandResult.Failure("SYMBOL_FUNCTION_NONE", "A symbol that adds a function names it.", $"symbol:{Symbol.Id}");
            }

            var added = new AddFunction(Symbol.DeviceId, id, NewFunction).Execute(document, context);
            if (!added.Succeeded)
            {
                return added;
            }

            document = added.Document;
        }

        return new PlaceSymbol(SheetId, Symbol).Execute(document, context);
    }
}
