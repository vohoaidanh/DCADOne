// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>The part of New part: its pieces, pins and values as typed, what is wrong with them, and the part they make.</summary>
public sealed partial class NewPartViewModel
{
    private ProductGroupId Group => SelectedCategory is { } category ? ProductGroupId.Parse(category.Value) : ProductGroupId.Generic;

    private void AddPiece(PartFunction function)
    {
        var offered = Offered().Where(s => FunctionTypes.ForSymbol(s) == function.Type);
        Pieces.Add(new PartPieceViewModel(function, PartEditorOpening.TypeOf(_host, function.Type), offered, SymbolFor(function), SymbolFor(function with { Symbol = null })?.Id, Names, NextPin, Update,
            piece =>
            {
                Pieces.Remove(piece);
                FillValues();
                Update();
            },
            piece =>
            {
                DrawFor = piece;
                Closed?.Invoke(this, EventArgs.Empty);
            }));
        FillValues();
    }

    private IEnumerable<LibrarySymbol> Offered() =>
        (_host.Store?.Current.LocalSymbols.Values ?? []).Concat(_host.Library.Catalog.Symbols).DistinctBy(s => s.Id);

    private LibrarySymbol? SymbolFor(PartFunction function)
    {
        var catalog = _host.Library.Catalog;
        var id = _host.Store is { } store ? SymbolResolver.SymbolOf(store.Current, catalog, function) : SymbolResolver.SymbolOf(catalog, function);
        return id is { } drawn ? Offered().FirstOrDefault(s => s.Id == drawn) : null;
    }

