// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.App.ViewModels;

/// <summary>
/// How a property edit is turned into commands: the commands for every selected entity (run by the panel as one
/// <see cref="Transaction"/>, so one undo step), or an error for an invalid value.
/// </summary>
public sealed record PropertyEdit(IReadOnlyList<IDocumentCommand> Commands, string? Error)
{
    /// <summary>Run after the commands succeeded (e.g. remember a "last used" value).</summary>
    public Action? Applied { get; init; }

    public static PropertyEdit Of(IEnumerable<IDocumentCommand> commands) => new(commands.ToList(), null);

    public static PropertyEdit Invalid(string error) => new([], error);
}

/// <summary>
/// One row of the Properties panel (M5-T8): a label and the value shared by every selected entity, or
/// <see cref="IsMixed"/> when they differ (multi-select edits common fields, docs/07-ui-ux.md section 3). A
/// choice field (<see cref="Options"/> not null) shows a drop-down, any other a text box. Setting
/// <see cref="Value"/> commits it through the owning panel; <see cref="Refresh"/> re-reads it from the document.
/// </summary>
public sealed partial class PropertyFieldViewModel : ObservableObject
{
    private readonly Func<ProjectDocument, IReadOnlyList<string>> _read;
    private readonly Func<ProjectDocument, string, PropertyEdit>? _write;
    private readonly Action<PropertyFieldViewModel, string>? _commit;
    private bool _refreshing;

    [ObservableProperty]
    private string? _value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Placeholder))]
    private bool _isMixed;

    internal PropertyFieldViewModel(
        string label,
        Func<ProjectDocument, IReadOnlyList<string>> read,
        Func<ProjectDocument, string, PropertyEdit>? write,
        Action<PropertyFieldViewModel, string>? commit,
        IReadOnlyList<string>? options = null)
    {
        Label = label;
        _read = read;
        _write = write;
        _commit = commit;
        Options = options;
    }

    public string Label { get; }

    public IReadOnlyList<string>? Options { get; }

    public bool IsChoice => Options is not null;

    public bool IsText => Options is null;

    public bool IsReadOnly => _write is null;

    public bool IsEditable => _write is not null;

    /// <summary>Shown in an empty editor when the selected entities differ.</summary>
    public string? Placeholder => IsMixed ? Strings.PropertiesMixed : null;

    internal PropertyEdit Write(ProjectDocument document, string value) =>
        _write?.Invoke(document, value) ?? PropertyEdit.Invalid($"{Label} is read-only.");

    public void Refresh(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var values = _read(document).Distinct(StringComparer.Ordinal).ToList();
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
        // A mixed field left empty (or a cleared drop-down) means "leave each as it is", not "set all to empty".
        if (_refreshing || value is null || (IsMixed && value.Length == 0))
        {
            return;
        }

        _commit?.Invoke(this, value);
    }
}
