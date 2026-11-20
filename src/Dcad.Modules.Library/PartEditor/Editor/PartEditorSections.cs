// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A choice of a field: the stored value and what it says in the UI language.</summary>
public sealed record FieldChoice(string Value, string Label)
{
    public override string ToString() => Label;
}

public enum FieldKind
{
    Text,
    Choice,
    Toggle,
    ReadOnly,
}

/// <summary>
/// One field of a section (D-78): what it shows comes from the draft (<see cref="Refresh"/>), and a change becomes an
/// edit of the session - the field never changes the part itself. A text field commits on focus loss or Enter.
/// </summary>
public sealed partial class EditorField : ObservableObject
{
    private readonly Func<Part, string> _read;
    private readonly Func<string, IPartEdit?>? _edit;
    private readonly Action<IPartEdit> _apply;
    private bool _refreshing;

    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private bool _isOn;

    [ObservableProperty]
    private bool _isEnabled = true;

    [ObservableProperty]
    private string? _placeholder;

    public EditorField(string key, string label, FieldKind kind, Func<Part, string> read, Func<string, IPartEdit?>? edit, Action<IPartEdit> apply, IReadOnlyList<FieldChoice>? choices = null)
    {
        Key = key;
        Label = label;
        Kind = edit is null ? FieldKind.ReadOnly : kind;
        _read = read;
        _edit = edit;
        _apply = apply;
        Choices = choices;
    }

    /// <summary>What a check names to focus this field (PE-08): "maker", "mpn", "category"…</summary>
    public string Key { get; }

    public string Label { get; }

    public FieldKind Kind { get; }

    public IReadOnlyList<FieldChoice>? Choices { get; }

    public bool IsText => Kind == FieldKind.Text;

    public bool IsChoice => Kind == FieldKind.Choice;

    public bool IsToggle => Kind == FieldKind.Toggle;

    public bool IsReadOnly => Kind == FieldKind.ReadOnly;

    public FieldChoice? SelectedChoice
    {
        get => Choices?.FirstOrDefault(c => c.Value == Value);
        set
        {
            if (value is not null && value.Value != Value)
            {
                Value = value.Value;
            }
        }
    }

    /// <summary>Re-reads the value from the draft (after any edit, undo or redo).</summary>
    public void Refresh(Part part, bool editable)
    {
        _refreshing = true;
        try
        {
            Value = _read(part);
            IsOn = Kind == FieldKind.Toggle && bool.TryParse(Value, out var on) && on;
            IsEnabled = editable && Kind != FieldKind.ReadOnly;
            OnPropertyChanged(nameof(SelectedChoice));
        }
        finally
        {
            _refreshing = false;
        }
    }

    partial void OnValueChanged(string value)
    {
        OnPropertyChanged(nameof(SelectedChoice));
        if (!_refreshing && Kind is FieldKind.Text or FieldKind.Choice)
        {
            Commit(value);
        }
    }

    partial void OnIsOnChanged(bool value)
    {
        if (!_refreshing && Kind == FieldKind.Toggle)
        {
            Commit(value.ToString(CultureInfo.InvariantCulture));
        }
    }

    private void Commit(string value)
    {
        if (_edit?.Invoke(value) is { } edit)
        {
            _apply(edit);
        }
    }
}

/// <summary>A tab of the part editor (D-78): a view model with its own data template, made by the factory list
/// <see cref="PartEditorSections.All"/>. A section reads the draft on every change and makes edits; it holds no part.</summary>
public abstract partial class PartEditorSection : ObservableObject
{
    /// <summary>D-99: a card of Properties is open or folded; the Advanced and Template cards start folded.</summary>
    [ObservableProperty]
    private bool _isExpanded = true;

    public abstract string Id { get; }

    public abstract string Title { get; }

    /// <summary>The draft changed (an edit, undo, redo, a save); <paramref name="editable"/> false = read only.</summary>
    public abstract void Refresh(Part part, bool editable);

    /// <summary>True when this section shows the field a check names (PE-08: a click on the check opens it).</summary>
    public virtual bool Shows(string field) => false;

