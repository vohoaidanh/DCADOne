// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>K-07: the symbol of the symbol mode - its names, description, keywords, and the parts that map it.</summary>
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
        Fields =
        [
            new("id", LibraryStrings.FieldSymbolId, FieldKind.ReadOnly, _ => Symbol()?.Id.Value ?? string.Empty, null, Apply),
            new("nameEn", LibraryStrings.FieldNameEn, FieldKind.Text, _ => NameIn("en"), v => SymbolEdits.Name("en", v), Apply),
            new("nameVi", LibraryStrings.FieldNameVi, FieldKind.Text, _ => NameIn("vi"), v => SymbolEdits.Name("vi", v), Apply),
            new("description", LibraryStrings.FieldDescription, FieldKind.Text, _ => Symbol()?.Description ?? string.Empty, SymbolEdits.Description, Apply),
            new("keywords", LibraryStrings.FieldKeywords, FieldKind.Text, _ => string.Join(", ", Symbol()?.Keywords ?? []), SymbolEdits.Keywords, Apply),
            new("usedBy", LibraryStrings.FieldUsedBy, FieldKind.ReadOnly,
                _ => context.Lookup is { } lookup && Symbol() is { } s && lookup.UsedBy(s.Id, _session.Draft.Id) is { Count: > 0 } users
                    ? string.Join(", ", users.Select(u => u.Value))
                    : "–", null, Apply),
        ];
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionSymbol;

    public IReadOnlyList<EditorField> Fields { get; }

    public override bool AppliesTo(EditorSelection selection) => _symbolMode && selection?.Kind == SelectionKind.Component;

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }
}
