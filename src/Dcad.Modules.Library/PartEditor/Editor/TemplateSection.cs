// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// PE-04 Template: *Use for symbol-first placing* makes the part a template (SF-05); then *Default for* (one switch per
/// symbol the part maps), the value attribute (the category's number attributes, its unit taken along), the presets
/// (space-separated, each in SF-04's syntax) and *Rate the pins from the value* (only for a value in amperes).
/// </summary>
public sealed class TemplateSection : PartEditorSection
{
    public const string SectionId = "template";
    public const string NoAttribute = "";

    private readonly PartEditSession _session;
    private readonly ILibraryService _library;
    private readonly bool _symbolMode;
    private string _shape = string.Empty;

    public TemplateSection(PartEditorContext context)
    {
        IsExpanded = false; // D-99: folded, most parts are no template
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _library = context.Library;
        _symbolMode = context.IsSymbolMode;
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionTemplate;

    public System.Collections.ObjectModel.ObservableCollection<EditorField> Fields { get; } = [];

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode;

    public override bool Shows(string field) => Fields.Any(f => f.Key == field);

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        var numbers = PartAttributes.DefinitionsOf(part, _library.Catalog, _library.AttributeDefs).Where(d => d.Kind == AttributeKind.Number).ToList();
        var symbols = part.Functions.Select(m => m.Symbol).OfType<SymbolRef>().Distinct().ToList();
        var shape = (part.Template is null ? "off" : "on") + "#" + string.Join("|", symbols) + "#" + string.Join("|", numbers.Select(d => d.Key));
        if (shape != _shape)
        {
            _shape = shape;
            Build(part, numbers, symbols);
        }

        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        if (Fields.FirstOrDefault(f => f.Key == "pinRating") is { } pinRating)
        {
            pinRating.IsEnabled = editable && part.Template?.Quantity == Quantities.Current.Id;
        }
    }

    private void Build(Part part, List<AttributeDef> numbers, List<SymbolRef> symbols)
    {
        Fields.Clear();
        void Apply(IPartEdit edit) => _session.Apply(edit);
        static string Bool(bool value) => value.ToString(CultureInfo.InvariantCulture);
        Fields.Add(new EditorField("template", LibraryStrings.FieldTemplate, FieldKind.Toggle, p => Bool(p.Template is not null),
            v => PartEdits.Template(bool.Parse(v) ? _session.Draft.Template ?? new PartTemplate() : null), Apply));
        if (part.Template is null)
        {
            return;
        }

        foreach (var symbol in symbols)
        {
            Fields.Add(new EditorField("defaultFor:" + symbol.Value, LibraryStrings.Format(LibraryStrings.FieldDefaultFor, symbol.Value), FieldKind.Toggle,
                p => Bool(p.DefaultFor.Contains(symbol)), v => PartEdits.DefaultFor(symbol, bool.Parse(v)), Apply));
        }

        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        IReadOnlyList<FieldChoice> attributes =
            [new FieldChoice(NoAttribute, "–"), .. numbers.Select(d => new FieldChoice(d.Key, d.NameIn(language) + (d.UnitLabel() is { } u ? $" ({u})" : string.Empty)))];
        Fields.Add(new EditorField("valueAttribute", LibraryStrings.FieldValueAttribute, FieldKind.Choice, p => p.Template?.ValueAttribute ?? NoAttribute,
            v => ValueAttribute(v, numbers), Apply, attributes));
        Fields.Add(new EditorField("presets", LibraryStrings.FieldPresets, FieldKind.Text, p => string.Join(" ", p.Template?.Presets ?? []), Presets, Apply));
        Fields.Add(new EditorField("pinRating", LibraryStrings.FieldPinRating, FieldKind.Toggle, p => Bool(p.Template?.PinRating == true),
            v => _session.Draft.Template is { } t ? PartEdits.Template(t with { PinRating = bool.Parse(v) }) : null, Apply));
    }

    /// <summary>The value attribute with its definition's unit; none clears the unit, the presets and the pin rating.</summary>
    private IPartEdit? ValueAttribute(string key, List<AttributeDef> numbers)
    {
        if (_session.Draft.Template is not { } template)
        {
            return null;
        }

        if (key == NoAttribute)
        {
            return PartEdits.Template(template with { ValueAttribute = null, Quantity = null, Presets = [], PinRating = false });
        }

        var def = numbers.FirstOrDefault(d => d.Key == key);
        return def is null ? null : PartEdits.Template(template with { ValueAttribute = def.Key, Quantity = def.Quantity, PinRating = template.PinRating && def.Quantity == Quantities.Current.Id });
    }

    /// <summary>Each preset read as a value of the template (its unit may be typed); one that is not refuses them all.</summary>
    private IPartEdit? Presets(string text)
    {
        if (_session.Draft is not { Template: { ValueAttribute: not null } template } part)
        {
            return null;
        }

        var presets = new List<string>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!PartTemplates.TryNormalizeValue(part, token, out var value, out _))
            {
                return null;
            }

            if (value.Length > 0 && !presets.Contains(value))
            {
                presets.Add(value);
            }
        }

        return PartEdits.Template(template with { Presets = [.. presets] });
    }
}