    /// <summary>CE §7: the Properties pane shows the sections of the selection; the component's by default.</summary>
    public virtual bool AppliesTo(EditorSelection selection) => selection?.Kind == SelectionKind.Component;

    /// <summary>The selection changed (or the draft did): a section of a function or a pin reads which one.</summary>
    public virtual void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
    }
}

/// <summary>A button of a section (CE §7: *Edit a copy for this part*, *Auto-map*…).</summary>
public sealed record SectionAction(string Label, ICommand Command);

/// <summary>What a section is made from: the session to edit and the services it may read.</summary>
public sealed record PartEditorContext(PartEditSession Session, ILibraryService Library)
{
    /// <summary>Where a function's symbol comes from and who else uses it (D-86).</summary>
    public ISymbolLookup? Lookup { get; init; }

    /// <summary>K-07: the editor holds one symbol on its own (the part's data is not shown).</summary>
    public bool IsSymbolMode => Session.Target is ISymbolSaveTarget;
}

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
            [.. PartCategories.Known.Select(c => new FieldChoice(c.Value, CategoryNames.Of(c))).OrderBy(c => c.Label, order)];
        _verified = new EditorField("verified", LibraryStrings.FieldVerified, FieldKind.Toggle,
            p => (p.Completeness == Completeness.Verified).ToString(CultureInfo.InvariantCulture), v => PartEdits.Verified(bool.Parse(v)), Apply);
        Fields =
        [
            new("maker", LibraryStrings.FieldMaker, FieldKind.Text, p => p.Manufacturer, v => PartEdits.Maker(v, _session.IsNew), Apply),
            new("mpn", LibraryStrings.FieldPartNumber, FieldKind.Text, p => p.Mpn, v => PartEdits.PartNumber(v, _session.IsNew), Apply),
            new("description", LibraryStrings.FieldDescription, FieldKind.Text, p => p.Description, PartEdits.Description, Apply),
            new("category", LibraryStrings.FieldCategory, FieldKind.Choice, p => p.Category.Value, v => PartEdits.Category(PartCategory.Parse(v)), Apply, categories),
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

/// <summary>D-99: what most parts never change - the id, the tag prefix, the licence - in a card that starts folded.</summary>
public sealed class AdvancedSection : PartEditorSection
{
    public const string SectionId = "advanced";

    private static readonly IReadOnlyList<FieldChoice> Licences =
        [new("Proprietary", "Proprietary"), new("CC-BY-SA-4.0", "CC-BY-SA-4.0"), new("CC0-1.0", "CC0-1.0")];

    private readonly EditorField _tagPrefix;
    private readonly bool _symbolMode;

    public AdvancedSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Session;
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

        _tagPrefix.Placeholder = TagPrefixes.For(part.Category); // PE-04: an empty prefix is the category's
    }

    public override bool Shows(string field) => Fields.Any(f => f.Key == field);
}

/// <summary>CE §7, a function: its role, what draws it, who else uses that drawing, and its actions (D-86).</summary>
public sealed class FunctionSection : PartEditorSection
{
    public const string SectionId = "function";

    private readonly PartEditSession _session;
    private readonly ISymbolLookup? _lookup;
    private readonly bool _symbolMode;
    private readonly List<RelayCommand> _commands = [];
    private ComponentFunction? _function;
    private string _title = string.Empty;

