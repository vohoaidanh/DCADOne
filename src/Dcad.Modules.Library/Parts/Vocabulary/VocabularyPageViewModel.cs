// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Parts.Vocabulary;

/// <summary>A library of the user's own the table edits.</summary>
public sealed record VocabularySource(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// P9 (ADR 0023 §2): the product groups or the function types of one library of the user's own as a table - typed in place,
/// rows added and deleted, then saved as the library's file (a company adds its own; dcad's are read-only and not listed).
/// Nothing is written until Save; the check runs first.
/// </summary>
public sealed partial class VocabularyPageViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private List<object> _items = [];

    [ObservableProperty]
    private VocabularySource? _selectedSource;

    [ObservableProperty]
    private VocabularyRowViewModel? _selectedRow;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _messageIsError;

    public VocabularyPageViewModel(IUiHost host, IVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        Vocabulary = vocabulary ?? throw new ArgumentNullException(nameof(vocabulary));
        Sources = [.. host.Library.Sources.Where(s => s is { Kind: LibrarySourceKind.User, ReadOnly: false, Missing: false }).Select(s => new VocabularySource(s.Id, s.Name))];
        if (Sources.Count == 0)
        {
            Show(LibraryStrings.PartsNoWritable, error: true);
        }

        SelectedSource = Sources.Count > 0 ? Sources[0] : null;
    }

    public IVocabulary Vocabulary { get; }

    public string Title => Vocabulary.Title;

    public IReadOnlyList<VocabularySource> Sources { get; }

    public IReadOnlyList<VocabularyColumn> Columns => Vocabulary.Columns;

    public ObservableCollection<VocabularyRowViewModel> Rows { get; } = [];

    public bool HasMessage => Message is not null;

    public bool HasSource => SelectedSource is not null;

    partial void OnSelectedSourceChanged(VocabularySource? value)
    {
        OnPropertyChanged(nameof(HasSource));
        Load();
    }

    /// <summary>One cell typed: the item changes in the table (saved with Save), or the message says why not.</summary>
    public bool SetCell(VocabularyRowViewModel row, int column, string text)
    {
        ArgumentNullException.ThrowIfNull(row);
        var at = Rows.IndexOf(row);
        if (at < 0 || column < 0 || column >= Columns.Count)
        {
            return false;
        }

        var written = Columns[column].Write(_items[at], text);
        if (written.Item is not { } item)
        {
            Show(written.Error ?? string.Empty, error: true);
            return false;
        }

        _items[at] = item;
        IsDirty = true;
        Message = null;
        return true;
    }

    [RelayCommand]
    private void Add()
    {
        if (SelectedSource is not { } source)
        {
            return;
        }

        var item = Vocabulary.NewItem(_items, source.Id);
        _items.Add(item);
        Rows.Add(new VocabularyRowViewModel(this, item));
        SelectedRow = Rows[^1];
        IsDirty = true;
    }

    [RelayCommand]
    private void Delete()
    {
        var at = SelectedRow is { } row ? Rows.IndexOf(row) : -1;
        if (at < 0)
        {
            return;
        }

        _items.RemoveAt(at);
        Rows.RemoveAt(at);
        IsDirty = true;
    }

    [RelayCommand]
    private void Save()
    {
        if (SelectedSource is not { } source)
        {
            return;
        }

        if (Vocabulary.Check(_items) is { } problem)
        {
            Show(problem, error: true);
            return;
        }

        var result = Vocabulary.Save(_host.Library, source.Id, _items);
        if (!result.Succeeded)
        {
            Show(result.Error ?? string.Empty, error: true);
            return;
        }

        IsDirty = false;
        Show(LibraryStrings.Format(LibraryStrings.VocabularySaved, _items.Count, source.Name), error: false);
    }

    [RelayCommand]
    private void Revert() => Load();

    private void Load()
    {
        _items = SelectedSource is { } source ? [.. Vocabulary.Load(_host.Library, source.Id)] : [];
        Rows.Clear();
        foreach (var item in _items)
        {
            Rows.Add(new VocabularyRowViewModel(this, item));
        }

        IsDirty = false;
    }

    private void Show(string message, bool error)
    {
        Message = message;
        MessageIsError = error;
    }
}

/// <summary>One item as a row: a cell per column (the grid binds <c>Cells[i].Text</c>).</summary>
public sealed class VocabularyRowViewModel
{
    public VocabularyRowViewModel(VocabularyPageViewModel page, object item)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(item);
        Cells = new([.. page.Columns.Select((c, i) => new VocabularyCellViewModel(page, this, i, c.Read(item)))]);
    }

    /// <summary>As the parts table's: a list with an indexer of its own, which the grid binds.</summary>
    public ReadOnlyCollection<VocabularyCellViewModel> Cells { get; }
}

/// <summary>One cell of a vocabulary row.</summary>
public sealed class VocabularyCellViewModel(VocabularyPageViewModel page, VocabularyRowViewModel row, int column, string text) : ObservableObject
{
    private string _text = text;

    public string Text
    {
        get => _text;
        set
        {
            if (value == _text)
            {
                return;
            }

            var before = _text;
            _text = value ?? string.Empty;
            if (!page.SetCell(row, column, _text))
            {
                _text = before;
                OnPropertyChanged();
            }
        }
    }
}
