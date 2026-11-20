// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// CR-19: how one text of a placed symbol differs from its default - shown or hidden, moved, turned. Null, or a text that
/// differs in nothing, takes the field back to its default.
/// </summary>
public sealed record SetSymbolText(SheetId SheetId, SymbolInstanceId SymbolId, string Field, SymbolText? Text) : DocumentCommand
{
    public override string Description => $"Set the text {Field}";

    public override IReadOnlyList<string> DescriptionArguments => [Field];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrWhiteSpace(Field))
        {
            return CommandResult.Failure("SYMBOL_TEXT_FIELD_EMPTY", "A symbol text needs a field.", $"symbol:{SymbolId}");
        }

        if (Text?.Style is { IsValid: false })
        {
            return CommandResult.Failure("SYMBOL_TEXT_HEIGHT_INVALID", $"A text is {TextStyle.MinHeightMm}…{TextStyle.MaxHeightMm} mm high.", $"symbol:{SymbolId}");
        }

        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        if (!sheet.Symbols.TryGetValue(SymbolId, out var symbol))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        var texts = Text is null || Text.IsDefault ? symbol.Texts.Remove(Field) : symbol.Texts.SetItem(Field, Text);
        var symbols = sheet.Symbols.SetItem(SymbolId, symbol with { Texts = texts });
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { Symbols = symbols }) });
    }
}
