// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Selection;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>A titled group of fields in the Properties column, as a contribution gave it; CR-25: it folds, and a folded
/// section stays folded for the session (by its title without a count).</summary>
public sealed partial class PropertySectionViewModel : ObservableObject
{
    private static readonly HashSet<string> Folded = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Opened = new(StringComparer.Ordinal); // of the sections that start folded (CR-46)
    private readonly PropertySection _section;

    [ObservableProperty]
    private string? _summary;

    [ObservableProperty]
    private bool _isExpanded;

    public PropertySectionViewModel(PropertySection section, IReadOnlyList<PropertyFieldViewModel> fields, IReadOnlyList<PropertyActionViewModel> links)
    {
        ArgumentNullException.ThrowIfNull(section);
        _section = section;
        Title = section.Title;
        Fields = fields;
        Links = links;
        _isExpanded = section.StartsFolded ? Opened.Contains(Key) : !Folded.Contains(Key);
    }

    /// <summary>CR-46: the commands under the fields.</summary>
    public IReadOnlyList<PropertyActionViewModel> Links { get; }

    internal void RefreshSummary(ProjectDocument document) => Summary = _section.Summary?.Invoke(document);

    public string Title { get; }

    public IReadOnlyList<PropertyFieldViewModel> Fields { get; }

    private string Key => Title.Split(" (", 2)[0];

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            Folded.Remove(Key);
            Opened.Add(Key);
        }
        else
        {
            Folded.Add(Key);
            Opened.Remove(Key);
        }
    }
}

/// <summary>A button over the sections (Change part…): runs its command by name.</summary>
public sealed record PropertyActionViewModel(string Label, ICommand Run);

/// <summary>
/// The Properties column (M5-T8, D-72): only the frame. What to show for the shared <see cref="SelectionModel"/> comes
/// from the <see cref="IPropertySectionContribution"/>s, asked by order on every selection change; the frame lays their
/// sections out, shows a common value or <i>(varies)</i> for a multi-selection, and runs every edit as ONE
/// <see cref="Transaction"/> (one undo step). Invalid values and rejected commands are shown in <see cref="Error"/> and
/// the fields re-read the document. A contribution that throws is reported there, never thrown out of the column.
/// </summary>
public sealed partial class PropertiesViewModel : ObservableObject
{
    private readonly ProjectSessionViewModel _session;
    private readonly SelectionModel _selection;
    private readonly IUiHost _host;
    private readonly IReadOnlyList<IPropertySectionContribution> _sections;
    private readonly IReadOnlyList<IPropertyEditorContribution> _editors;
    private readonly List<PropertyContent> _contents = [];
    private DocumentStore? _attachedStore;

    [ObservableProperty]
    private string? _error;

    /// <summary>The header for what is selected ("3 symbols, 2 wires", "Wire 14"); null when no contribution gives one.</summary>
    [ObservableProperty]
    private string? _selectionSummary;

    /// <summary>The line under the header (SC-PROP-03, SC-PROP-04); null otherwise.</summary>
    [ObservableProperty]
    private string? _selectionDetail;

    /// <summary>They are of more than one kind.</summary>
    [ObservableProperty]
    private bool _isMixedSelection;

    /// <summary>A contribution's preview over the sections (SH-09, PN-11).</summary>
    [ObservableProperty]
    private object? _preview;

    /// <param name="sections">The contributed sections (D-72), asked by <see cref="IPropertySectionContribution.Order"/>.</param>
    /// <param name="editors">Contributed free-form editors (M5-T13), shown below the sections when they apply.</param>
    public PropertiesViewModel(
        ProjectSessionViewModel session,
        SelectionModel selection,
        IUiHost host,
        IEnumerable<IPropertySectionContribution> sections,
        IEnumerable<IPropertyEditorContribution>? editors = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(sections);
        _session = session;
        _selection = selection;
        _host = host;
        _sections = [.. sections.OrderBy(s => s.Order)];
        _editors = editors?.ToList() ?? [];
        _session.PropertyChanged += OnSessionPropertyChanged;
        _selection.Changed += (_, _) => Rebuild();
        _host.ActiveDocumentChanged += (_, _) => Rebuild(); // CR-25: what a page shows (its sheet) is not shown over a table
        Attach(_session.Store);
    }

    public ObservableCollection<PropertySectionViewModel> Sections { get; } = [];

    public ObservableCollection<PropertyActionViewModel> Actions { get; } = [];

