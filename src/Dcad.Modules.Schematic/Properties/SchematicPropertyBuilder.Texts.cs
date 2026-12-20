// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>
/// CR-19 Properties ▸ Texts: a Yes / No row for each text the selected symbols can show (all of them, for many), the pins'
/// numbers and names one row each. A row set back to what the field shows by default leaves no trace in the file.
/// </summary>
internal sealed partial class SchematicPropertyBuilder
{
    private const string PinNumbersRow = "\u0001pin.number";
    private const string PinNamesRow = "\u0001pin.name";
    private static readonly (string Row, ChannelFact Fact)[] ChannelRows =
        [("\u0001channel.name", ChannelFact.Name), ("\u0001channel.kind", ChannelFact.Kind), ("\u0001channel.signal", ChannelFact.Signal), ("\u0001channel.load", ChannelFact.Load)];

    private static bool Says(string field, ChannelFact fact) => TextField.TryChannel(field, out _, out var known) && known == fact;

    private PropertySection? TextsSection(List<SymbolInstanceId> ids)
    {
        var catalog = _store.Context.Parts;
        List<(SheetId Sheet, SymbolInstance Symbol, Device Device, Part Part)> Find(ProjectDocument d) =>
        [
            .. ids.Select(id => (Id: id, Symbol: SymbolIn(d, id)))
                .Where(x => x.Symbol is not null && d.Devices.ContainsKey(x.Symbol.DeviceId))
                .Select(x => (Sheet: _symbolPages[x.Id], Symbol: x.Symbol!, Device: d.Devices[x.Symbol!.DeviceId]))
                .Select(x => (x.Sheet, x.Symbol, x.Device, Part: DeviceParts.TryBody(d, catalog, x.Device, out var part) ? part : null))
                .Where(x => x.Part is not null)
                .Select(x => (x.Sheet, x.Symbol, x.Device, x.Part!)),
        ];

        var document = _store.Current;
        var selected = Find(document);
        if (selected.Count == 0)
        {
            return null;
        }

        // A row per field every selected symbol has; the pins of each in one row for their numbers and one for their names.
        var all = selected.Select(x => SymbolTextFields.Of(document, catalog, x.Part, x.Device, x.Symbol)).ToList();
        var rows = all.Skip(1).Aggregate((IEnumerable<string>)all[0], (common, fields) => common.Intersect(fields))
            .Where(f => !TextField.TryPinNumber(f, out _) && !TextField.TryPinName(f, out _) && !TextField.TryChannel(f, out _, out _))
            .ToList();
        if (all.All(fields => fields.Any(f => TextField.TryPinNumber(f, out _))))
        {
            rows.Add(PinNumbersRow);
        }

        if (all.All(fields => fields.Any(f => TextField.TryPinName(f, out _))))
        {
            rows.Add(PinNamesRow);
        }

        rows.AddRange(ChannelRows.Where(c => all.All(fields => fields.Any(f => Says(f, c.Fact)))).Select(c => c.Row)); // CR-51

        IEnumerable<string> FieldsOf(ProjectDocument d, (SheetId Sheet, SymbolInstance Symbol, Device Device, Part Part) x, string row) => row switch
        {
            PinNumbersRow => SymbolTextFields.Of(d, catalog, x.Part, x.Device, x.Symbol).Where(f => TextField.TryPinNumber(f, out _)),
            PinNamesRow => SymbolTextFields.Of(d, catalog, x.Part, x.Device, x.Symbol).Where(f => TextField.TryPinName(f, out _)),
            _ when Array.Find(ChannelRows, c => c.Row == row) is { Row: not null } channel =>
                SymbolTextFields.Of(d, catalog, x.Part, x.Device, x.Symbol).Where(f => Says(f, channel.Fact)),
            _ => [row],
        };

        PropertyField Row(string row) => Field(
            Label(row, selected[0].Part),
            d => [.. Find(d).SelectMany(x => FieldsOf(d, x, row).Select(f => YesNo(SymbolTextFields.IsShown(d, catalog, x.Part, x.Symbol, f))))],
            (d, v) =>
            {
                var show = v == PropertyField.True;
                var commands = new List<IDocumentCommand>();
                foreach (var x in Find(d))
                {
                    foreach (var field in FieldsOf(d, x, row))
                    {
                        var own = x.Symbol.Texts.GetValueOrDefault(field) ?? new SymbolText();
                        bool? stored = show == SymbolTextFields.ShownByDefault(d, catalog, x.Part, x.Symbol, field) ? null : show;
                        if (own.Shown != stored)
                        {
                            commands.Add(new SetSymbolText(x.Sheet, x.Symbol.Id, field, own with { Shown = stored }));
                        }
                    }
                }

                return PropertyEdit.Of(commands);
            },
            Toggle);

        return new PropertySection(SchematicStrings.PropertiesTexts, [.. rows.Select(Row)]);
    }

    /// <summary>A text field as a row says it: the device's texts by name, an attribute by its definition's name.</summary>
    private string Label(string row, Part part) => row switch
    {
        TextField.Tag => SchematicStrings.TextTag,
        TextField.Value => SchematicStrings.TextValue,
        TextField.Description => SchematicStrings.TextDescription,
        TextField.Part => SchematicStrings.TextPart,
        TextField.Manufacturer => SchematicStrings.TextManufacturer,
        TextField.Location => SchematicStrings.TextLocation,
        PinNumbersRow => SchematicStrings.TextPinNumbers,
        PinNamesRow => SchematicStrings.TextPinNames,
        _ when Array.Find(ChannelRows, c => c.Row == row) is { Row: not null } channel => channel.Fact switch
        {
            ChannelFact.Name => SchematicStrings.TextChannelName,
            ChannelFact.Kind => SchematicStrings.TextChannelKind,
            ChannelFact.Signal => SchematicStrings.TextChannelSignal,
            _ => SchematicStrings.TextChannelLoad,
        },
        _ when TextField.TryAttribute(row, out var key) =>
            PartAttributes.NameOf(part, _store.Context.Parts.AttributeDefs, key, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),
        _ => row,
    };
}
