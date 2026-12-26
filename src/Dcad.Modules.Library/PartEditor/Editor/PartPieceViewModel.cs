// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>One point of a piece and the part's pin it is on (<c>A1 → 86</c>), typed in step two of New part.</summary>
public sealed partial class PointPinViewModel(string point, bool optional, string pin, LocalPinRef? original, Action changed) : ObservableObject
{
    [ObservableProperty]
    private string _pin = pin;

    public string Point { get; } = point;

    public string Tip => LibraryStrings.Format(LibraryStrings.PiecePointTip, Point);

    /// <summary>The type lets it be left out: an empty pin leaves it out.</summary>
    public bool IsOptional { get; } = optional;

    /// <summary>The pin it started on, whose name and data go with it when the pin is called something else.</summary>
    public LocalPinRef? Original { get; } = original;

    partial void OnPinChanged(string value) => changed();
}

/// <summary>
/// CR-52 c: a piece of the new part - its function, the symbol that draws it as a picture, and its points on the part's pins.
/// The symbols offered are those of its type; <see cref="DrawNewCommand"/> draws one and comes back to the same step.
/// </summary>
public sealed partial class PartPieceViewModel : ObservableObject
{
    private readonly PartFunction _function;
    private readonly FunctionDefinition? _type;
    private readonly SymbolRef? _default;
    private readonly PinNames _names;
    private readonly Func<string> _nextPin;
    private readonly Action _changed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Picture), nameof(DrawingName), nameof(HasPicture))]
    private SymbolDrawingCard? _selectedDrawing;

    /// <summary>The symbols of its type are shown under the piece.</summary>
    [ObservableProperty]
    private bool _isChoosing;

    /// <param name="function">The function as the kind or the copied part gives it.</param>
    /// <param name="drawn">The symbol that draws it now; null when the libraries have none (a box is drawn).</param>
    /// <param name="names">How a pin is written.</param>
    /// <param name="nextPin">A free pin number for a point that has none yet.</param>
    public PartPieceViewModel(PartFunction function, FunctionDefinition? type, IEnumerable<LibrarySymbol> drawings, LibrarySymbol? drawn, SymbolRef? byDefault,
        PinNames names, Func<string> nextPin, Action changed, Action<PartPieceViewModel> remove, Action<PartPieceViewModel> drawNew)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(drawings);
        _function = function;
        _type = type;
        _default = byDefault;
        _names = names;
        _nextPin = nextPin;
        _changed = changed;
        foreach (var symbol in drawings.Where(s => type?.Accepts(s.Pins.Select(p => p.Id)) != false))
        {
            Drawings.Add(new SymbolDrawingCard(symbol));
        }

        if (drawn is not null && Drawings.All(d => d.Symbol.Id != drawn.Id))
        {
            Drawings.Insert(0, new SymbolDrawingCard(drawn));
        }

        _selectedDrawing = drawn is null ? null : Drawings.First(d => d.Symbol.Id == drawn.Id);
        RemoveCommand = new RelayCommand(() => remove(this));
        DrawNewCommand = new RelayCommand(() => drawNew(this));
        MakePoints();
    }

    public FunctionTypeId TypeId => _function.Type;

    public string Id => _function.Id;

    /// <summary>The type's name in the UI language.</summary>
    public string Name => _type?.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? _function.Type.Value;

    public SymbolDef? Picture => SelectedDrawing?.Picture;

    public bool HasPicture => Picture is not null;

    public string DrawingName => SelectedDrawing?.Name ?? LibraryStrings.PieceNoDrawing;

    public ObservableCollection<SymbolDrawingCard> Drawings { get; } = [];

    public ObservableCollection<PointPinViewModel> Points { get; } = [];

    public IRelayCommand RemoveCommand { get; }

    /// <summary>*Draw a new one*: the symbol editor, then back here.</summary>
    public IRelayCommand DrawNewCommand { get; }

    /// <summary>What is wrong with the piece, said in the dialog; null when it can be saved.</summary>
    public string? Problem
    {
        get
        {
            if (SelectedDrawing is { } drawing && _type?.Accepts(drawing.Symbol.Pins.Select(p => p.Id)) == false)
            {
                return LibraryStrings.Format(LibraryStrings.PieceDrawingUnfinished, Name, drawing.Name);
            }

            return Points.FirstOrDefault(p => !p.IsOptional && p.Pin.Trim().Length == 0) is { } empty
                ? LibraryStrings.Format(LibraryStrings.PiecePinEmpty, Name, empty.Point)
                : null;
        }
    }

    /// <summary>A symbol drawn for the piece: offered, and chosen.</summary>
    public void UseDrawing(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        if (Drawings.FirstOrDefault(d => d.Symbol.Id == symbol.Id) is { } held)
        {
            Drawings.Remove(held);
        }

        var card = new SymbolDrawingCard(symbol);
        Drawings.Insert(0, card);
        SelectedDrawing = card;
    }

    /// <summary>The function with the pins typed and the symbol chosen (none named while it is the one the type draws anyway, or when no library has the one it named).</summary>
    public PartFunction Function() => _function with
    {
        Symbol = SelectedDrawing is { } drawing ? (drawing.Symbol.Id == _default && _function.Symbol is null ? null : drawing.Symbol.Id) : null,
        Points = ValueDictionary.Create(Points.Where(p => p.Pin.Trim().Length > 0).Select(p => new KeyValuePair<string, LocalPinRef>(p.Point, _names.Read(p.Pin)))),
    };

    [RelayCommand]
    private void Choose() => IsChoosing = !IsChoosing;

    partial void OnSelectedDrawingChanged(SymbolDrawingCard? value)
    {
        if (value is null)
        {
            return; // the list is being made again
        }

        IsChoosing = false;
        MakePoints();
        _changed();
    }

    /// <summary>The points: those of the symbol in the type's order, a needed one the symbol lacks too. What was typed stays.</summary>
    private void MakePoints()
    {
        var drawn = SelectedDrawing?.Symbol.Pins.Select(p => p.Id).ToList();
        IEnumerable<string> names = _type is { IsDynamic: false } fixedType
            ? fixedType.Points.Where(p => drawn is null || drawn.Contains(p) || !fixedType.Optional.Contains(p))
            : drawn ?? [.. _function.Points.Keys];
        var held = Points.ToDictionary(p => p.Point, StringComparer.Ordinal);
        Points.Clear();
        foreach (var name in names)
        {
            var optional = _type?.Optional.Contains(name) == true;
            Points.Add(held.TryGetValue(name, out var typed) ? typed
                : _function.Points.TryGetValue(name, out var pin) ? new PointPinViewModel(name, optional, _names.Write(pin), pin, _changed)
                : new PointPinViewModel(name, optional, optional ? string.Empty : _nextPin(), null, _changed));
        }
    }
}
