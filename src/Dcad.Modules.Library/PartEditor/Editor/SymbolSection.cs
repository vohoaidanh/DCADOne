// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>K-07: the symbol of the symbol mode - its names, what it draws (CR-52 b: changeable),
/// keywords, description, and the parts that map it.</summary>
public sealed class SymbolSection : PartEditorSection
{
    public const string SectionId = "symbol";

    private readonly PartEditSession _session;
    private readonly bool _symbolMode;

    public SymbolSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _symbolMode = context.IsSymbolMode;
        void Apply(IPartEdit edit) => _session.Apply(edit);
        LibrarySymbol? Symbol() => SymbolMode.SymbolOf(_session.State);
        string NameIn(string language) => Symbol()?.Names.GetValueOrDefault(language) ?? string.Empty;
        EditorField Named(string key, string language, string label) =>
            new(key, label, FieldKind.Text, _ => NameIn(language), v => SymbolEdits.Name(language, v), Apply);
        EditorField[] names = [Named("nameEn", "en", LibraryStrings.FieldNameEn), Named("nameVi", "vi", LibraryStrings.FieldNameVi)];
        Types = SymbolTypeChoice.All(context.Library.Catalog);
        var types = Types.Select(t => new FieldChoice(t.Type.Id.Value, t.Label)).ToList();
        if (Symbol() is { } drawn && FunctionTypes.ForSymbol(drawn) is var held && types.All(t => t.Value != held.Value))
        {
            types.Insert(0, new FieldChoice(held.Value, context.TypeOf(held) is { } project ? new SymbolTypeChoice(project).Label : held.Value)); // the project's own, or one no library has
        }

        Fields =
        [
            .. CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi" ? names.Reverse() : names,
            new("functionType", LibraryStrings.FieldDrawsType, FieldKind.Choice, _ => Symbol() is { } s ? FunctionTypes.ForSymbol(s).Value : string.Empty,
                v => FunctionTypeId.TryParse(v, out var id) && context.TypeOf(id) is { } type ? SymbolEdits.Type(type) : null, Apply, types),
            new("keywords", LibraryStrings.FieldKeywords, FieldKind.Text, _ => string.Join(", ", Symbol()?.Keywords ?? []), SymbolEdits.Keywords, Apply),
            new("description", LibraryStrings.FieldDescription, FieldKind.Text, _ => Symbol()?.Description ?? string.Empty, SymbolEdits.Description, Apply),
            new("id", LibraryStrings.FieldSymbolId, FieldKind.ReadOnly, _ => Symbol()?.Id.Value ?? string.Empty, null, Apply),
            new("usedBy", LibraryStrings.FieldUsedBy, FieldKind.ReadOnly,
                _ => context.Lookup is { } lookup && Symbol() is { } s && lookup.UsedBy(s.Id, _session.Draft.Id) is { Count: > 0 } users
                    ? LibraryStrings.Format(LibraryStrings.SymbolUsedByCount, users.Count.ToString(CultureInfo.CurrentCulture), string.Join(", ", users.Select(u => u.Value)))
                    : "–", null, Apply),
        ];
    }

    /// <summary>What the symbol may draw (CR-52 b).</summary>
    public IReadOnlyList<SymbolTypeChoice> Types { get; }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionSymbol;

    public IReadOnlyList<EditorField> Fields { get; }

    public override bool Shows(string field) => field == "functionType";

    /// <summary>While nothing with fields of its own (a shape, one pin) is selected.</summary>
    public override bool AppliesTo(EditorSelection selection) =>
        _symbolMode && selection is { Kind: not SelectionKind.Pin, Items: { Primitives.Count: 0, Pins.Count: not 1 } or { Primitives.Count: 0, Pins.Count: 1, Anchors.Count: > 0 } };

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }
}
