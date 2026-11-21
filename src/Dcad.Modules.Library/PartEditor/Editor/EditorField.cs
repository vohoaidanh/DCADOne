// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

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
