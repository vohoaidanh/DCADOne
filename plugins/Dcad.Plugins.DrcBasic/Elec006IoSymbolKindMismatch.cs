// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// ELEC006 (Warning, ADR 0021 §4, MD-14): an I/O symbol bound to a channel of another kind - an output symbol on a
/// digital input. The channel's configured kind (<see cref="IoAssignment.ConfiguredKind"/>) counts first, then what the
/// channel supports. The symbol's kind is its block's <c>io</c> (ADR 0023 §8). A symbol whose block is no I/O channel, or a
/// part pin without a channel, is never reported: a drawer may show a pin before configuring it.
/// </summary>
public sealed class Elec006IoSymbolKindMismatch : IDrcRule
{
    public string Id => "ELEC006";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var document = context.Document;
        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            document.PlotFrames.TryGetValue(sheet.PlotFrameId, out var template);
            foreach (var symbol in sheet.Symbols.Values.Where(s => s.Function is not null).OrderBy(s => s.Id.Value))
            {
                if (!document.Devices.TryGetValue(symbol.DeviceId, out var device)
                    || !DeviceParts.TryMain(document, context.Catalog, device, out var part)
                    || PartFunctions.Find(document, context.Catalog, part, symbol.Function!) is not { } function
                    || SymbolResolver.SymbolOf(document, context.Catalog, function) is not { } drawn
                    || !SymbolResolver.TryResolveLibrary(document, context.Catalog, drawn, out var drawing)
                    || !FunctionTypes.TryFind(document, context.Catalog, FunctionTypes.ForSymbol(drawing), out var block)
                    || block.Io is not { } wanted)
                {
                    continue;
                }

                foreach (var (_, pin) in function.Points.OrderBy(e => e.Key, StringComparer.Ordinal))
                {
                    if (PartPins.FindPinDef(part, pin)?.Io is not { } channel)
                    {
                        continue;
                    }

                    var configured = device.IoAssignments.TryGetValue(pin, out var assignment) ? assignment.ConfiguredKind : (IoKind?)null;
                    var fits = configured is { } kind ? kind == wanted : channel.Supports(wanted);
                    if (fits)
                    {
                        continue;
                    }

                    var zone = template is null ? "?" : CrossReferenceBuilder.ComputeZone(template, symbol.Position);
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec006",
                        $"{device.Tag} · {pin} is {configured ?? channel.Kind}, drawn by {function.Symbol} ({sheet.Number}.{zone}).")
                    {
                        Subjects = ValueList.From([$"symbol:{symbol.Id}", $"device:{device.Id}"]),
                    };
                }
            }
        }
    }
}
