// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>A field of the in-place editor: its caption and its text.</summary>
public sealed partial class InPlaceField(string caption, string text) : ObservableObject
{
    public string Caption { get; } = caption;

    public string Original { get; } = text;

    [ObservableProperty]
    private string _text = text;

    public bool IsChanged => Text.Trim() != Original;
}

/// <summary>
/// DP-03 Edit in place (F2): one selected symbol - its tag, then its description, then its value when its part takes one
/// (Tab moves on); one selected wire - its number. Enter applies every changed field as one step ("Edit K1"), Esc discards; a refused value keeps the box open
/// with the reason under it. The first field (tag, number) may not be left empty.
/// </summary>
public sealed partial class InPlaceEditViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly Func<IReadOnlyList<InPlaceField>, (IDocumentCommand? Command, string? Error)> _apply;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    private InPlaceEditViewModel(DocumentStore store, Point2 at, IReadOnlyList<InPlaceField> fields, Func<IReadOnlyList<InPlaceField>, (IDocumentCommand? Command, string? Error)> apply)
    {
        _store = store;
        At = at;
        Fields = fields;
        _apply = apply;
    }

    /// <summary>The box is done (applied or discarded).</summary>
    public event EventHandler? Closed;

    /// <summary>Where the box goes, in page millimetres (over the tag, or the wire's number).</summary>
    public Point2 At { get; }

    public IReadOnlyList<InPlaceField> Fields { get; }

    public bool HasError => Error is not null;

    /// <summary>The symbol's tag and description, and its value when its part takes one (SF-04).</summary>
    public static InPlaceEditViewModel? ForSymbol(DocumentStore store, SheetId sheet, SymbolInstanceId symbolId, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(store);
        var document = store.Current;
        if (!document.Sheets.TryGetValue(sheet, out var page) || !page.Symbols.TryGetValue(symbolId, out var symbol)
            || !document.Devices.TryGetValue(symbol.DeviceId, out var device))
        {
            return null;
        }

        var catalog = store.Context.Parts;
        List<InPlaceField> fields = [new(SchematicStrings.InPlaceTag, device.Tag), new(SchematicStrings.InPlaceDescription, device.Description)];
        if (DeviceValue.Display(document, catalog, device) is { } value)
        {
            fields.Add(new(SchematicStrings.DeviceColumnValue, value));
        }

        return new InPlaceEditViewModel(store, at, fields, f =>
        {
            var current = store.Current.Devices[device.Id];
            var commands = new List<IDocumentCommand>();
            if (f[1].IsChanged)
            {
                var description = f[1].Text.Trim();
                commands.Add(new UpdateDevice(current with { Description = description }));
            }

            if (f.Count > 2 && f[2].IsChanged)
            {
                if (DeviceValue.Change(store.Current, catalog, [device.Id], f[2].Text, out var error) is not { } valued)
                {
                    return (null, error);
                }

                commands.AddRange(valued);
            }

            if (f[0].IsChanged)
            {
                // Same tag = same device (ADR 0023): another device's tag joins this symbol to it when it can, as in Properties.
                var tag = f[0].Text.Trim();
                var join = store.Current.Devices.Values.FirstOrDefault(d => d.Id != device.Id && string.Equals(d.Tag, tag, StringComparison.Ordinal)) is { } other
                    ? SchematicPages.JoinCommand(store.Current, catalog, sheet, symbolId, other)
                    : null;
                commands.Add(join ?? new RenameDeviceTag(device.Id, tag));
            }

            return (commands.Count == 0 ? null : new Transaction(SchematicStrings.Format(SchematicStrings.UndoEdit, device.Tag), commands), null);
        });
    }

    /// <summary>The wire's number.</summary>
    public static InPlaceEditViewModel? ForWire(DocumentStore store, WireId wireId, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!store.Current.Wires.ContainsKey(wireId))
        {
            return null;
        }

        return new InPlaceEditViewModel(store, at, [new(SchematicStrings.InPlaceWireNumber, store.Current.Wires[wireId].Number)], f =>
            (f[0].IsChanged ? new UpdateWire(store.Current.Wires[wireId] with { Number = f[0].Text.Trim() }) : null, null));
    }

    /// <summary>Enter: the changed fields as one step; false (and <see cref="Error"/>) when it is refused.</summary>
    public bool Apply()
    {
        if (Fields[0].Text.Trim().Length == 0)
        {
            Error = SchematicStrings.InPlaceEmpty;
            return false;
        }

        var (command, refused) = _apply(Fields);
        if (refused is not null)
        {
            Error = refused;
            return false;
        }

        if (command is not null)
        {
            var result = _store.Execute(command);
            if (!result.Succeeded)
            {
                Error = string.Join("; ", result.Errors.Select(e => e.Message));
                return false;
            }
        }

        Closed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Esc: nothing changes.</summary>
    public void Discard() => Closed?.Invoke(this, EventArgs.Empty);
}
