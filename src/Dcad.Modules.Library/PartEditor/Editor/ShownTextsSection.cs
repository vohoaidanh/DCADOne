// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// CR-19 Texts on the page: which texts a placed symbol of the part shows besides its tag, its value and its pin numbers - the
/// description, the part number, the maker, the location and each attribute with a value. A symbol may still show or hide any.
/// </summary>
public sealed class ShownTextsSection : PartEditorSection
{
    public const string SectionId = "shownTexts";

    private readonly PartEditSession _session;
    private readonly ILibraryService _library;
    private readonly bool _symbolMode;
    private string _shape = string.Empty;

    public ShownTextsSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _library = context.Library;
        _symbolMode = context.IsSymbolMode;
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionShownTexts;

    public System.Collections.ObjectModel.ObservableCollection<EditorField> Fields { get; } = [];

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override bool Shows(string field) => field.StartsWith("shown:", StringComparison.Ordinal);

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var attributes = PartAttributes.Keys(part, _library.AttributeDefs).Where(k => part.Properties.TryGetValue(k, out var v) && v.Length > 0 && k != part.Template?.ValueAttribute).ToList();
        (string Field, string Label)[] rows =
        [
            (TextField.Description, LibraryStrings.PropDescription),
            (TextField.Part, LibraryStrings.PropPartNumber),
            (TextField.Manufacturer, LibraryStrings.PropManufacturer),
            (TextField.Location, LibraryStrings.PropLocation),
            .. attributes.Select(k => (TextField.Attribute(k), PartAttributes.NameOf(part, _library.AttributeDefs, k, language))),
        ];
        var shape = string.Join("|", rows.Select(r => r.Field));
        if (shape != _shape)
        {
            _shape = shape;
            Fields.Clear();
            foreach (var (field, label) in rows)
            {
                Fields.Add(new EditorField("shown:" + field, label, FieldKind.Toggle,
                    p => p.ShownTexts.Contains(field).ToString(CultureInfo.InvariantCulture),
                    v => PartEdits.ShownText(field, bool.Parse(v)), e => _session.Apply(e)));
            }
        }

        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }
}