    public ObservableCollection<ContributedEditor> Editors { get; } = [];

    public bool IsEmpty => Sections.Count == 0 && Editors.Count == 0;

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Attach(_session.Store);
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Rebuild();
    }

    // Entities that are gone are pruned by the SelectionModel (which then rebuilds); until then the fields skip them.
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (_contents.Any(c => Safely(() => c.RebuildWhen?.Invoke(e) ?? false)))
        {
            Rebuild();
        }
        else
        {
            RefreshValues();
        }
    }

    private void RefreshValues()
    {
        if (_attachedStore is not { } store)
        {
            return;
        }

        foreach (var field in Sections.SelectMany(s => s.Fields))
        {
            Safely(() => field.Refresh(store.Current));
        }

        foreach (var section in Sections)
        {
            Safely(() => section.RefreshSummary(store.Current));
        }

        // The header says a wire's number, ends and spec: it changes with the document too.
        SelectionSummary = _contents.Select(c => Safely(() => c.Header?.Invoke(store.Current))).FirstOrDefault(h => h is not null);
        SelectionDetail = _contents.Select(c => Safely(() => c.Detail?.Invoke(store.Current))).FirstOrDefault(h => h is not null);
    }

    private PropertyActionViewModel ActionOf(PropertyAction action) => new(action.Label, new RelayCommand(() => _host.RunCommand(action.Command)));

    private void Rebuild()
    {
        Sections.Clear();
        Actions.Clear();
        _contents.Clear();
        Error = null;
        SelectionSummary = null;
        SelectionDetail = null;
        IsMixedSelection = false;
        Preview = null;
        if (_attachedStore is { } store)
        {
            var selection = _selection.Current.Prune(store.Current);
            var context = new PropertyContext(_host, store, selection.Items);
            foreach (var contribution in _sections)
            {
                if (Safely(() => contribution.Create(context)) is not { } content)
                {
                    continue;
                }

                _contents.Add(content);
                foreach (var section in content.Sections)
                {
                    Sections.Add(new PropertySectionViewModel(section, [.. section.Fields.Select(f => new PropertyFieldViewModel(f, Commit))], [.. section.Links.Select(ActionOf)]));
                }

                foreach (var action in content.Actions)
                {
                    Actions.Add(ActionOf(action));
                }

                IsMixedSelection |= content.IsMixed;
                Preview ??= content.Preview;
            }

            RefreshValues();
        }

        Editors.Clear();
        if (_attachedStore is not null)
        {
            foreach (var editor in _editors.Where(e => e.AppliesTo(_host.Selection)))
            {
                Editors.Add(new ContributedEditor(editor.Title, editor.CreateContent(_host)));
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    // True while an edit is written and the fields re-read: a field's editor answering that re-read is not a new edit.
    private bool _committing;

    private void Commit(PropertyFieldViewModel field, string value)
    {
        if (_attachedStore is not { } store || _committing)
        {
            return;
        }

        _committing = true;
        try
        {
            CommitCore(store, field, value);
        }
        finally
        {
            _committing = false;
        }
    }

    private void CommitCore(DocumentStore store, PropertyFieldViewModel field, string value)
    {

        var edit = Safely(() => field.Write(store.Current, value)) ?? PropertyEdit.None;
        if (edit.Error is null && edit.Commands.Count > 0)
        {
            var result = store.Execute(new Transaction(Strings.Format(Strings.UndoSetField, field.Label), edit.Commands));
            Error = result.Succeeded ? null : $"{field.Label}: {string.Join("; ", result.Errors.Select(e => e.Message))}";
            if (result.Succeeded && edit.Applied is { } applied)
            {
                Safely(applied);
            }
        }
        else if (edit.Error is not null)
        {
            Error = $"{field.Label}: {edit.Error}";
        }

        // Re-read from the document: the edited value as applied, or the old one after a rejection.
        RefreshValues();
    }

    /// <summary>The column's fault barrier: a contribution's bug is said in <see cref="Error"/>, not thrown at the user.</summary>
    private T? Safely<T>(Func<T> run)
    {
        try
        {
            return run();
        }
#pragma warning disable CA1031 // contributed code: anything it throws is reported, the column keeps working
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = Strings.PropertiesContributionFailed.Replace("{0}", ex.Message, StringComparison.Ordinal);
            return default;
        }
    }

    private void Safely(Action run) => Safely(() =>
    {
        run();
        return true;
    });
}
