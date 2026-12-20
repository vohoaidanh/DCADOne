// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A point of the symbol's function type in the list at the left of the symbol editor (CR-52 b).</summary>
public sealed record SymbolPointRow(string Name, SymbolPointState State)
{
    public bool IsPlaced => State == SymbolPointState.Placed;

    public bool IsMissing => State == SymbolPointState.Missing;

    public bool IsOptional => State == SymbolPointState.Optional;

    public bool IsExtra => State == SymbolPointState.Extra;

    /// <summary>Not drawn yet: a click arms the pin tool with it, a drag puts it on the drawing.</summary>
    public bool CanPlace => IsMissing || IsOptional;

    public string Mark => IsPlaced ? "✓" : IsExtra ? "!" : "○";

    public string Detail => State switch
    {
        SymbolPointState.Placed => LibraryStrings.PointPlaced,
        SymbolPointState.Missing => LibraryStrings.PointMissing,
        SymbolPointState.Optional => LibraryStrings.PointOptional,
        _ => LibraryStrings.PointExtra,
    };
}

/// <summary>CR-52 b: the symbol editor's own part of the editor - the function type the symbol draws, its points against the
/// pins drawn, and placing a point by its name.</summary>
public sealed partial class PartEditorViewModel
{
    /// <summary>What a point dragged from the list carries.</summary>
    private const string PointDragPrefix = "dcad-symbol-point:";

    // The point chosen in the list for the next click; null takes the next one the type needs.
    private string? _pointToPlace;

    public ObservableCollection<SymbolPointRow> Points { get; } = [];

    /// <summary>CR-52 c: the symbol is drawn for a piece of a new part; closing its tab goes back there.</summary>
    public Action? GoBack { get; set; }

    public bool CanGoBack => GoBack is not null;

    /// <summary>*Save and back to the part*.</summary>
    [RelayCommand]
    private async Task SaveAndGoBackAsync()
    {
        if (!IsDirty || await SaveAsync().ConfigureAwait(true))
        {
            GoBack?.Invoke();
        }
    }

    private LibrarySymbol? OwnSymbol => IsSymbolMode ? SymbolMode.SymbolOf(Session.State) : null;

    private FunctionDefinition? SymbolType => OwnSymbol is { } symbol ? TypeOf(FunctionTypes.ForSymbol(symbol)) : null;

    private string SymbolTypeName => SymbolType?.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
        ?? (OwnSymbol is { } symbol ? FunctionTypes.ForSymbol(symbol).Value : string.Empty);

    /// <summary>Under the name: "symbol · Solenoid · My library".</summary>
    public string SymbolKind => LibraryStrings.Format(LibraryStrings.SymbolKindLine, SymbolTypeName, Session.Target.Name);

    /// <summary>The type takes any number of pins: one more can always be added.</summary>
    public bool CanAddPoint => CanDraw && SymbolType is null or { IsDynamic: true };

    public bool ArePointsComplete => Points.Count > 0 && Points.All(p => p.IsPlaced || p.IsOptional);

    /// <summary>The header's pill: all pins, or the ones missing.</summary>
    public string PointsStatus => ArePointsComplete ? LibraryStrings.PointsComplete
        : Points.Where(p => p.IsMissing).Select(p => p.Name).ToList() is { Count: > 0 } missing
            ? LibraryStrings.Format(LibraryStrings.PointsMissing, string.Join(", ", missing.Take(4)) + (missing.Count > 4 ? "…" : string.Empty))
            : LibraryStrings.PointsExtra;

    /// <summary>What else is to look at; the missing points are the list above it.</summary>
    public IReadOnlyList<string> SymbolNotes { get; private set; } = [];

    private FunctionDefinition? TypeOf(FunctionTypeId id) => PartEditorOpening.TypeOf(_host, id);

    /// <summary>A row of the list was clicked: a point drawn is picked, one not drawn yet is placed by the next click.</summary>
    [RelayCommand]
    private void ChoosePoint(SymbolPointRow? row)
    {
        if (row is null)
        {
            return;
        }

        if (!row.CanPlace)
        {
            SetTool(SelectTool);
            SelectPoint(row.Name);
            return;
        }

        SetTool(PinMode);
        _pointToPlace = row.Name;
        UpdatePrompt();
    }

    [RelayCommand]
    private void AddPoint() => SetTool(PinMode);

    private void SelectPoint(string name)
    {
        if (CurrentFunction is { } function)
        {
            SelectItems(function, SymbolItems.Of(pins: [name]));
        }
    }

    /// <summary>The text a row is dragged with; null for a point drawn already.</summary>
    public string? DragTextOf(SymbolPointRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return CanDraw && row.CanPlace ? PointDragPrefix + row.Name : null;
    }

    /// <summary>A point is dragged over the drawing: its ghost is shown. False for anything else.</summary>
    public bool PointDragOver(string? text, Point2 at)
    {
        if (PointOf(text) is null)
        {
            return false;
        }

        HoverMode(PinMode, at);
        return true;
    }

    public void PointDragLeft() => Interaction.ToolPreviews = null;

    public bool PointDropped(string? text, Point2 at)
    {
        PointDragLeft();
        return PointOf(text) is { } name && PlacePoint(name, at);
    }

    private string? PointOf(string? text) =>
        CanDraw && text?.StartsWith(PointDragPrefix, StringComparison.Ordinal) == true && text[PointDragPrefix.Length..] is var name
        && Points.Any(p => p.CanPlace && p.Name == name) ? name : null;

    /// <summary>The point the pin tool puts down with the next click; null when the type has no more.</summary>
    private string? NextPoint() =>
        _pointToPlace is { } chosen && Points.Any(p => p.CanPlace && p.Name == chosen) ? chosen
        : OwnSymbol is { } symbol ? SymbolPoints.Next(symbol, SymbolType) : null;

    private bool PlacePoint(string name, Point2 at)
    {
        var optional = SymbolType?.Optional.Contains(name) == true;
        var onGrid = DrawSnap.Snap(at, DrawSnap.PinStep);
        var placed = ApplyDrawing((f, s) => PinEdits.PlacePoint(f.Role, s, onGrid, _pinOutward ?? PinEdits.OutwardAt(s, onGrid), name, optional));
        if (placed)
        {
            _pointToPlace = null;
        }

        return placed;
    }

    /// <summary>A click of the pin tool; the tool goes when the type has no more points.</summary>
    private void PlaceNextPoint(Point2 at)
    {
        if (NextPoint() is { } name)
        {
            PlacePoint(name, at);
        }

        if (NextPoint() is null)
        {
            SetTool(SelectTool);
        }
    }

    private void RefreshPoints()
    {
        if (OwnSymbol is not { } symbol)
        {
            return;
        }

        var rows = SymbolPoints.Of(symbol, SymbolType).Select(p => new SymbolPointRow(p.Name, p.State)).ToList();
        if (!rows.SequenceEqual(Points))
        {
            Points.Clear();
            foreach (var row in rows)
            {
                Points.Add(row);
            }
        }

        OnPropertyChanged(nameof(SymbolKind));
        OnPropertyChanged(nameof(CanAddPoint));
        OnPropertyChanged(nameof(ArePointsComplete));
        OnPropertyChanged(nameof(PointsStatus));
        SymbolNotes = [.. Session.Checks.Where(c => c.Code != "SYMBOL_POINTS_MISSING").Select(c => c.Message)];
        OnPropertyChanged(nameof(SymbolNotes));
    }
}
