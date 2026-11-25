// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// One field of a Properties column, shown: its value, whether it can be edited, what is wrong with what was typed. Made from an
/// <see cref="EditorField{T}"/> over its session (<see cref="For"/>), so one view template serves every editor.
/// </summary>
public sealed partial class FieldViewModel : ObservableObject
{
    private readonly Func<string> _read;
    private readonly Func<string, string?> _write;
    private readonly Func<bool> _enabled;
    private readonly Func<IReadOnlyList<string>>? _choices;
    private readonly Func<string> _label;
    private readonly FieldKind _kind;
    private bool _refreshing;

    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool _isEnabled = true;

    private FieldViewModel(string key, Func<string> label, FieldKind kind, string? unit, Func<string> read, Func<string, string?> write, Func<bool> enabled, Func<IReadOnlyList<string>>? choices)
    {
        Key = key;
        _label = label;
        _kind = kind;
        Unit = unit;
        _read = read;
        _write = write;
        _enabled = enabled;
        _choices = choices;
    }

    public string Key { get; }

    public string Label => _label();

    public string? Unit { get; }

    public bool IsText => _kind is FieldKind.Text or FieldKind.Number;

    public bool IsChoice => _kind == FieldKind.Choice;

    public bool IsReadOnly => _kind == FieldKind.ReadOnly;

    public bool IsAction => _kind == FieldKind.Action;

    /// <summary>The label beside the value; an action shows its label on its button instead.</summary>
    public bool HasLabel => _kind != FieldKind.Action;

    public IReadOnlyList<string> Choices => _choices?.Invoke() ?? [];

    public bool HasError => Error is not null;

    /// <summary>The field shown over a session: typing makes the field's edit in the session.</summary>
    public static FieldViewModel For<T>(EditorField<T> field, EditSession<T> session)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(session);
        return new FieldViewModel(field.Key, field.Label, field.Kind, field.Unit, () => field.Read(session.State), text =>
        {
            var write = field.Write(session.State, text);
            if (write.Edit is { } edit)
            {
                session.Apply(edit);
            }

            return write.Error;
        }, () => !session.IsReadOnly && (field.IsEnabled?.Invoke(session.State) ?? true), field.Choices);
    }

    /// <summary>Presses an action field's button.</summary>
    public void Run()
    {
        if (_kind == FieldKind.Action && IsEnabled)
        {
            Error = _write(string.Empty);
        }
    }

    /// <summary>Takes what was typed: an edit of the session, or the reason it is not one (the field then keeps its text).</summary>
    public void Commit()
    {
        if (_refreshing || _kind is FieldKind.ReadOnly or FieldKind.Action || !IsEnabled)
        {
            return;
        }

        Error = _write(Value);
        if (Error is null)
        {
            Refresh(); // what the session made of it, in the form it is shown
        }
    }

    /// <summary>Reads the field from the state.</summary>
    public void Refresh()
    {
        _refreshing = true;
        try
        {
            Value = _read();
            IsEnabled = _enabled();
        }
        finally
        {
            _refreshing = false;
        }
    }

    partial void OnErrorChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnValueChanged(string value)
    {
        if (IsChoice && !_refreshing)
        {
            Commit();
        }
    }
}

/// <summary>A titled group of fields in a Properties column.</summary>
public sealed class SectionViewModel(string title, IReadOnlyList<FieldViewModel> fields)
{
    public string Title { get; } = title;

    public IReadOnlyList<FieldViewModel> Fields { get; } = fields;

    /// <summary>The section shown over a session.</summary>
    public static SectionViewModel For<T>(EditorSection<T> section, EditSession<T> session)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(section);
        return new SectionViewModel(section.Title(), [.. section.Fields.Select(f => FieldViewModel.For(f, session))]);
    }

    public void Refresh()
    {
        foreach (var field in Fields)
        {
            field.Refresh();
        }
    }
}
