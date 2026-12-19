// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>One page of the Properties dialog: a contribution's section (its fields) or its own <see cref="PropertyPage"/>.</summary>
public sealed class PropertiesDialogPage
{
    private readonly Func<object>? _create;
    private object? _content;

    internal PropertiesDialogPage(string title, IReadOnlyList<PropertyFieldViewModel> fields)
    {
        Title = title;
        Fields = fields;
    }

    internal PropertiesDialogPage(PropertyPage page)
    {
        Title = page.Title;
        Fields = [];
        _create = page.Content;
    }

    public string Title { get; }

    public IReadOnlyList<PropertyFieldViewModel> Fields { get; }

    public bool HasFields => _create is null;

    /// <summary>A contributed page's content, made when first shown.</summary>
    public object? Content => _create is null ? null : _content ??= _create();
}

/// <summary>
/// The Properties dialog (D-109, CR-25): the property contributions asked for the given entities - the same fields as the
/// Properties column, one page per section, plus the contributions' own pages. Edits wait: OK / Apply runs them in the order
/// they were made, each written against the document the previous one left, as ONE undo step; a rejected one stops there
/// and is shown. Cancel closes without applying what waits.
/// </summary>
public sealed partial class PropertiesDialogViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly List<PropertyContent> _contents = [];
    private readonly List<(PropertyFieldViewModel Field, string Value)> _pending = [];

    [ObservableProperty]
    private PropertiesDialogPage? _selectedPage;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool _hasChanges;

    public PropertiesDialogViewModel(DocumentStore store, IUiHost host, IEnumerable<IPropertySectionContribution> contributions, IReadOnlyCollection<EntityRef> items)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(contributions);
        ArgumentNullException.ThrowIfNull(items);
        _store = store;
        var context = new PropertyContext(host, store, items.ToHashSet());
        foreach (var contribution in contributions.OrderBy(c => c.Order))
        {
            if (Safely(() => contribution.Create(context)) is not { } content)
            {
                continue;
            }

            _contents.Add(content);
            foreach (var section in content.Sections)
            {
                Pages.Add(new PropertiesDialogPage(section.Title, [.. section.Fields.Select(f => new PropertyFieldViewModel(f, Wait))]));
            }

            foreach (var page in content.Pages)
            {
                Pages.Add(new PropertiesDialogPage(page));
            }
        }

        Refresh();
        SelectedPage = Pages.FirstOrDefault();
    }

    public ObservableCollection<PropertiesDialogPage> Pages { get; } = [];

    /// <summary>"Wire 14", "K1": the dialog's title line.</summary>
    public string Header { get; private set; } = Strings.PropertiesDialogTitle;

    /// <summary>The line under it (a wire's ends and spec).</summary>
    public string? Detail { get; private set; }

    /// <summary>Raised when the dialog should close (OK applied, Cancel, or a page took the user elsewhere).</summary>
    public event EventHandler? Closed;

    partial void OnSelectedPageChanged(PropertiesDialogPage? value)
    {
        if (value?.Content is Avalonia.StyledElement { DataContext: IPropertyPageContent page })
        {
            page.CloseRequested -= OnPageCloseRequested;
            page.CloseRequested += OnPageCloseRequested;
        }
    }

    private void OnPageCloseRequested(object? sender, EventArgs e) => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>A field edited: it waits for OK / Apply (a later edit of the same field replaces it).</summary>
    private void Wait(PropertyFieldViewModel field, string value)
    {
        _pending.RemoveAll(p => p.Field == field);
        _pending.Add((field, value));
        HasChanges = true;
        Error = null;
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Apply() => ApplyPending();

    [RelayCommand]
    private void Ok()
    {
        if (ApplyPending())
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>Runs what waits, in order, as one undo step; false (and <see cref="Error"/>) when one is refused.</summary>
    public bool ApplyPending()
    {
        var first = true;
        var description = Strings.Format(Strings.PropertiesDialogUndo, Header);
        foreach (var (field, value) in _pending.ToList())
        {
            var edit = Safely(() => field.Write(_store.Current, value)) ?? PropertyEdit.None;
            if (edit.Error is not null)
            {
                Error = $"{field.Label}: {edit.Error}";
                return Stop(field);
            }

            if (edit.Commands.Count == 0)
            {
                _pending.RemoveAll(p => p.Field == field);
                continue;
            }

            var transaction = new Transaction(description, edit.Commands);
            var result = first ? _store.Execute(transaction) : _store.ExecuteMerged(transaction);
            if (!result.Succeeded)
            {
                Error = $"{field.Label}: {string.Join("; ", result.Errors.Select(e => e.Message))}";
                return Stop(field);
            }

            first = false;
            _pending.RemoveAll(p => p.Field == field);
            if (edit.Applied is { } applied)
            {
                Safely(() =>
                {
                    applied();
                    return true;
                });
            }
        }

        HasChanges = false;
        Refresh();
        return true;
    }

    /// <summary>A refused edit: the ones before it stay applied; it and the ones after it still wait, its page is shown.</summary>
    private bool Stop(PropertyFieldViewModel field)
    {
        SelectedPage = Pages.FirstOrDefault(p => p.Fields.SelectMany(f => f.WithBeside).Contains(field)) ?? SelectedPage;
        HasChanges = _pending.Count > 0;
        return false;
    }

    /// <summary>Every field re-read from the document, except the ones whose edit still waits.</summary>
    private void Refresh()
    {
        var document = _store.Current;
        foreach (var field in Pages.SelectMany(p => p.Fields).Where(f => _pending.All(p => p.Field != f)))
        {
            Safely(() =>
            {
                field.Refresh(document);
                return true;
            });
        }

        Header = _contents.Select(c => Safely(() => c.Header?.Invoke(document))).FirstOrDefault(h => h is not null) ?? Strings.PropertiesDialogTitle;
        Detail = _contents.Select(c => Safely(() => c.Detail?.Invoke(document))).FirstOrDefault(h => h is not null);
        OnPropertyChanged(nameof(Header));
        OnPropertyChanged(nameof(Detail));
    }

    private T? Safely<T>(Func<T> run)
    {
        try
        {
            return run();
        }
#pragma warning disable CA1031 // contributed code: anything it throws is reported, the dialog keeps working
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = Strings.PropertiesContributionFailed.Replace("{0}", ex.Message, StringComparison.Ordinal);
            return default;
        }
    }
}
