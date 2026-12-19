// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Reports;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// ELEC006 (Warning, ADR 0021 §4, MD-14): an I/O symbol bound to a channel of another kind - an output symbol on a
/// digital input. A channel set to a kind (its device function's block) must be drawn by that kind; one left at its
/// template by any kind it supports. The symbol's kind is its block's <c>io</c> (ADR 0023 §8). A symbol whose block is no
/// I/O channel is never reported.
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

                // ADR 0023 §8: the channel the symbol draws is the device's I/O function of that id; one set to a kind must be
                // drawn by it, one left at its template by any kind it supports.
                if (DeviceIo.Of(document, context.Catalog, device).FirstOrDefault(c => c.Function == symbol.Function) is not { } channel
                    || (channel.IsConfigured ? channel.Kind == wanted : channel.Supports(wanted)))
                {
                    continue;
                }

                var zone = template is null ? "?" : CrossReferenceBuilder.ComputeZone(template, symbol.Position);
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec006",
                    DrcText.Of("elec006", device.Tag, channel.Name, ReportText.KindName(channel.Kind, CultureInfo.CurrentUICulture), function.Symbol, sheet.Number, zone))
                {
                    Subjects = ValueList.From([$"symbol:{symbol.Id}", $"device:{device.Id}"]),
                };
            }
        }
    }
}