    private string FreeId(string name)
    {
        var id = name;
        var taken = Pieces.Select(p => p.Id).Concat(Channels.Where(c => c.HasOwnId).Select(c => c.Function(null).Id)).ToHashSet(StringComparer.Ordinal);
        for (var n = 2; taken.Contains(id); n++)
        {
            id = name + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        return id;
    }

    /// <summary>The needed points of a new piece on the next free pins, until the real ones are typed.</summary>
    private ValueDictionary<string, LocalPinRef> PointsOf(FunctionDefinition type)
    {
        return ValueDictionary.Create(type.PointNames(type.MinPoints ?? 0).Where(p => !type.Optional.Contains(p))
            .Zip(FreePins(), (p, pin) => new KeyValuePair<string, LocalPinRef>(p, pin)));
    }

    private string NextPin() => Names.Write(FreePins().First());

    /// <summary>The numbers of a connector (the first one's) no point is on: those of its other pins, then on from the highest.</summary>
    private IEnumerable<LocalPinRef> FreePins(string? connector = null)
    {
        var port = connector ?? Names.First;
        static int Number(LocalPinRef pin) => int.TryParse(pin.Pin, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n < int.MaxValue / 2 ? n : 0;
        var used = UsedPins().Where(p => p.Port == port).ToHashSet();
        var others = PlainPins().Concat((ParsePins().Pins ?? []).Select(p => Names.Read(p))).Where(p => p.Port == port).ToList();
        var highest = used.Concat(others).Select(Number).DefaultIfEmpty(0).Max();
        return others.Where(p => Number(p) > 0 && !used.Contains(p))
            .Concat(Enumerable.Range(highest + 1, int.MaxValue / 4).Select(n => new LocalPinRef(port, n.ToString(CultureInfo.InvariantCulture))));
    }

    /// <summary>The pins the points of the pieces and the channels are on.</summary>
    private IEnumerable<LocalPinRef> UsedPins() =>
        Pieces.SelectMany(p => p.Points).Where(p => p.Pin.Trim().Length > 0).Select(p => p.Pin).Concat(Channels.Where(c => !c.Type.IsPlain).SelectMany(c => c.Pins)).Select(p => Names.Read(p));

    /// <summary>The pins of the table nothing is drawn for.</summary>
    private IEnumerable<LocalPinRef> PlainPins() => Channels.Where(c => c.Type.IsPlain).SelectMany(c => c.Pins).Select(p => Names.Read(p));

    private void FilterTypes()
    {
        var own = (_template?.Functions.Select(f => f.Type) ?? []).ToHashSet();
        _filling = true;
        PieceTypes.Clear();
        foreach (var type in _types.Where(t => t.Matches(PieceSearch) && (t.Type.Io is null || !ShowsChannels)).OrderByDescending(t => own.Contains(t.Type.Id)))
        {
            PieceTypes.Add(type);
        }

        _filling = false;
    }

    /// <summary>The pins of the field: names split by commas or spaces, <c>1..48</c> a row; or what is wrong.</summary>
    private (IReadOnlyList<string>? Pins, string? Error) ParsePins()
    {
        if (ChannelSeries.Pins(PinsText) is not { } pins)
        {
            return (null, LibraryStrings.PatternInvalid);
        }

        return pins.GroupBy(p => Names.Read(p)).FirstOrDefault(g => g.Count() > 1) is { } twice
            ? (null, LibraryStrings.Format(LibraryStrings.PartsPinDuplicate, Names.Write(twice.Key)))
            : (pins, null);
    }

    private string? PiecesProblem()
    {
        if (_template is null)
        {
            return Kind?.Start.Check(new PartStartInput("maker", "new", ProductGroupId.Generic) { Options = Answers() });
        }

        if (Pieces.Select(p => p.Problem).Concat(Channels.Select(c => c.Problem)).FirstOrDefault(p => p is not null) is { } problem)
        {
            return problem;
        }

        var (pins, error) = ParsePins();
        if (error is not null)
        {
            return error;
        }

        // A pin belongs to one point of one piece (ADR 0023 §3); one that is only a pin gives way to it.
        return (UsedPins().GroupBy(p => p).FirstOrDefault(g => g.Count() > 1) ?? PlainPins().GroupBy(p => p).FirstOrDefault(g => g.Count() > 1)) is { } twice
            ? LibraryStrings.Format(LibraryStrings.PiecePinTwice, Names.Write(twice.Key))
            : Pieces.Count == 0 && Channels.Count == 0 && pins is { Count: 0 } ? (ShowsChannels ? LibraryStrings.PartToDoChannels : LibraryStrings.PartToDoPins)
            : null;
    }

    private string? NumberProblem()
    {
        if (SelectedTarget is not { } target)
        {
            return LibraryStrings.NewPartNoTarget;
        }

        if (Maker.Trim().Length == 0)
        {
            return LibraryStrings.PartToDoMaker;
        }

        if (PartNumber.Trim().Length == 0)
        {
            return LibraryStrings.PartToDoNumber;
        }

        if (PartStarts.IdFor(Maker, PartNumber) is not { } id)
        {
            return LibraryStrings.NewPartIdInvalid;
        }

        if (_edited is null && PartEditorOpening.IsTaken(_host, PartEditorOpening.TargetOf(_host, target.Value), id))
        {
            return LibraryStrings.Format(LibraryStrings.IdTaken, id.Value, target.Label);
        }

        return Values.FirstOrDefault(v => v.Stored is null) is { } wrong ? LibraryStrings.Format(LibraryStrings.CheckAttributeInvalid, wrong.Label, wrong.Text) : null;
    }

    /// <summary>The values asked follow the pieces and the product group; what was typed stays.</summary>
    private void FillValues()
    {
        if (_filling || _template is not { } template)
        {
            return;
        }

        // What a channel can take is typed in its line; step three asks the rest.
        var asked = WithoutChannels(template);
        var part = WithoutChannels(Shaped(template)) with { Group = Group };
        var definitions = PartAttributes.DefinitionsOf(part, _host.Library.Catalog, _host.Library.AttributeDefs);
        foreach (var value in Values)
        {
            _typedValues[value.Definition.Key] = value.Text;
        }

        Values.Clear();
        foreach (var definition in definitions)
        {
            var stored = PartAttributes.Stored(asked, definition.Key) is { } held ? definition.FormatValue(held) : string.Empty;
            Values.Add(new PartValueViewModel(definition, _typedValues.GetValueOrDefault(definition.Key, stored), Update));
        }

        OnPropertyChanged(nameof(HasValues));
    }

    /// <summary>The template with the pieces and pins as typed: a pin called something else keeps its name, data and links; a connector a pin
    /// names is made, one left with no pin goes.</summary>
    private Part Shaped(Part template)
    {
        var held = template.ConnectionPoints.SelectMany(p => p.Pins.Select(pin => (At: new LocalPinRef(p.Id, pin.Id), Pin: pin))).ToList();
        var pinAt = held.ToDictionary(p => p.At, p => p.Pin);
        var order = held.Select((p, i) => (p.At, i)).ToDictionary(p => p.At, p => p.i);
        (LocalPinRef At, PinDef Pin, LocalPinRef? Was) Kept(string text, LocalPinRef? was)
        {
            var at = Names.Read(text);
            return was is { } from && pinAt.TryGetValue(from, out var pin) ? (at, pin with { Id = at.Pin }, was) : (at, new PinDef { Id = at.Pin }, null);
        }

        var pins = Pieces.SelectMany(p => p.Points).Where(p => p.Pin.Trim().Length > 0).Select(p => Kept(p.Pin, p.Original))
            .Concat(Channels.OrderBy(c => c.Type.IsPlain).SelectMany(c => c.PinDefs(pinAt.GetValueOrDefault)))
            .Concat((ParsePins().Pins ?? []).Select(p => Kept(p, Names.Read(p))))
            .DistinctBy(p => p.At)
            .OrderBy(p => p.Was is { } was ? order[was] : int.MaxValue) // stable: the new ones after, as typed
            .ToList();
        var now = pins.Where(p => p.Was is not null).GroupBy(p => p.Was!.Value).ToDictionary(g => g.Key, g => g.First().At);
        var kind = template.ConnectionPoints.Count > 0 ? template.ConnectionPoints[0].Kind : PortKind.Connector;
        var ports = template.ConnectionPoints.Concat(pins.Select(p => p.At.Port).Distinct().Where(p => template.FindPort(p) is null).Select(p => new PortDef { Id = p, Kind = kind }));
        return template with
        {
            ConnectionPoints =
            [
                .. ports.Where(p => pins.Exists(pin => pin.At.Port == p.Id) || (p.Pins.Count == 0 && Kind is null)) // a copied part's empty one stays
                    .Select(p => p with { Pins = [.. pins.Where(pin => pin.At.Port == p.Id).Select(pin => pin.Pin)] }),
            ],
            Functions = [.. Pieces.Select(p => p.Function()), .. ChannelFunctions()],
            InternalLinks = [.. template.InternalLinks.Where(l => now.ContainsKey(l.A) && now.ContainsKey(l.B)).Select(l => l with { A = now[l.A], B = now[l.B] })],
        };
    }

    /// <summary>The part to save; null (and said) when a library could not read it.</summary>
    private Part? Made()
    {
        if (_template is not { } template || (_edited?.Part.Id ?? PartStarts.IdFor(Maker, PartNumber)) is not { } id)
        {
            return null;
        }

        var catalog = _host.Library.Catalog;
        var part = Shaped(template) with { Id = id, Manufacturer = Maker.Trim(), Mpn = PartNumber.Trim(), Description = Description.Trim(), Group = Group };
        foreach (var value in Values)
        {
            part = PartAttributes.WithValue(part, catalog, value.Definition.Key, value.Stored ?? string.Empty);
        }

        var drawings = Pieces.Select(p => p.SelectedDrawing?.Symbol).OfType<LibrarySymbol>().Concat(Offered()).ToList();
        Error = SymbolValidator.CheckFunctions(part, symbol => drawings.FirstOrDefault(s => s.Id == symbol)).FirstOrDefault()?.Message;
        return Error is null ? part : null;
    }
}
