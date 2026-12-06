// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>PE-04 General: maker, part number, id, description, category, tag prefix, licence, verified.</summary>
public sealed class GeneralSection : PartEditorSection
{
    public const string SectionId = "general";

    private static readonly IReadOnlyList<FieldChoice> Licences =
        [new("Proprietary", "Proprietary"), new("CC-BY-SA-4.0", "CC-BY-SA-4.0"), new("CC0-1.0", "CC0-1.0")];

    private readonly PartEditSession _session;
    private readonly EditorField _verified;
    private readonly bool _symbolMode;

    public GeneralSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _symbolMode = context.IsSymbolMode;
        void Apply(IPartEdit edit) => _session.Apply(edit);
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        IReadOnlyList<FieldChoice> categories =
            [.. PartCategories.Of(context.Library.Catalog).Select(c => new FieldChoice(c.Value, CategoryNames.Of(context.Library.Catalog, c))).OrderBy(c => c.Label, order)];
        _verified = new EditorField("verified", LibraryStrings.FieldVerified, FieldKind.Toggle,
            p => (p.Completeness == Completeness.Verified).ToString(CultureInfo.InvariantCulture), v => PartEdits.Verified(bool.Parse(v)), Apply);
        Fields =
        [
            new("maker", LibraryStrings.FieldMaker, FieldKind.Text, p => p.Manufacturer, v => PartEdits.Maker(v, _session.IsNew), Apply),
            new("mpn", LibraryStrings.FieldPartNumber, FieldKind.Text, p => p.Mpn, v => PartEdits.PartNumber(v, _session.IsNew), Apply),
            new("description", LibraryStrings.FieldDescription, FieldKind.Text, p => p.Description, PartEdits.Description, Apply),
            new("category", LibraryStrings.FieldCategory, FieldKind.Choice, p => p.Group.Value, v => PartEdits.Category(ProductGroupId.Parse(v)), Apply, categories),
            _verified,
        ];
    }

    /// <summary>D-99: the component's cards stay under the card of whatever is selected.</summary>
    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionGeneral;

    public IReadOnlyList<EditorField> Fields { get; }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        // PE-04: Verified only once the checks show no warning.
        _verified.IsEnabled = editable && (_verified.IsOn || _session.Checks.Count == 0);
    }

    public override bool Shows(string field) => Fields.Any(f => f.Key == field);
}
