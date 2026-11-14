// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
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
public abstract class PartEditorSection : ObservableObject
{
    public abstract string Id { get; }

    public abstract string Title { get; }

    /// <summary>The draft changed (an edit, undo, redo, a save); <paramref name="editable"/> false = read only.</summary>
    public abstract void Refresh(Part part, bool editable);

    /// <summary>True when this section shows the field a check names (PE-08: a click on the check opens it).</summary>
    public virtual bool Shows(string field) => false;
}

/// <summary>What a section is made from: the session to edit and the services it may read.</summary>
public sealed record PartEditorContext(PartEditSession Session, ILibraryService Library);

/// <summary>PE-04 General: maker, part number, id, description, category, tag prefix, licence, verified.</summary>
public sealed class GeneralSection : PartEditorSection
{
    public const string SectionId = "general";

    private static readonly IReadOnlyList<FieldChoice> Licences =
        [new("Proprietary", "Proprietary"), new("CC-BY-SA-4.0", "CC-BY-SA-4.0"), new("CC0-1.0", "CC0-1.0")];

    private readonly PartEditSession _session;
    private readonly EditorField _verified;
    private readonly EditorField _tagPrefix;

    public GeneralSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        void Apply(IPartEdit edit) => _session.Apply(edit);
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        IReadOnlyList<FieldChoice> categories =
            [.. PartCategories.Known.Select(c => new FieldChoice(c.Value, CategoryNames.Of(c))).OrderBy(c => c.Label, order)];
        _tagPrefix = new EditorField("tagPrefix", LibraryStrings.FieldTagPrefix, FieldKind.Text, p => p.TagPrefix ?? string.Empty, PartEdits.TagPrefix, Apply);
        _verified = new EditorField("verified", LibraryStrings.FieldVerified, FieldKind.Toggle,
            p => (p.Completeness == Completeness.Verified).ToString(CultureInfo.InvariantCulture), v => PartEdits.Verified(bool.Parse(v)), Apply);
        Fields =
        [
            new("maker", LibraryStrings.FieldMaker, FieldKind.Text, p => p.Manufacturer, v => PartEdits.Maker(v, _session.IsNew), Apply),
            new("mpn", LibraryStrings.FieldPartNumber, FieldKind.Text, p => p.Mpn, v => PartEdits.PartNumber(v, _session.IsNew), Apply),
            new("id", LibraryStrings.FieldId, FieldKind.ReadOnly, p => p.Id.Value, null, Apply),
            new("description", LibraryStrings.FieldDescription, FieldKind.Text, p => p.Description, PartEdits.Description, Apply),
            new("category", LibraryStrings.FieldCategory, FieldKind.Choice, p => p.Category.Value, v => PartEdits.Category(PartCategory.Parse(v)), Apply, categories),
            _tagPrefix,
            new("license", LibraryStrings.FieldLicense, FieldKind.Choice, p => p.Provenance?.License ?? string.Empty, PartEdits.License, Apply, Licences),
            _verified,
        ];
    }

    public override string Id => SectionId;

    public override string Title => LibraryStrings.SectionGeneral;

    public IReadOnlyList<EditorField> Fields { get; }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        // PE-04: an empty prefix is the category's; Verified only once the checks show no warning.
        _tagPrefix.Placeholder = TagPrefixes.For(part.Category);
        _verified.IsEnabled = editable && (_verified.IsOn || _session.Checks.Count == 0);
    }

    public override bool Shows(string field) => Fields.Any(f => f.Key == field);
}

/// <summary>The factory list of the editor's tabs (D-78): adding, removing or reordering a tab touches this list only.
/// Pins, Links, Functions, Symbols and Attributes join it in S4 c…e.</summary>
public static class PartEditorSections
{
    public static IReadOnlyList<Func<PartEditorContext, PartEditorSection>> All { get; } =
    [
        context => new GeneralSection(context),
    ];
}
