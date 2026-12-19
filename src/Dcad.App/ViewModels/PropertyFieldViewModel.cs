// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>
/// One row of the Properties column (M5-T8) over a contributed <see cref="PropertyField"/>: its label and the value
/// shared by every selected entity, or <see cref="IsMixed"/> when they differ (multi-select edits common fields,
/// docs/07-ui-ux.md section 3). A choice field (<see cref="Options"/> not null) shows a drop-down, any other a text box.
/// Setting <see cref="Value"/> commits it through the owning column; <see cref="Refresh"/> re-reads it from the document.
/// </summary>
public sealed partial class PropertyFieldViewModel : ObservableObject
{
    private readonly PropertyField _field;
    private readonly Action<PropertyFieldViewModel, string>? _commit;
    private bool _refreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Checked), nameof(ShownValue), nameof(CanGoBack))]
    private string? _value;

    /// <summary>D-110: the values offered while typing (refreshed with the document).</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _suggestionList = [];

    /// <summary>D-110: the unit after the value ("mm", "AWG"); null = none.</summary>
    [ObservableProperty]
    private string? _unitText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Placeholder), nameof(CanGoBack))]
    private bool _isMixed;

    internal PropertyFieldViewModel(PropertyField field, Action<PropertyFieldViewModel, string>? commit)
    {
        ArgumentNullException.ThrowIfNull(field);
        _field = field;
        _commit = field.Write is null ? null : commit;
        Beside = field.Beside is null ? null : new PropertyFieldViewModel(field.Beside, commit);
    }

    /// <summary>CR-46: the second text of the row (a date beside who signed); null = none.</summary>
    public PropertyFieldViewModel? Beside { get; }

    public bool HasBeside => Beside is not null;

    /// <summary>The row's fields: this one and <see cref="Beside"/>.</summary>
    internal IEnumerable<PropertyFieldViewModel> WithBeside => Beside is null ? [this] : [this, Beside];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Placeholder), nameof(CanGoBack), nameof(GoBackTip))]
    private string? _fallbackText;

    [ObservableProperty]
    private string? _warningText;

    /// <summary>CR-46: the field has a value of its own over the one it falls back to.</summary>
    public bool CanGoBack => IsEditable && !IsMixed && !string.IsNullOrEmpty(Value) && !string.IsNullOrEmpty(FallbackText);

    public string GoBackTip => Strings.Format(Strings.PropertiesGoBack, FallbackText ?? string.Empty);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void GoBack() => Value = string.Empty;

    public string Label => _field.Label;

    public IReadOnlyList<string>? Options => _field.Choices;

    /// <summary>D-110: a check box.</summary>
    public bool IsToggle => _field.IsToggle;

    /// <summary>CR-28: a drop-down of colour swatches (a wire's colour, its stripe).</summary>
    public bool IsSwatchChoice => !IsToggle && Options is not null && _field.Swatches is not null && IsEditable;

    /// <summary>The palette button beside a text box (a colour that may also be typed).</summary>
    public bool HasSwatchButton => HasSwatches && !IsSwatchChoice;

    /// <summary>CR-28: what the field is for (tooltip of its info mark); null = none.</summary>
    public string? Hint => _field.Hint;

    public bool HasHint => !string.IsNullOrEmpty(_field.Hint);

    /// <summary>The swatch of the value, for <see cref="IsSwatchChoice"/>; picking one writes its value.</summary>
    public SwatchViewModel? SelectedSwatch
    {
        get => Swatches.FirstOrDefault(s => string.Equals(s.Value, Value ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is not null && !string.Equals(value.Value, Value, StringComparison.OrdinalIgnoreCase))
            {
                IsMixed = false;
                Value = value.Value;
            }
        }
    }

    /// <summary>D-110: an editable drop-down of the project's values.</summary>
    public bool IsSuggest => !IsToggle && Options is null && _field.Suggestions is not null && IsEditable;

    public bool IsChoice => !IsToggle && Options is not null && _field.Swatches is null && IsEditable;

    public bool IsText => !IsToggle && Options is null && !IsSuggest && IsEditable;

    /// <summary>CR-25: a value that cannot be edited is shown as text, not as a dimmed box.</summary>
    public bool IsReadOnlyText => !IsToggle && !IsEditable;

    public bool IsReadOnly => _field.Write is null;

    /// <summary>A read-only value as shown: the value and its unit, "(varies)" when they differ.</summary>
    public string ShownValue => IsMixed ? Strings.PropertiesMixed : string.IsNullOrEmpty(Value) ? "—" : UnitText is { } unit ? $"{Value} {unit}" : Value;

    /// <summary>D-110: the check box - null while the selected entities differ; checking writes <see cref="PropertyField.True"/> / <see cref="PropertyField.False"/>.</summary>
    public bool? Checked
    {
        get => IsMixed ? null : Value == PropertyField.True;
        set
        {
            if (value is { } on)
            {
                IsMixed = false;
                Value = on ? PropertyField.True : PropertyField.False;
            }
        }
    }

    /// <summary>S9: the colours the value can be picked from (empty = no palette).</summary>
    public IReadOnlyList<SwatchViewModel> Swatches { get; private set; } = [];

    private IReadOnlyList<ColourSwatch> _palette = [];

    public bool HasSwatches => Swatches.Count > 0;

    /// <summary>The colour of the current value, when it is one of <see cref="Swatches"/>: the palette button shows it.</summary>
    public Avalonia.Media.IBrush? ValueSwatch => Swatches.FirstOrDefault(s => string.Equals(s.Value, Value, StringComparison.OrdinalIgnoreCase))?.Brush;

    public bool IsEditable => _field.Write is not null;

    /// <summary>Shown in an empty editor: that the selected entities differ, the value that counts instead (CR-46), or an example.</summary>
    public string? Placeholder => IsMixed ? Strings.PropertiesMixed : string.IsNullOrEmpty(FallbackText) ? _field.Example : FallbackText;

    internal PropertyEdit Write(ProjectDocument document, string value) =>
        _field.Write?.Invoke(document, value) ?? PropertyEdit.Invalid($"{Label} is read-only.");

    public void Refresh(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        // Everything a refresh changes is the document's value, not an edit: a drop-down that re-syncs its selection to a
        // new item list writes Value back, and committing that would refresh again - for ever (a stack overflow).
        _refreshing = true;
        try
        {
            RefreshFrom(document);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void RefreshFrom(ProjectDocument document)
    {
        // CR-29: the swatches are rebuilt only when the palette changes - a new list would make a drop-down drop its
        // selected colour (a stripe picked, then the colour box shown empty).
        if (_field.Swatches is { } palette && _field.Write is not null && palette(document) is var colours && !colours.SequenceEqual(_palette))
        {
            _palette = colours;
            Swatches = [.. colours.Select(s => new SwatchViewModel(s.Value, s.Label,
                s.Value.Length == 0 ? Avalonia.Media.Brushes.Transparent : SwatchBrush.Of(s.Rgb)!, new CommunityToolkit.Mvvm.Input.RelayCommand(() => Value = s.Value)))];
            OnPropertyChanged(nameof(Swatches));
            OnPropertyChanged(nameof(HasSwatches));
            OnPropertyChanged(nameof(HasSwatchButton));
        }

        if (_field.Suggestions is { } suggestions)
        {
            // Replaced only when it changes, as the swatches: a new list makes the editable drop-down pick its item again.
            if ((_field.Clearable ? [Strings.PropertiesNone, .. suggestions(document)] : suggestions(document)) is IReadOnlyList<string> list
                && !list.SequenceEqual(SuggestionList, StringComparer.Ordinal))
            {
                SuggestionList = list;
            }
        }

        UnitText = _field.Unit?.Invoke(document);
        FallbackText = _field.Fallback?.Invoke(document);
        WarningText = _field.Warning?.Invoke(document);
        Beside?.Refresh(document);
        var values = _field.Read(document).Distinct(StringComparer.Ordinal).ToList();
        IsMixed = values.Count > 1;
        Value = values.Count == 1 ? values[0] : IsChoice ? null : string.Empty;
        OnPropertyChanged(nameof(Checked));
        OnPropertyChanged(nameof(ShownValue));
        OnPropertyChanged(nameof(SelectedSwatch));
    }

    partial void OnValueChanged(string? value)
    {
        OnPropertyChanged(nameof(ValueSwatch));
        OnPropertyChanged(nameof(SelectedSwatch));
        if (_refreshing || value is null)
        {
            return;
        }

        // CR-32: "(none)" picked takes the value away, over a mixed selection too.
        if (_field.Clearable && value == Strings.PropertiesNone)
        {
            _commit?.Invoke(this, string.Empty);
            return;
        }

        // A mixed field left empty (or a cleared drop-down) means "leave each as it is", not "set all to empty".
        if (IsMixed && value.Length == 0)
        {
            return;
        }

        _commit?.Invoke(this, value);
    }
}
