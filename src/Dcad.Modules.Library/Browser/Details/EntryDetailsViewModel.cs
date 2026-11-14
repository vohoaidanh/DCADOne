// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser.Details;

/// <summary>
/// The details pane (LB-06, D-67): a header for <see cref="LibraryBrowserState.Selected"/> and its tabs
/// (<see cref="DetailSections"/>). The tab shown stays the same kind of tab when another row is selected.
/// </summary>
public sealed partial class EntryDetailsViewModel : ObservableObject
{
    private readonly LibraryBrowserState _state;
    private readonly Func<DetailContext> _context;
    private readonly Func<LibraryEntry, SymbolDef?> _preview;

    [ObservableProperty]
    private DetailSection? _selectedSection;

    public EntryDetailsViewModel(LibraryBrowserState state, Func<DetailContext> context, Func<LibraryEntry, SymbolDef?> preview)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(preview);
        _state = state;
        _context = context;
        _preview = preview;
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

    public string RevisionText => Entry is null ? string.Empty : "rev. " + Entry.Revision.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public SymbolDef? Preview { get; private set; }

    /// <summary>Why the fields cannot be changed here, or which library hides this copy; null when nothing to say.</summary>
    public string? Banner { get; private set; }

    public bool HasBanner => Banner is not null;

    /// <summary>Shows the selected entry again (where-used follows the drawing).</summary>
    public void Refresh() => Show(_state.Selected);

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryBrowserState.Selected))
        {
            Show(_state.Selected);
        }
    }

    private void Show(LibraryEntry? entry)
    {
        var keep = SelectedSection?.Id;
        Entry = entry;
        Sections.Clear();
        if (entry is not null)
        {
            foreach (var section in DetailSections.For(entry, _context()))
            {
                Sections.Add(section);
            }
        }

        Preview = entry is null ? null : _preview(entry);
        Banner = entry is null ? null : BannerFor(entry);
        SelectedSection = Sections.FirstOrDefault(s => s.Id == keep) ?? Sections.FirstOrDefault();
        OnPropertyChanged(string.Empty);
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
