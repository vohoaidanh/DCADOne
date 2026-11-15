// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser.Details;

/// <summary>
/// The details pane (LB-06, D-67): a header for <see cref="LibraryBrowserState.Selected"/> and its tabs
/// (<see cref="DetailSections"/>). The tab shown stays the same kind of tab when another row is selected. D-68: the
/// simple fields of a writable part are edited in place; the save bar saves them through the manager, and edits left
/// unsaved when another row is selected are said, not lost silently.
/// </summary>
public sealed partial class EntryDetailsViewModel : ObservableObject
{
    private readonly LibraryBrowserState _state;
    private readonly Func<DetailContext> _context;
    private readonly Func<LibraryEntry, SymbolDef?> _preview;
    private readonly Func<LibraryEntry, Part, string?> _save;
    private readonly List<EditField> _fields = [];

    [ObservableProperty]
    private DetailSection? _selectedSection;

    [ObservableProperty]
    private string? _saveError;

    [ObservableProperty]
    private string? _notice;

    public EntryDetailsViewModel(LibraryBrowserState state, Func<DetailContext> context, Func<LibraryEntry, SymbolDef?> preview,
        Func<LibraryEntry, Part, string?>? save = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(preview);
        _state = state;
        _context = context;
        _preview = preview;
        _save = save ?? ((_, _) => null);
        _state.PropertyChanged += OnStateChanged;
        Show(_state.Selected);
    }

    public ObservableCollection<DetailSection> Sections { get; } = [];

    public LibraryEntry? Entry { get; private set; }

    public bool HasEntry => Entry is not null;

    public string Title => Entry?.Title ?? string.Empty;

    public string Subtitle => Entry is null ? string.Empty
        : string.Join(" · ", new[] { Entry.Maker, Entry.Category is { } c ? CategoryNames.Of(c) : string.Empty }.Where(t => t.Length > 0));

    public string SourceName => Entry is null ? string.Empty : _state.Index.SourceName(Entry.SourceId);

    public string Badge => Entry is null ? string.Empty : _state.Index.Source(Entry.SourceId)?.Badge ?? string.Empty;

    public bool HasBadge => Badge.Length > 0;

    public bool IsReadOnly => Entry is not null && (_state.Index.Source(Entry.SourceId)?.IsReadOnly ?? true);

    /// <summary>CR-17: the source pill and the status pill of the header.</summary>
    public SourceRole Role => Entry is null ? SourceRole.BuiltIn : _state.Index.Source(Entry.SourceId)?.Role ?? SourceRole.BuiltIn;

    public bool IsProjectSource => Role == SourceRole.Project;

    public bool IsUserSource => Role == SourceRole.User;

    public bool IsBaseSource => Role is SourceRole.Bundled or SourceRole.BuiltIn;

    public string SourceShort => SourceShorts.Of(Role);

    public bool IsComplete => Entry?.Status == EntryStatus.Complete;

    public bool IsPartial => Entry?.Status == EntryStatus.Partial;

    public bool IsDraft => Entry?.Status is EntryStatus.Draft or EntryStatus.Template;

    public string StatusText => Entry is null ? string.Empty : StatusTexts.Of(Entry.Status);

    public string RevisionText => Entry is null ? string.Empty : "rev. " + Entry.Revision.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public SymbolDef? Preview { get; private set; }

    /// <summary>Why the fields cannot be changed here, or which library hides this copy; null when nothing to say.</summary>
    public string? Banner { get; private set; }

    public bool HasBanner => Banner is not null;

    /// <summary>A part copy that cannot be written: the banner offers Duplicate to edit.</summary>
    public bool OffersDuplicate => Entry?.Part is not null && !CanEdit;

    public bool HasNotice => Notice is not null;

    /// <summary>D-68: the selected part is shown as a writable copy holds it.</summary>
    public bool CanEdit { get; private set; }

    public bool IsDirty => _fields.Any(f => f.IsDirty);

    public string ChangeText => Entry is null ? string.Empty
        : LibraryStrings.Format(LibraryStrings.ChangesTo, _fields.Count(f => f.IsDirty)) + " · " + (Entry.SourceId == LibraryIndex.ProjectId
            ? LibraryStrings.SavesToProject
            : LibraryStrings.Format(LibraryStrings.SavesTo, SourceName));

    /// <summary>Shows the selected entry again (where-used follows the drawing).</summary>
    public void Refresh() => Show(_state.Selected);

    partial void OnSaveErrorChanged(string? value) => OnPropertyChanged(nameof(HasSaveError));

    partial void OnNoticeChanged(string? value) => OnPropertyChanged(nameof(HasNotice));

    public bool HasSaveError => SaveError is not null;

    [RelayCommand]
    private void Save()
    {
        if (Entry is not { Part: { } part } entry || !IsDirty)
        {
            return;
        }

        var title = Title;
        var fields = _fields.ToList();
        var error = _save(entry, DetailSections.Apply(part, fields));
        if (error is not null)
        {
            SaveError = error;
            return;
        }

        foreach (var field in fields)
        {
            field.Accept();
        }

        SaveError = null;
        Notice = LibraryStrings.Format(LibraryStrings.Saved, title);
        OnEdited(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Discard()
    {
        foreach (var field in _fields)
        {
            field.Value = field.Original;
        }

        SaveError = null;
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryBrowserState.Selected))
        {
            Show(_state.Selected);
        }
    }

    private void Show(LibraryEntry? entry)
    {
        var sameItem = entry is not null && Entry is not null && entry.Key == Entry.Key;
        Notice = !sameItem && IsDirty && Entry is not null ? LibraryStrings.Format(LibraryStrings.Discarded, Entry.Title)
            : sameItem ? Notice
            : null;
        var keep = SelectedSection?.Id;
        foreach (var field in _fields)
        {
            field.Edited -= OnEdited;
        }

        _fields.Clear();
        Entry = entry;
        Sections.Clear();
        if (entry is not null)
        {
            foreach (var section in DetailSections.For(entry, _context()))
            {
                Sections.Add(section);
                if (section is IEditableSection editable)
                {
                    _fields.AddRange(editable.Fields.Where(f => f.IsEditable));
                }
            }
        }

        foreach (var field in _fields)
        {
            field.Edited += OnEdited;
        }

        CanEdit = entry is not null && DetailSections.CanEdit(entry, _state.Index);
        Preview = entry is null ? null : _preview(entry);
        Banner = entry is null ? null : BannerFor(entry);
        SaveError = null;
        SelectedSection = Sections.FirstOrDefault(s => s.Id == keep) ?? Sections.FirstOrDefault();
        OnPropertyChanged(string.Empty);
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        SaveError = null;
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(ChangeText));
    }

    private string? BannerFor(LibraryEntry entry)
    {
        if (entry.HiddenBy is { } by)
        {
            return LibraryStrings.Format(LibraryStrings.HiddenBy, _state.Index.SourceName(by));
        }

        return _state.Index.Source(entry.SourceId) switch
        {
            { Role: SourceRole.Bundled } => LibraryStrings.ReadOnlyBundled,
            { Role: SourceRole.BuiltIn } => LibraryStrings.ReadOnlyBuiltIn,
            { IsReadOnly: true } source => LibraryStrings.Format(LibraryStrings.ReadOnlySource, source.Name),
            _ => null,
        };
    }
}
