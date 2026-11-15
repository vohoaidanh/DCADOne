// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>What the editor's one selection holds (D-83): the canvas, the tree, the tables and Properties read it.</summary>
public enum SelectionKind
{
    Component,
    Function,
    Pin,

    /// <summary>Items of the drawing on the canvas (graphics, connection points, property texts).</summary>
    Drawing,
}

/// <summary>The editor's selection: the component, a function (role), a part pin (with the function it was picked in)
/// or items of a function's drawing.</summary>
public sealed record EditorSelection(SelectionKind Kind, string? Role = null, LocalPinRef? Pin = null)
{
    public static EditorSelection Component { get; } = new(SelectionKind.Component);

    /// <summary>The drawing items held (a pin picked on the canvas holds its connection point too).</summary>
    public SymbolItems Items { get; init; } = SymbolItems.None;

    public static EditorSelection Function(string role) => new(SelectionKind.Function, role);

    public static EditorSelection OfPin(LocalPinRef pin, string? role) => new(SelectionKind.Pin, role, pin);

    public static EditorSelection Drawing(string role, SymbolItems items) => new(SelectionKind.Drawing, role) { Items = items };

    public bool Equals(EditorSelection? other) =>
        other is not null && Kind == other.Kind && Role == other.Role && Pin == other.Pin && Items.SetEquals(other.Items);

    public override int GetHashCode() => HashCode.Combine(Kind, Role, Pin, Items.Count);
}

/// <summary>
/// D-93: one drawing of the part as a card - its picture, its role, where the drawing comes from (*own*, *shared · N
/// parts*, *library*, *missing*) and its pin count; its menu copies it, edits the shared symbol or removes it.
/// </summary>
public sealed partial class DrawingCard(string role, SymbolDef? thumbnail, DrawingSource source, int pins, int sharedBy, bool editable) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Role { get; } = role;

    public SymbolDef? Thumbnail { get; } = thumbnail;

    public DrawingSource Source { get; } = source;

    public string Kind => Source switch
    {
        DrawingSource.Own => LibraryStrings.CardOwn,
        DrawingSource.Shared => LibraryStrings.Format(LibraryStrings.CardShared, sharedBy),
        DrawingSource.ReadOnly => LibraryStrings.CardLibrary,
        _ => LibraryStrings.CardMissing,
    };

    public bool IsOwn => Source == DrawingSource.Own;

    public string PinsText => LibraryStrings.Format(LibraryStrings.CardPins, pins);

    public bool CanCopy => editable && Source is DrawingSource.Shared or DrawingSource.ReadOnly;

    public bool CanEditShared => editable && Source == DrawingSource.Shared;

    public bool CanRemove => editable;

    public string EditSharedLabel => LibraryStrings.Format(LibraryStrings.ActionEditSharedMenu, sharedBy);

    /// <summary>What makes two cards the same card (the list is rebuilt only when it changes).</summary>
    public (string, DrawingSource, int, int, SymbolDef?) Key => (Role, Source, pins, sharedBy, Thumbnail);
}

/// <summary>
/// D-95: a tool of the floating palette on the component editor's canvas - its glyph, its key and the label of the Draw
/// tab's item (one label for both); pressed while it runs.
/// </summary>
public sealed partial class PaletteTool(string id, string glyph, string key, string labelKey) : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    public string Id { get; } = id;

    public string Glyph { get; } = glyph;

    public string Key { get; } = key;

    public string Label => LibraryStrings.ResourceManager.GetString(labelKey, System.Globalization.CultureInfo.CurrentUICulture) ?? labelKey;

    public string Tip => $"{Label}  ({Key})";

    /// <summary>The palette of D-95, in its order: select, connection point, shapes, text, property text, link.</summary>
    public static IReadOnlyList<PaletteTool> Create() =>
    [
        new(PartEditorViewModel.SelectTool, "↖", "V", "RibSelect"),
        new(PartEditorViewModel.PinMode, "⊙", "N", "RibPin"),
        new(DrawTools.Line, "╱", "L", "RibLine"),
        new(DrawTools.Rectangle, "▭", "B", "RibRectangle"),
        new(DrawTools.Circle, "○", "C", "RibCircle"),
        new(DrawTools.Arc, "◠", "A", "RibArc"),
        new(DrawTools.Polyline, "⋀", "P", "RibPolyline"),
        new(DrawTools.Text, "T", "T", "RibText"),
        new(PartEditorViewModel.PropertyTextMode, "#", "K", "RibPropertyText"),
        new(PartEditorViewModel.LinkMode, "⇄", "I", "RibLink"),
    ];
}

/// <summary>A row of the Pins table (§5): the part pin and where it is drawn.</summary>
public sealed record PinRow(string Port, string Pin, string Name, string Function, string MaxCurrent, string Csa, string DrawnIn, string SymbolPin, bool NotDrawn)
{
    /// <summary>CR-15: the pin's I/O kind (short code) and channel name, empty for a pin that is no channel.</summary>
    public string Io { get; init; } = string.Empty;

    public string Channel { get; init; } = string.Empty;

    public LocalPinRef Ref => new(Port, Pin);
}

/// <summary>A row of the Links table (§6).</summary>
public sealed record LinkRow(string From, string To, string Kind)
{
    /// <summary>Its place in the part's links (what Remove acts on).</summary>
    public int Index { get; init; }
}

/// <summary>
/// The symbol lookup of the editing (<see cref="ISymbolLookup"/>) over the host: the project's symbols first, then the
/// libraries. A symbol is writable only where the part is saved and only when it is not a copy of a library one (an
/// embedded copy in the project is the library's drawing, D-86).
/// </summary>
public sealed class HostSymbolLookup(IUiHost host, IPartSaveTarget target) : ISymbolLookup
{
    public LibrarySymbol? Find(SymbolRef id)
    {
        if (host.Store?.Current.LocalSymbols.TryGetValue(id, out var local) == true)
        {
            return local;
        }

        return host.Library.Catalog.TryGetSymbol(id, out var symbol) ? symbol : null;
    }

    public bool IsWritable(SymbolRef id) => target switch
    {
        { IsReadOnly: true } => false,
        ProjectPartTarget => host.Store?.Current.LocalSymbols.TryGetValue(id, out var local) == true && local.SourceLibrary is null,
        LibraryPartTarget library => host.Library.SourceOf(id) == library.SourceId,
        _ => false,
    };

    public IReadOnlyList<PartId> UsedBy(SymbolRef id, PartId part) => [.. PartsMapping(id, part).Select(p => p.Id)];

    /// <summary>The project's copy of a part first (it is what the project draws), then the libraries'; one per id.</summary>
    public IReadOnlyList<Part> PartsMapping(SymbolRef id, PartId part)
    {
        var project = host.Store?.Current.LocalParts.Values ?? [];
        return [.. project.Concat(host.Library.Catalog.Parts).Where(p => p.Id != part && p.SymbolMaps.Any(m => m.Symbol == id))
            .DistinctBy(p => p.Id).OrderBy(p => p.Id)];
    }
}
