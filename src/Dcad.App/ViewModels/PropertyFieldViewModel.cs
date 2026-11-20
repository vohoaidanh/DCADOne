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
    private string? _value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Placeholder))]
    private bool _isMixed;

    internal PropertyFieldViewModel(PropertyField field, Action<PropertyFieldViewModel, string>? commit)
    {
        ArgumentNullException.ThrowIfNull(field);
        _field = field;
        _commit = field.Write is null ? null : commit;
    }

    public string Label => _field.Label;

    public IReadOnlyList<string>? Options => _field.Choices;

    public bool IsChoice => Options is not null;

    public bool IsText => Options is null;

    public bool IsReadOnly => _field.Write is null;

    /// <summary>S9: the colours the value can be picked from (empty = no palette).</summary>
    public IReadOnlyList<SwatchViewModel> Swatches { get; private set; } = [];

    public bool HasSwatches => Swatches.Count > 0;

    /// <summary>The colour of the current value, when it is one of <see cref="Swatches"/>: the palette button shows it.</summary>
    public Avalonia.Media.IBrush? ValueSwatch => Swatches.FirstOrDefault(s => string.Equals(s.Value, Value, StringComparison.OrdinalIgnoreCase))?.Brush;

    public bool IsEditable => _field.Write is not null;

    /// <summary>Shown in an empty editor when the selected entities differ.</summary>
    public string? Placeholder => IsMixed ? Strings.PropertiesMixed : null;

    internal PropertyEdit Write(ProjectDocument document, string value) =>
        _field.Write?.Invoke(document, value) ?? PropertyEdit.Invalid($"{Label} is read-only.");

    public void Refresh(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (_field.Swatches is { } palette && _field.Write is not null)
        {
            Swatches = [.. palette(document).Select(s => new SwatchViewModel(s.Value, s.Label, SwatchBrush.Of(s.Rgb)!, new CommunityToolkit.Mvvm.Input.RelayCommand(() => Value = s.Value)))];
            OnPropertyChanged(nameof(Swatches));
            OnPropertyChanged(nameof(HasSwatches));
        }

        var values = _field.Read(document).Distinct(StringComparer.Ordinal).ToList();
        _refreshing = true;
        try
        {
            IsMixed = values.Count > 1;
            Value = values.Count == 1 ? values[0] : IsChoice ? null : string.Empty;
        }
        finally
        {
            _refreshing = false;
        }
    }

    partial void OnValueChanged(string? value)
    {
        OnPropertyChanged(nameof(ValueSwatch));
        // A mixed field left empty (or a cleared drop-down) means "leave each as it is", not "set all to empty".
        if (_refreshing || value is null || (IsMixed && value.Length == 0))
        {
            return;
        }

        _commit?.Invoke(this, value);
    }
}
