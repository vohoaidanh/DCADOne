// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// CR-21 Text styles: how the texts of the part's symbols look by kind - the tag, the properties, the pin numbers, the pin
/// names - each a height and a colour, or the project's ("default"). A placed symbol may still format any text on its own
/// (Format text); bold, italic and the direction are set there.
/// </summary>
public sealed class TextStylesSection : PartEditorSection
{
    public const string SectionId = "textStyles";
    public const string Default = "";

    private readonly PartEditSession _session;
    private readonly bool _symbolMode;

    private string _shape = "-";

    public TextStylesSection(PartEditorContext context)
    {
        IsExpanded = false; // most parts take the project's look
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _symbolMode = context.IsSymbolMode;
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionTextStyles;

    public System.Collections.ObjectModel.ObservableCollection<EditorField> Fields { get; } = [];

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override bool Shows(string field) => field.StartsWith("style:", StringComparison.Ordinal);

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);

        // The lists hold the presets and the palette, and any other height or colour the part has (from a file), as it is.
        var shape = string.Join("|", Kinds().Select(k => $"{HeightOf(part, k.Kind)}/{ColorOf(part, k.Kind)}"));
        if (shape != _shape)
        {
            _shape = shape;
            Fields.Clear();
            foreach (var (kind, name) in Kinds())
            {
                var height = HeightOf(part, kind);
                var colour = ColorOf(part, kind);
                FieldChoice[] heights =
                [
                    new(Default, LibraryStrings.TextStyleDefault),
                    .. TextStyle.Heights.Select(h => new FieldChoice(Mm(h), Mm(h) + " mm")),
                    .. height.Length > 0 && !TextStyle.Heights.Select(Mm).Contains(height) ? [new FieldChoice(height, height + " mm")] : Array.Empty<FieldChoice>(),
                ];
                FieldChoice[] colours =
                [
                    new(Default, LibraryStrings.TextStyleDefault),
                    .. TextColors.Palette.Select(c => new FieldChoice(TextStyle.ColorText(c.Rgb), $"{c.Code} · {LibraryStrings.ColorName(c.Code)}")),
                    .. colour.Length > 0 && !TextColors.Palette.Any(c => TextStyle.ColorText(c.Rgb) == colour) ? [new FieldChoice(colour, colour)] : Array.Empty<FieldChoice>(),
                ];
                Fields.Add(new EditorField($"style:{kind}:height", LibraryStrings.Format(LibraryStrings.TextStyleHeightOf, name), FieldKind.Choice,
                    p => HeightOf(p, kind),
                    v => PartEdits.TextStyle(kind, s => s with { HeightMm = v.Length == 0 ? null : double.Parse(v, CultureInfo.InvariantCulture) }),
                    e => _session.Apply(e), heights));
                Fields.Add(new EditorField($"style:{kind}:color", LibraryStrings.Format(LibraryStrings.TextStyleColorOf, name), FieldKind.Choice,
                    p => ColorOf(p, kind),
                    v => PartEdits.TextStyle(kind, s => s with { Color = TextStyle.TryParseColor(v, out var rgb) ? rgb : null }),
                    e => _session.Apply(e), colours));
            }
        }

        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }

    /// <summary>The part's height of <paramref name="kind"/> as a field value; empty = the project's.</summary>
    private static string HeightOf(Part part, string kind) => part.TextStyles.GetValueOrDefault(kind)?.HeightMm is { } h ? Mm(h) : Default;

    /// <summary>The part's colour of <paramref name="kind"/> as "#RRGGBB"; empty = the project's.</summary>
    private static string ColorOf(Part part, string kind) =>
        part.TextStyles.GetValueOrDefault(kind)?.Color is { } rgb ? TextStyle.ColorText(rgb) : Default;

    private static (string Kind, string Name)[] Kinds() =>
    [
        (TextField.KindTag, LibraryStrings.TextKindTag),
        (TextField.KindProperty, LibraryStrings.TextKindProperty),
        (TextField.KindPinNumber, LibraryStrings.TextKindPinNumber),
        (TextField.KindPinName, LibraryStrings.TextKindPinName),
    ];

    private static string Mm(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
