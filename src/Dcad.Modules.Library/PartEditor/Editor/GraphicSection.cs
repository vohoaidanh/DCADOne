// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>CE §7, graphics of a drawing: their line style, and for one graphic its geometry (a line's or a rectangle's
/// two points, a circle's centre and radius, a text and its height). Each change is one step.</summary>
public sealed class GraphicSection : PartEditorSection
{
    public const string SectionId = "graphic";

    private const string Varies = "*";

    private readonly PartEditSession _session;
    private LibrarySymbol? _symbol;
    private IReadOnlySet<int> _primitives = new HashSet<int>();
    private string _title = string.Empty;

    public GraphicSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        IReadOnlyList<FieldChoice> widths = [new("0.25", "0.25 mm"), new("0.35", "0.35 mm"), new("0.5", "0.5 mm"), new(Varies, LibraryStrings.Varies)];
        IReadOnlyList<FieldChoice> dashes =
        [
            new(nameof(DashStyle.Solid), LibraryStrings.DashSolid), new(nameof(DashStyle.Dash), LibraryStrings.DashDashed),
            new(nameof(DashStyle.DashDot), LibraryStrings.DashDashDot), new(nameof(DashStyle.Dot), LibraryStrings.DashDotted), new(Varies, LibraryStrings.Varies),
        ];
        StyleFields =
        [
            new("width", LibraryStrings.FieldLineWidth, FieldKind.Choice, _ => Common(g => (g.Style?.StrokeWidthMm ?? 0.35).ToString(CultureInfo.InvariantCulture)),
                v => v != Varies && _symbol is { } s && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var w) ? SymbolEdits.Style(s, _primitives, w, null, null) : null, Apply, widths),
            new("dash", LibraryStrings.FieldDash, FieldKind.Choice, _ => Common(g => (g.Style?.Dash ?? DashStyle.Solid).ToString()),
                v => v != Varies && _symbol is { } s && Enum.TryParse<DashStyle>(v, out var d) ? SymbolEdits.Style(s, _primitives, null, d, null) : null, Apply, dashes),
            new("fill", LibraryStrings.FieldFill, FieldKind.Toggle, _ => (Selected().Any() && Selected().All(g => g.Style?.Fill is not null)).ToString(CultureInfo.InvariantCulture),
                v => _symbol is { } s ? SymbolEdits.Style(s, _primitives, null, null, bool.Parse(v)) : null, Apply),
        ];
        Geometry = [];
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public IReadOnlyList<EditorField> StyleFields { get; }

    /// <summary>The geometry of one selected graphic; empty for several.</summary>
    public IReadOnlyList<EditorField> Geometry { get; private set; }

    public override bool AppliesTo(EditorSelection selection) => selection?.Kind == SelectionKind.Drawing && selection.Items.Primitives.Count > 0;

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        _symbol = selection?.Role is { } role ? functions.FirstOrDefault(f => f.Role == role)?.Symbol : null;
        _primitives = selection?.Items.Primitives ?? new HashSet<int>();
        _title = LibraryStrings.Format(LibraryStrings.SectionGraphics, _primitives.Count);
        Geometry = _primitives.Count == 1 && _symbol is { } symbol && _primitives.First() is var index && index < symbol.Graphics.Count
            ? GeometryOf(index, symbol.Graphics[index])
            : [];
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Geometry));
    }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in StyleFields.Concat(Geometry))
        {
            field.Refresh(part, editable);
        }
    }

    private void Apply(IPartEdit edit) => _session.Apply(edit);

    private IEnumerable<Primitive> Selected() =>
        _symbol is { } s ? _primitives.Where(i => i < s.Graphics.Count).Select(i => s.Graphics[i]) : [];

    private string Common(Func<Primitive, string> read)
    {
        var values = Selected().Select(read).Distinct(StringComparer.Ordinal).ToList();
        return values.Count == 1 ? values[0] : Varies;
    }

    private List<EditorField> GeometryOf(int index, Primitive primitive)
    {
        EditorField Number(string key, string label, double value, Func<double, Primitive> change) =>
            new(key, label, FieldKind.Text, _ => value.ToString("0.###", CultureInfo.InvariantCulture),
                v => _symbol is { } s && double.TryParse(v.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                    ? SymbolEdits.Replace(s, index, change(n), label) : null, Apply);
        return primitive switch
        {
            LinePrimitive l =>
            [
                Number("x1", "X1", l.From.X, n => l with { From = l.From with { X = n } }), Number("y1", "Y1", l.From.Y, n => l with { From = l.From with { Y = n } }),
                Number("x2", "X2", l.To.X, n => l with { To = l.To with { X = n } }), Number("y2", "Y2", l.To.Y, n => l with { To = l.To with { Y = n } }),
            ],
            RectanglePrimitive r =>
            [
                Number("x1", "X1", r.Corner1.X, n => r with { Corner1 = r.Corner1 with { X = n } }), Number("y1", "Y1", r.Corner1.Y, n => r with { Corner1 = r.Corner1 with { Y = n } }),
                Number("x2", "X2", r.Corner2.X, n => r with { Corner2 = r.Corner2 with { X = n } }), Number("y2", "Y2", r.Corner2.Y, n => r with { Corner2 = r.Corner2 with { Y = n } }),
            ],
            CirclePrimitive c =>
            [
                Number("cx", "X", c.Center.X, n => c with { Center = c.Center with { X = n } }), Number("cy", "Y", c.Center.Y, n => c with { Center = c.Center with { Y = n } }),
                Number("r", LibraryStrings.FieldRadius, c.Radius, n => c with { Radius = Math.Max(0.1, n) }),
            ],
            EllipsePrimitive e =>
            [
                Number("cx", "X", e.Center.X, n => e with { Center = e.Center with { X = n } }), Number("cy", "Y", e.Center.Y, n => e with { Center = e.Center with { Y = n } }),
                Number("rx", LibraryStrings.FieldRadius + " X", e.RadiusX, n => e with { RadiusX = Math.Max(0.1, n) }),
                Number("ry", LibraryStrings.FieldRadius + " Y", e.RadiusY, n => e with { RadiusY = Math.Max(0.1, n) }),
            ],
            TextPrimitive t =>
            [
                new("text", LibraryStrings.FieldText, FieldKind.Text, _ => t.Text,
                    v => _symbol is { } s && v.Trim().Length > 0 ? SymbolEdits.Replace(s, index, t with { Text = v.Trim() }, LibraryStrings.FieldText) : null, Apply),
                Number("height", LibraryStrings.FieldTextHeight, t.HeightMm, n => t with { HeightMm = Math.Clamp(n, 1, 10) }),
            ],
            _ => [],
        };
    }
}