    public FunctionSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _lookup = context.Lookup;
        _symbolMode = context.IsSymbolMode;
        Role = new EditorField("role", LibraryStrings.FieldRole, FieldKind.Text, _ => _function?.Role ?? string.Empty, RenameTo, Apply);
        Fields =
        [
            Role,
            new("drawnBy", LibraryStrings.FieldDrawnBy, FieldKind.ReadOnly, _ => _function?.SymbolId.Value ?? string.Empty, null, Apply),
            new("drawing", LibraryStrings.FieldDrawing, FieldKind.ReadOnly, _ => SourceText(_function), null, Apply),
            new("usedBy", LibraryStrings.FieldUsedBy, FieldKind.ReadOnly,
                _ => _function is { UsedBy.Count: > 0 } f ? LibraryStrings.Format(LibraryStrings.UsedByParts, f.UsedBy.Count) : "–", null, Apply),
        ];
        Actions =
        [
            Action(LibraryStrings.ActionCopyForPart, CopyForPart, () => _function is { CanDraw: false, Symbol: not null }),
            Action(LibraryStrings.ActionEditTheSymbol, () => Apply(FunctionEdits.EditShared(_function!)), () => _function is { Source: DrawingSource.Shared }),
            Action(LibraryStrings.ActionAutoMap, AutoMap, () => _function?.Symbol is not null),
            Action(LibraryStrings.ActionGenerateBox, () => Apply(BoxDrawing.Generate(_function!.Role, _function.Symbol!)), () => _function is { CanDraw: true, Symbol: not null }),
            Action(LibraryStrings.ActionRemoveFunction, Remove, () => _function is not null),
        ];
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public EditorField Role { get; }

    public IReadOnlyList<EditorField> Fields { get; }

