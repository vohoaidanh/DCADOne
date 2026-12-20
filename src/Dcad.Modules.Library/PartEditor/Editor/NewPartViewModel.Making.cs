// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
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
        Pieces.Add(new PartPieceViewModel(function, PartEditorOpening.TypeOf(_host, function.Type), offered, SymbolFor(function), SymbolFor(function with { Symbol = null })?.Id, NextPin, Update,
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
        for (var n = 2; Pieces.Any(p => p.Id == id); n++)
        {
            id = name + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        return id;
    }

    /// <summary>The needed points of a new piece on the next free pins, until the real ones are typed.</summary>
    private ValueDictionary<string, LocalPinRef> PointsOf(FunctionDefinition type)
    {
        var next = int.Parse(NextPin(), CultureInfo.InvariantCulture);
        return ValueDictionary.Create(type.PointNames(type.MinPoints ?? 0).Where(p => !type.Optional.Contains(p))
            .Select((p, i) => new KeyValuePair<string, LocalPinRef>(p, new LocalPinRef("P", (next + i).ToString(CultureInfo.InvariantCulture)))));
    }

    private string NextPin()
    {
        var used = Pieces.SelectMany(p => p.Points).Select(p => p.Pin.Trim()).Concat(ParsePins().Pins ?? []);
        return (used.Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1).ToString(CultureInfo.InvariantCulture);
    }

    private void FilterTypes()
    {
        var own = (_template?.Functions.Select(f => f.Type) ?? []).ToHashSet();
        _filling = true;
        PieceTypes.Clear();
        foreach (var type in _types.Where(t => t.Matches(PieceSearch)).OrderByDescending(t => own.Contains(t.Type.Id)))
        {
            PieceTypes.Add(type);
        }

        _filling = false;
    }

    [GeneratedRegex(@"\s*\.\.\s*")]
    private static partial Regex Range();

    /// <summary>The pins of the field: names split by commas or spaces, <c>1..48</c> a row; or what is wrong.</summary>
    private (IReadOnlyList<string>? Pins, string? Error) ParsePins()
    {
        var pins = new List<string>();
        foreach (var token in Range().Replace(PinsText, "..").Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!token.Contains("..", StringComparison.Ordinal))
            {
                pins.Add(token);
            }
            else if (PinEdits.Pattern(token, 1) is { } row)
            {
                pins.AddRange(row);
            }
            else
            {
                return (null, LibraryStrings.PatternInvalid);
            }
        }

        return pins.GroupBy(p => p, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice
            ? (null, LibraryStrings.Format(LibraryStrings.PartsPinDuplicate, twice.Key))
            : (pins, null);
    }

    private string? PiecesProblem()
    {
        if (_template is null)
        {
            return Kind?.Start.Check(new PartStartInput("maker", "new", ProductGroupId.Generic) { Options = Answers() });
        }

        if (!IsEditable)
        {
            return null;
        }

        if (Pieces.Select(p => p.Problem).FirstOrDefault(p => p is not null) is { } problem)
        {
            return problem;
        }

        var (pins, error) = ParsePins();
        if (error is not null)
        {
            return error;
        }

        // A pin belongs to one point of one piece (ADR 0023 §3).
        var points = Pieces.SelectMany(p => p.Points).Select(p => p.Pin.Trim()).Where(p => p.Length > 0);
        return points.GroupBy(p => p, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice
            ? LibraryStrings.Format(LibraryStrings.PiecePinTwice, twice.Key)
            : Pieces.Count == 0 && pins is { Count: 0 } ? LibraryStrings.PartToDoPins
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

        if (PartEditorOpening.IsTaken(_host, PartEditorOpening.TargetOf(_host, target.Value), id))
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

        var part = Shaped(template) with { Group = Group };
        var definitions = PartAttributes.DefinitionsOf(part, _host.Library.Catalog, _host.Library.AttributeDefs);
        foreach (var value in Values)
        {
            _typedValues[value.Definition.Key] = value.Text;
        }

        Values.Clear();
        foreach (var definition in definitions)
        {
            var stored = PartAttributes.Stored(template, definition.Key) is { } held ? definition.FormatValue(held) : string.Empty;
            Values.Add(new PartValueViewModel(definition, _typedValues.GetValueOrDefault(definition.Key, stored), Update));
        }

        OnPropertyChanged(nameof(HasValues));
    }

    /// <summary>The template with the pieces and pins as typed: a pin called something else keeps its name and data.</summary>
    private Part Shaped(Part template)
    {
        if (!IsEditable)
        {
            return template;
        }

        var port = template.ConnectionPoints.Count > 0 ? template.ConnectionPoints[0] : new PortDef { Id = "P", Kind = PortKind.Connector };
        var held = port.Pins.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var order = port.Pins.Select((p, i) => (p.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        string? Known(string? pin) => pin is not null && held.ContainsKey(pin) ? pin : null;
        var pins = Pieces.SelectMany(p => p.Points).Where(p => p.Pin.Trim().Length > 0).Select(p => (Id: p.Pin.Trim(), Was: Known(p.Original)))
            .Concat((ParsePins().Pins ?? []).Select(p => (Id: p, Was: Known(p))))
            .DistinctBy(p => p.Id, StringComparer.Ordinal)
            .OrderBy(p => p.Was is { } was ? order[was] : int.MaxValue) // stable: the new ones after, as typed
            .Select(p => p.Was is { } was ? held[was] with { Id = p.Id } : new PinDef { Id = p.Id })
            .ToList();
        var ids = pins.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return template with
        {
            ConnectionPoints = pins.Count == 0 ? [] : [port with { Pins = [.. pins] }],
            Functions = [.. Pieces.Select(p => p.Function(port.Id))],
            InternalLinks = [.. template.InternalLinks.Where(l => ids.Contains(l.A.Pin) && ids.Contains(l.B.Pin))],
        };
    }

    /// <summary>The part to save; null (and said) when a library could not read it.</summary>
    private Part? Made()
    {
        if (_template is not { } template || PartStarts.IdFor(Maker, PartNumber) is not { } id)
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
