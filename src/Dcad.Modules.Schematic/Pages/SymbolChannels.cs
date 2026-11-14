// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// One channel row of a bound symbol (MD-14): which device pin a symbol pin is bound to. <see cref="Choices"/> are the
/// labels to offer, <see cref="Read"/> gives the current label in a document and <see cref="Write"/> the command that
/// binds the chosen label (null when nothing changes).
/// </summary>
public sealed record SymbolChannelRow(
    string Label,
    IReadOnlyList<string> Choices,
    Func<ProjectDocument, string> Read,
    Func<ProjectDocument, string, IDocumentCommand?> Write);

/// <summary>
/// MD-14: the channel rows of a selected bound symbol - the device pins its kind fits, free ones and the current one.
/// The schematic rule lives here; a properties view only shows the rows, so it needs no knowledge of device pieces.
/// </summary>
public static class SymbolChannels
{
    public static IReadOnlyList<SymbolChannelRow> Of(ProjectDocument document, IPartCatalog catalog, SymbolInstanceId symbolId)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var found = document.Sheets.Values.SelectMany(s => s.Symbols.Values.Where(x => x.Id == symbolId).Select(x => (Sheet: s.Id, Symbol: x))).FirstOrDefault();
        if (found.Symbol is not { Kind: SymbolInstanceKind.Bound, Library: { } library } symbol
            || !SymbolResolver.TryResolveLibrary(document, catalog, library, out var drawing)
            || !document.Devices.TryGetValue(symbol.DeviceId, out var device)
            || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return [];
        }

        var sheetId = found.Sheet;
        var none = SchematicStrings.ChannelNone;
        var free = DeviceFunctions.Of(document, catalog, device.Id).Where(p => p.Role is null && p.IsFree).Select(p => p.Pins[0]).ToHashSet();
        string Label(LocalPinRef p) => PartPins.FindPinDef(part, p)?.Io is { ChannelName.Length: > 0 } io ? $"{p}  {io.ChannelName}" : p.ToString();
        SymbolInstance? Now(ProjectDocument d) => d.Sheets.TryGetValue(sheetId, out var s) && s.Symbols.TryGetValue(symbol.Id, out var now) ? now : null;
        var rows = new List<SymbolChannelRow>();
        foreach (var pin in drawing.Pins)
        {
            var symbolPin = pin.Id;
            var options = PartPins.Enumerate(part, device.DynamicPinCount)
                .Where(p => (free.Contains(p) || symbol.Binding.Values.Contains(p))
                    && (pin.IoKind is not { } kind || PartPins.FindPinDef(part, p)?.Io is { } io && io.Supports(kind)))
                .ToDictionary(Label, p => p, StringComparer.Ordinal);
            rows.Add(new SymbolChannelRow(
                SchematicStrings.Format(SchematicStrings.PropertiesChannel, symbolPin),
                pin.Optional ? [.. options.Keys, none] : [.. options.Keys],
                d => Now(d) is { } now && now.Binding.TryGetValue(symbolPin, out var at) ? Label(at) : none,
                (d, value) =>
                {
                    if (Now(d) is not { } now)
                    {
                        return null;
                    }

                    var binding = value == none
                        ? now.Binding.Remove(symbolPin)
                        : options.TryGetValue(value, out var target) ? now.Binding.SetItem(symbolPin, target) : now.Binding;
                    return binding == now.Binding ? null : new BindSymbolPins(sheetId, symbol.Id, now.DeviceId, library, binding);
                }));
        }

        return rows;
    }
}
