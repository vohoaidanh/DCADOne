// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>CR-52 b: the connection point picked in the symbol editor - which point of the function type it is, where it stands and
/// which way it points.</summary>
public sealed class SymbolPointSection : PartEditorSection
{
    public const string SectionId = "point";

    private readonly PartEditorContext _context;
    private string? _pin;
    private string _title = string.Empty;

    public SymbolPointSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public IReadOnlyList<EditorField> Fields { get; private set; } = [];

    public override bool AppliesTo(EditorSelection selection) =>
        _context.IsSymbolMode && (selection?.Kind == SelectionKind.Pin
        || (selection?.Kind == SelectionKind.Drawing && selection.Items is { Pins.Count: 1, Primitives.Count: 0, Anchors.Count: 0 }));

    public override bool Shows(string field) => field == "pins";

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        _pin = !AppliesTo(selection) ? null : selection!.Items.Pins.Count == 1 ? selection.Items.Pins.First() : selection.Pin?.Pin;
        _title = LibraryStrings.Format(LibraryStrings.SectionPin, _pin ?? string.Empty);
        Fields = _pin is { } pin && Symbol is { } symbol ? FieldsOf(pin, symbol) : [];
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Fields));
    }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }

    private LibrarySymbol? Symbol => SymbolMode.SymbolOf(_context.Session.State);

    private LibrarySymbolPin? Drawn => Symbol?.Pins.FirstOrDefault(p => p.Id == _pin);

    private List<EditorField> FieldsOf(string pin, LibrarySymbol symbol)
    {
        void Apply(IPartEdit edit) => _context.Session.Apply(edit);
        var type = _context.TypeOf(FunctionTypes.ForSymbol(symbol));

        // A type with named points: one of them (a pin drawn under that name changes places); else any name.
        var points = type is { IsDynamic: false } ? type.Points.Concat(symbol.Pins.Select(p => p.Id)).Distinct().Select(p => new FieldChoice(p, p)).ToList() : null;
        IReadOnlyList<FieldChoice> directions =
        [
            new(nameof(Direction.Left), LibraryStrings.DirLeft), new(nameof(Direction.Right), LibraryStrings.DirRight),
            new(nameof(Direction.Up), LibraryStrings.DirUp), new(nameof(Direction.Down), LibraryStrings.DirDown),
        ];
        return
        [
            new("pins", LibraryStrings.FieldPoint, points is null ? FieldKind.Text : FieldKind.Choice, _ => _pin ?? string.Empty, v =>
            {
                var name = v.Trim();
                if (name.Length == 0 || name == pin || name.Any(char.IsWhiteSpace))
                {
                    return null;
                }

                return SymbolEdits.RenamePoint(pin, name);
            }, edit =>
            {
                var to = symbol.Pins.ToList().FindIndex(p => p.Id == pin);
                if (_context.Session.Apply(edit) && Symbol is { } now && to >= 0 && to < now.Pins.Count)
                {
                    _context.SelectPoint?.Invoke(now.Pins[to].Id);
                }
            }, points),
            new("direction", LibraryStrings.FieldPointDirection, FieldKind.Choice, _ => (Drawn?.Outward ?? Direction.Left).ToString(),
                v => Enum.TryParse<Direction>(v, out var d) ? SymbolEdits.PointOutward(pin, d) : null, Apply, directions),
            new("x", "X", FieldKind.Text, _ => Number(Drawn?.Position.X), v => MoveTo(pin, v, horizontal: true), Apply),
            new("y", "Y", FieldKind.Text, _ => Number(Drawn?.Position.Y), v => MoveTo(pin, v, horizontal: false), Apply),
        ];
    }

    private static string Number(double? value) => value?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>A pin stands on the pin grid, its stub with it.</summary>
    private IPartEdit? MoveTo(string pin, string text, bool horizontal)
    {
        if (Symbol is not { } symbol || Drawn is not { } at || !double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        var to = DrawSnap.Snap(horizontal ? at.Position with { X = value } : at.Position with { Y = value }, DrawSnap.PinStep);
        return SymbolEdits.Move(symbol, SymbolItems.Of(pins: [pin]), to - at.Position);
    }
}
