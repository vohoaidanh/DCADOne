// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// ADR 0023 (same tag = same device), MD-03: a placed symbol of a device with no part joins <see cref="Target"/>, another
/// device with no part, and takes its function along (EPLAN: a contact given the tag of a coil is that relay's contact). The
/// function keeps its type, values, signal, load and notes under a free id of the target; its pins keep their names, with a
/// counter when the target uses one (<c>13.2</c>), and what is on them moves as in <see cref="JoinSymbolToDevice"/>. The old
/// device loses the function and goes when nothing is left on it. A device with a part joins through its part's free
/// pieces (<see cref="JoinSymbolToDevice"/>) instead.
/// </summary>
public sealed record JoinFunctionToDevice(SheetId SheetId, SymbolInstanceId SymbolId, DeviceId Target) : DocumentCommand
{
    public override string Description => "Join symbol to device";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet) || !sheet.Symbols.TryGetValue(SymbolId, out var symbol))
        {
            return CommandErrors.NotFound("Symbol", SymbolId);
        }

        if (!document.Devices.TryGetValue(Target, out var target) || !document.Devices.TryGetValue(symbol.DeviceId, out var source))
        {
            return CommandErrors.NotFound("Device", Target);
        }

        var subject = $"symbol:{SymbolId}";
        if (source.Id == Target)
        {
            return CommandResult.Failure("JOIN_SAME_DEVICE", "The symbol already belongs to this device.", subject);
        }

        if (source.Parts.Count > 0 || target.Parts.Count > 0)
        {
            return CommandResult.Failure("JOIN_HAS_PART", "A device with a part takes a symbol only into a free piece of its part.", subject);
        }

        if (symbol.Function is not { } id || !source.Functions.TryGetValue(id, out var function))
        {
            return CommandResult.Failure("JOIN_NO_FUNCTION", $"The symbol draws no function of {source.Tag}.", subject);
        }

        if (document.Sheets.Values.SelectMany(s => s.Symbols.Values).Any(x => x.Id != SymbolId && x.DeviceId == source.Id && x.Function == id))
        {
            return CommandResult.Failure("JOIN_DRAWN_TWICE", $"Another symbol draws the same function of {source.Tag}.", subject);
        }

        var used = target.Functions.Values.SelectMany(f => f.Points.Values).ToHashSet();
        var pins = function.Points.Values.Distinct().ToList();
        var suffix = string.Empty;
        for (var n = 2; pins.Any(p => used.Contains(p with { Pin = p.Pin + suffix })); n++)
        {
            suffix = "." + n.ToString(CultureInfo.InvariantCulture);
        }

        var pinMap = ValueDictionary.Create(pins.Select(p => new KeyValuePair<LocalPinRef, LocalPinRef>(p, p with { Pin = p.Pin + suffix })));
        var newId = SymbolFirst.NextId(target, function.Type);
        var taken = function with { Points = ValueDictionary.Create(function.Points.Select(e => new KeyValuePair<string, LocalPinRef>(e.Key, pinMap[e.Value]))) };
        var grown = target with { Functions = target.Functions.SetItem(newId, taken) };
        var staged = document with { Devices = document.Devices.SetItem(Target, DocumentEdits.SyncOwnConnectors(document, context.Parts, grown)) };

        var moved = SymbolResolver.KeepChoice(staged, context.Parts, grown, symbol with { DeviceId = Target, Function = newId });
        var result = SymbolMove.Apply(staged, context.Parts, SheetId, symbol, Target, pinMap, moved, "JOIN");
        if (result.Document is not { } joined || !joined.Devices.TryGetValue(source.Id, out var left))
        {
            return result;
        }

        var shrunk = DocumentEdits.SyncOwnConnectors(joined, context.Parts, left with { Functions = left.Functions.Remove(id) });
        return CommandResult.Success(SymbolMove.IsEmpty(joined, shrunk)
            ? joined with { Devices = joined.Devices.Remove(source.Id) }
            : joined with { Devices = joined.Devices.SetItem(source.Id, shrunk) });
    }
}