    public IReadOnlyList<SectionAction> Actions { get; }

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode && selection?.Kind == SelectionKind.Function;

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        _function = selection?.Role is { } role ? functions.FirstOrDefault(f => f.Role == role) : null;
        _title = LibraryStrings.Format(LibraryStrings.SectionFunction, _function?.Role ?? string.Empty);
        OnPropertyChanged(nameof(Title));
    }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        foreach (var command in _commands)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    public override bool Shows(string field) => field == "symbols";

    /// <summary>Role names (PE-07): lower-case letters, digits and '-'.</summary>
    public static bool IsRoleName(string role) =>
        !string.IsNullOrEmpty(role) && role.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    internal static string SourceText(ComponentFunction? function) => function?.Source switch
    {
        DrawingSource.Own => LibraryStrings.SourceOwn,
        DrawingSource.Shared => LibraryStrings.SourceShared,
        DrawingSource.ReadOnly => LibraryStrings.SourceReadOnly,
        DrawingSource.Missing => LibraryStrings.SourceMissing,
        _ => string.Empty,
    };

    private void Apply(IPartEdit edit) => _session.Apply(edit);

    private SectionAction Action(string label, Action run, Func<bool> can)
    {
        var command = new RelayCommand(run, () => !_session.IsReadOnly && can());
        _commands.Add(command);
        return new SectionAction(label, command);
    }

    private IPartEdit? RenameTo(string value) =>
        _function is { } f && IsRoleName(value.Trim()) && value.Trim() != f.Role ? FunctionEdits.Rename(f.Role, value.Trim()) : null;

    private void CopyForPart()
    {
        if (_function is { } f)
        {
            var id = _lookup is null ? FunctionEdits.OwnSymbolId(_session.Draft, f.Role) : FunctionEdits.FreeSymbolId(_session.State, f.Role, _lookup);
            Apply(FunctionEdits.CopyForThisPart(f, id));
        }
    }

    private void AutoMap()
    {
        if (_function is { Symbol: { } symbol } f)
        {
            Apply(FunctionEdits.AutoMap(f.Role, symbol));
        }
    }

    private void Remove()
    {
        if (_function is { } f)
        {
            Apply(FunctionEdits.Remove(f.Role));
        }
    }
}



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
        var defs = _library.AttributeDefs.Where(d => d.AppliesTo(part.Category)).ToList();
        var own = part.OwnAttributes.Where(o => defs.All(d => d.Key != o.Key)).ToList();
        var others = part.Attributes.Keys.Where(k => defs.All(d => d.Key != k) && own.All(o => o.Key != k)).Order(StringComparer.Ordinal).ToList();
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
                    p => p.Attributes.TryGetValue(def.Key, out var stored) ? def.FormatValue(stored) : string.Empty,
                    v => def.ParseValue(v) is { } kept ? PartEdits.Attribute(def.Key, kept) : null, Apply, choices));
            }

            foreach (var def in own)
            {
                Fields.Add(new EditorField(AttributeChecks.AttributeField(def.Key), Label(def), FieldKind.Text,
                    p => p.Attributes.TryGetValue(def.Key, out var stored) ? def.FormatValue(stored) : string.Empty,
                    v => v.Trim().Length == 0 ? PartEdits.RemoveAttribute(def.Key) : def.ParseValue(v) is { } kept ? PartEdits.Attribute(def.Key, kept) : null, Apply));
            }

            foreach (var key in others)
            {
                Fields.Add(new EditorField(AttributeChecks.AttributeField(key), PartAttributes.NameOf(part, [], key, language), FieldKind.Text,
                    p => PartAttributes.ValueOf(p, [], key), v => v.Trim().Length == 0 ? PartEdits.RemoveAttribute(key) : PartEdits.Attribute(key, v.Trim()), Apply));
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
        var taken = draft.Attributes.Keys.Concat(draft.OwnAttributes.Select(d => d.Key)).Concat(_library.AttributeDefs.Select(d => d.Key));
        return FreeAttributes.Read(text[..at], text[(at + 1)..], CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, taken) is var (definition, value)
            ? PartEdits.OwnAttribute(definition, value)
            : null;
    }
}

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
        var attributes = PartAttributes.Keys(part, _library.AttributeDefs).Where(k => part.Attributes.TryGetValue(k, out var v) && v.Length > 0 && k != part.Template?.ValueAttribute).ToList();
        (string Field, string Label)[] rows =
        [
            (Dcad.Core.Model.TextField.Description, LibraryStrings.PropDescription),
            (Dcad.Core.Model.TextField.Part, LibraryStrings.PropPartNumber),
            (Dcad.Core.Model.TextField.Manufacturer, LibraryStrings.PropManufacturer),
            (Dcad.Core.Model.TextField.Location, LibraryStrings.PropLocation),
            .. attributes.Select(k => (Dcad.Core.Model.TextField.Attribute(k), PartAttributes.NameOf(part, _library.AttributeDefs, k, language))),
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
                    .. Dcad.Core.Model.TextStyle.Heights.Select(h => new FieldChoice(Mm(h), Mm(h) + " mm")),
                    .. height.Length > 0 && !Dcad.Core.Model.TextStyle.Heights.Select(Mm).Contains(height) ? [new FieldChoice(height, height + " mm")] : Array.Empty<FieldChoice>(),
                ];
                FieldChoice[] colours =
                [
                    new(Default, LibraryStrings.TextStyleDefault),
                    .. Dcad.Core.Model.TextColors.Palette.Select(c => new FieldChoice(Dcad.Core.Model.TextStyle.ColorText(c.Rgb), $"{c.Code} · {LibraryStrings.ColorName(c.Code)}")),
                    .. colour.Length > 0 && !Dcad.Core.Model.TextColors.Palette.Any(c => Dcad.Core.Model.TextStyle.ColorText(c.Rgb) == colour) ? [new FieldChoice(colour, colour)] : Array.Empty<FieldChoice>(),
                ];
                Fields.Add(new EditorField($"style:{kind}:height", LibraryStrings.Format(LibraryStrings.TextStyleHeightOf, name), FieldKind.Choice,
                    p => HeightOf(p, kind),
                    v => PartEdits.TextStyle(kind, s => s with { HeightMm = v.Length == 0 ? null : double.Parse(v, CultureInfo.InvariantCulture) }),
                    e => _session.Apply(e), heights));
                Fields.Add(new EditorField($"style:{kind}:color", LibraryStrings.Format(LibraryStrings.TextStyleColorOf, name), FieldKind.Choice,
                    p => ColorOf(p, kind),
                    v => PartEdits.TextStyle(kind, s => s with { Color = Dcad.Core.Model.TextStyle.TryParseColor(v, out var rgb) ? rgb : null }),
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
        part.TextStyles.GetValueOrDefault(kind)?.Color is { } rgb ? Dcad.Core.Model.TextStyle.ColorText(rgb) : Default;

    private static (string Kind, string Name)[] Kinds() =>
    [
        (Dcad.Core.Model.TextField.KindTag, LibraryStrings.TextKindTag),
        (Dcad.Core.Model.TextField.KindProperty, LibraryStrings.TextKindProperty),
        (Dcad.Core.Model.TextField.KindPinNumber, LibraryStrings.TextKindPinNumber),
        (Dcad.Core.Model.TextField.KindPinName, LibraryStrings.TextKindPinName),
    ];

    private static string Mm(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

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
        var numbers = _library.AttributeDefs.Where(d => d.Kind == AttributeKind.Number && d.AppliesTo(part.Category)).ToList();
        var symbols = part.SymbolMaps.Select(m => m.Symbol).Distinct().ToList();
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

/// <summary>CE §7, a connection point: the part pin it is and that pin's data; renaming comes with the pin table (S4 e).</summary>
public sealed class PinSection : PartEditorSection
{
    public const string SectionId = "pin";

    private const string NotDrawn = "-";

    private readonly PartEditSession _session;
    private readonly List<EditorField> _fixed;
    private LocalPinRef? _pin;
    private string? _symbolPin;
    private string? _role;
    private string _title = string.Empty;

    public PinSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Session;
        _session = session;
        void Apply(IPartEdit edit) => session.Apply(edit);
        IReadOnlyList<FieldChoice> functions = [.. Enum.GetValues<PinFunction>().Select(f => new FieldChoice(f.ToString(), PinFunctionName(f)))];
        _fixed =
        [
            // CE-13: a new designation renames the part pin; links and every map follow (one step).
            new("partPin", LibraryStrings.FieldPartPin, FieldKind.Text, _ => _pin?.Pin ?? "?",
                v => _pin is { } pin ? PinEdits.Rename(session.Draft, pin, v) : null, Apply),
            new("port", LibraryStrings.FieldPort, FieldKind.ReadOnly, _ => _pin?.Port ?? string.Empty, null, Apply),
            new("pinName", LibraryStrings.FieldPinName, FieldKind.Text, p => PinOf(p)?.Name ?? string.Empty,
                v => Cell(PinCells.Name, v), Apply),
            new("pinFunction", LibraryStrings.FieldPinFunction, FieldKind.Choice, p => (PinOf(p)?.Function ?? PinFunction.Signal).ToString(),
                v => Cell(PinCells.Function, v), Apply, functions),
            new("maxCurrent", LibraryStrings.FieldMaxCurrent, FieldKind.Text, p => Number(PinOf(p)?.MaxCurrentA),
                v => Cell(PinCells.MaxCurrent, v), Apply),
            new("csa", LibraryStrings.FieldCsa, FieldKind.Text, p => Number(PinOf(p)?.RecommendedCsaMm2),
                v => Cell(PinCells.Csa, v), Apply),
            new("ioKind", LibraryStrings.FieldIoKind, FieldKind.Choice, p => PinOf(p)?.Io is { } io ? IoKinds.Code(io.Kind) : "-",
                v => Cell(PinCells.IoKind, v), Apply,
                [new FieldChoice("-", "–"), .. IoKinds.All.Select(k => new FieldChoice(IoKinds.Code(k), $"{IoKinds.Code(k)}  {k}"))]),
            new("channel", LibraryStrings.FieldChannel, FieldKind.Text, p => PinOf(p)?.Io?.ChannelName ?? string.Empty,
                v => Cell(PinCells.Channel, v), Apply),
            new("symbolPin", LibraryStrings.FieldSymbolPin, FieldKind.ReadOnly, _ => _symbolPin ?? "–", null, Apply),
        ];
        Fields = _fixed;
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public IReadOnlyList<EditorField> Fields { get; private set; }

    public LocalPinRef? Pin => _pin;

    public static string PinFunctionName(PinFunction function) => function switch
    {
        PinFunction.Signal => LibraryStrings.PinFnSignal,
        PinFunction.Power => LibraryStrings.PinFnPower,
        PinFunction.Ground => LibraryStrings.PinFnGround,
        PinFunction.CanH => LibraryStrings.PinFnCanH,
        PinFunction.CanL => LibraryStrings.PinFnCanL,
        PinFunction.LinBus => LibraryStrings.PinFnLinBus,
        PinFunction.Shield => LibraryStrings.PinFnShield,
        PinFunction.NotConnected => LibraryStrings.PinFnNotConnected,
        _ => LibraryStrings.PinFnOther,
    };

    /// <summary>A part pin, or one connection point alone (an unmapped one of a shared drawing shows ? to map).</summary>
    public override bool AppliesTo(EditorSelection selection) =>
        selection?.Kind == SelectionKind.Pin
        || (selection?.Kind == SelectionKind.Drawing && selection.Items is { Pins.Count: 1, Primitives.Count: 0, Anchors.Count: 0 });

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var function = selection?.Role is { } role ? functions.FirstOrDefault(f => f.Role == role) : null;
        _role = function?.Role;
        if (selection?.Kind == SelectionKind.Drawing && selection.Items.Pins.Count == 1)
        {
            _symbolPin = selection.Items.Pins.First();
            _pin = function?.PartPinOf(_symbolPin);
        }
        else
        {
            _pin = selection?.Pin;
            _symbolPin = _pin is { } pin ? function?.SymbolPinOf(pin) : null;
        }

        _title = LibraryStrings.Format(LibraryStrings.SectionPin, _pin?.Pin ?? _symbolPin ?? "?");

        // CE-13 mapping by clicking: which part pin this connection point is drawn as.
        if (_role is { } mapRole && _symbolPin is { } symbolPin)
        {
            IReadOnlyList<FieldChoice> pins =
            [
                new(NotDrawn, LibraryStrings.NotDrawn),
                .. _session.Draft.Ports.SelectMany(port => port.Pins.Select(x => new FieldChoice($"{port.Id}.{x.Id}", $"{port.Id}.{x.Id}  {x.Name}".TrimEnd()))),
            ];
            var drawnAs = new EditorField("drawnAs", LibraryStrings.FieldDrawnAs, FieldKind.Choice, _ => _pin is { } p ? $"{p.Port}.{p.Pin}" : NotDrawn,
                v => PinEdits.MapPin(mapRole, symbolPin, v == NotDrawn ? null : ParseRef(v)), e => _session.Apply(e), pins);
            Fields = [drawnAs, .. _fixed];
        }
        else
        {
            Fields = _fixed;
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Fields));
    }

    private static LocalPinRef? ParseRef(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 ? new LocalPinRef(text[..dot], text[(dot + 1)..]) : null;
    }

    public override void Refresh(Part part, bool editable)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var field in Fields)
        {
            field.Refresh(part, editable && PinOf(part) is not null);
        }
    }

    public override bool Shows(string field) => field == "pins";

    /// <summary>Empty = none; otherwise a number ≥ 0 (a comma is read as the decimal point).</summary>
    internal static bool ParseNumber(string text, out double? value)
    {
        value = null;
        var trimmed = text.Trim().Replace(',', '.');
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n >= 0)
        {
            value = n;
            return true;
        }

        return false;
    }

    private static string Number(double? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>The same edit the pin grid makes for this cell (D-98).</summary>
    private IPartEdit? Cell(string cell, string value) =>
        _pin is { } pin ? PinCells.Edit(_session.Draft, pin, cell, value) : null;

    private PinDef? PinOf(Part part) =>
        _pin is { } pin ? part.Ports.FirstOrDefault(p => p.Id == pin.Port)?.Pins.FirstOrDefault(x => x.Id == pin.Pin) : null;
}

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

/// <summary>The factory list of the editor's Properties sections (D-78): adding, removing or reordering one touches this
/// list only. Each says which selection it applies to (CE §7).</summary>
public static class PartEditorSections
{
    public static IReadOnlyList<Func<PartEditorContext, PartEditorSection>> All { get; } =
    [
        // D-99: what is selected first, then the component's cards (Component, Electrical data, Advanced, Template).
        context => new PinSection(context),
        context => new GraphicSection(context),
        context => new FunctionSection(context),
        context => new SymbolSection(context),
        context => new GeneralSection(context),
        context => new AttributesSection(context),
        context => new ShownTextsSection(context),
        context => new TextStylesSection(context),
        context => new AdvancedSection(context),
        context => new TemplateSection(context),
    ];
}
