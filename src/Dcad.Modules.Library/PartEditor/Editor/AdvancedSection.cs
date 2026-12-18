// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>D-99: what most parts never change - the id, the tag prefix, the licence - in a card that starts folded.</summary>
public sealed class AdvancedSection : PartEditorSection
{
    public const string SectionId = "advanced";

    private static readonly IReadOnlyList<FieldChoice> Licences =
        [new("Proprietary", "Proprietary"), new("CC-BY-SA-4.0", "CC-BY-SA-4.0"), new("CC0-1.0", "CC0-1.0")];

    private readonly EditorField _tagPrefix;
    private readonly bool _symbolMode;

    private readonly Dcad.Sdk.Library.ILibraryService _library;

    public AdvancedSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Session;
        _library = context.Library;
        _symbolMode = context.IsSymbolMode;
        void Apply(IPartEdit edit) => session.Apply(edit);
        _tagPrefix = new EditorField("tagPrefix", LibraryStrings.FieldTagPrefix, FieldKind.Text, p => p.TagPrefix ?? string.Empty, PartEdits.TagPrefix, Apply);
        Fields =
        [
            new("id", LibraryStrings.FieldId, FieldKind.ReadOnly, p => p.Id.Value, null, Apply),
            _tagPrefix,
            new("license", LibraryStrings.FieldLicense, FieldKind.Choice, p => p.Provenance?.License ?? string.Empty, PartEdits.License, Apply, Licences),
        ];
        IsExpanded = false;
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionAdvanced;

    public IReadOnlyList<EditorField> Fields { get; }

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        _tagPrefix.Placeholder = TagPrefixes.For(_library.Catalog, part.Group); // PE-04: an empty prefix is the category's
    }

    public override bool Shows(string field) => Fields.Any(f => f.Key == field);
}
