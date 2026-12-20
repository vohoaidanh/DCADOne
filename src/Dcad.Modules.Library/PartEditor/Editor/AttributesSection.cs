// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// PE-09, CR-19 Attributes: one row per definition of the part's category (its name and unit, a value box by type), then one
/// per attribute the part defines itself (its name, read in its quantity, emptied to remove), then the keys nothing defines,
/// and a row to add one as <c>name = value</c> - the value says its kind and quantity (<c>Coil resistance = 7.2 Ω</c>).
/// </summary>
public sealed class AttributesSection : PartEditorSection
{
    public const string SectionId = "attributes";
    public const string AddKey = "attr+";

    private readonly PartEditSession _session;
    private readonly ILibraryService _library;
    private readonly bool _symbolMode;
    private string _shape = string.Empty;

    public AttributesSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _library = context.Library;
        _symbolMode = context.IsSymbolMode;
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionAttributes;

    public System.Collections.ObjectModel.ObservableCollection<EditorField> Fields { get; } = [];

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override bool Shows(string field) => field.StartsWith("attr", StringComparison.Ordinal);

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        var defs = PartAttributes.DefinitionsOf(part, _library.Catalog, _library.AttributeDefs).ToList();
        var own = part.FreeProperties.Where(o => defs.All(d => d.Key != o.Key)).ToList();
        var others = part.Properties.Keys.Where(k => defs.All(d => d.Key != k) && own.All(o => o.Key != k)).Order(StringComparer.Ordinal).ToList();
        var shape = string.Join("|", defs.Select(d => d.Key)) + "#" + string.Join("|", own.Select(o => o.Key + ":" + o.Quantity)) + "#" + string.Join("|", others);
        if (shape != _shape)
        {
            _shape = shape;
            Fields.Clear();
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            void Apply(IPartEdit edit) => _session.Apply(edit);
            string Label(AttributeDef def) => def.NameIn(language) + (def.UnitLabel() is { } unit ? $" ({unit})" : string.Empty) + (def.Required ? " *" : string.Empty);
            foreach (var def in defs)
            {
                IReadOnlyList<FieldChoice>? choices = def.Kind == AttributeKind.Choice ? [new FieldChoice(string.Empty, "–"), .. def.Choices.Select(c => new FieldChoice(c, c))] : null;
                Fields.Add(new EditorField(AttributeChecks.AttributeField(def.Key), Label(def), choices is null ? FieldKind.Text : FieldKind.Choice,
                    p => PartAttributes.Stored(p, def.Key) is { } stored ? def.FormatValue(stored) : string.Empty,
                    v => def.ParseValue(v) is { } kept ? PartEdits.Attribute(_library.Catalog, def.Key, kept) : null, Apply, choices));
            }

            foreach (var def in own)
            {
                Fields.Add(new EditorField(AttributeChecks.AttributeField(def.Key), Label(def), FieldKind.Text,
                    p => PartAttributes.Stored(p, def.Key) is { } stored ? def.FormatValue(stored) : string.Empty,
                    v => v.Trim().Length == 0 ? PartEdits.RemoveAttribute(def.Key) : def.ParseValue(v) is { } kept ? PartEdits.Attribute(_library.Catalog, def.Key, kept) : null, Apply));
            }

            foreach (var key in others)
            {
                Fields.Add(new EditorField(AttributeChecks.AttributeField(key), PartAttributes.NameOf(part, [], key, language), FieldKind.Text,
                    p => PartAttributes.ValueOf(p, [], key), v => v.Trim().Length == 0 ? PartEdits.RemoveAttribute(key) : PartEdits.Attribute(_library.Catalog, key, v.Trim()), Apply));
            }

            Fields.Add(new EditorField(AddKey, LibraryStrings.FieldAddAttribute, FieldKind.Text, _ => string.Empty, AddAttribute, Apply));
        }

        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }
    }

    /// <summary><c>name = value</c>: a name in any language and a value whose unit, if any, says its quantity (CR-19).</summary>
    private IPartEdit? AddAttribute(string text)
    {
        var at = text.IndexOf('=', StringComparison.Ordinal);
        if (at <= 0)
        {
            return null;
        }

        var draft = _session.Draft;
        var taken = draft.Properties.Keys.Concat(draft.FreeProperties.Select(d => d.Key)).Concat(_library.AttributeDefs.Select(d => d.Key));
        return FreeAttributes.Read(text[..at], text[(at + 1)..], CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, taken) is var (definition, value)
            ? PartEdits.OwnAttribute(definition, value)
            : null;
    }
}
