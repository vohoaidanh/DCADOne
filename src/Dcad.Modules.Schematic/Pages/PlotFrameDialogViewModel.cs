// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Which pages the chosen frame goes to.</summary>
public enum PlotFrameScope
{
    ThisPage,
    PageRange,
    AllPages,
}

/// <summary>One frame of the list: what it is called, where it is held, its paper, and a small picture made when first shown.</summary>
public sealed class PlotFrameOption
{
    private readonly Func<object?> _picture;
    private object? _thumbnail;
    private bool _made;

    internal PlotFrameOption(PlotFrameEntry entry, string name, string where, bool isCurrent, Func<object?> picture)
    {
        Entry = entry;
        Name = name;
        Where = where;
        IsCurrent = isCurrent;
        _picture = picture;
        var f = entry.Frame.Format;
        PaperLine = SchematicStrings.Format(SchematicStrings.PlotFramePaperLine, f.Paper, Mm(f.WidthMm), Mm(f.HeightMm), f.Grid.Columns, f.Grid.Rows);
        UsedBy = entry.PagesUsing > 0 ? SchematicStrings.Format(SchematicStrings.PlotFrameUsedBy, entry.PagesUsing) : string.Empty;
    }

    public PlotFrameEntry Entry { get; }

    public string Id => Entry.Id;

    public string Name { get; }

    /// <summary>This project / Library: name / Shipped with dcad.</summary>
    public string Where { get; }

    public string PaperLine { get; }

    /// <summary>"Used by 3 page(s)", empty when no page of the project uses it.</summary>
    public string UsedBy { get; }

    /// <summary>The active page uses it.</summary>
    public bool IsCurrent { get; }

    /// <summary>The project holds a copy that is not the library's.</summary>
    public bool IsNewerInLibrary => Entry.ProjectCopyDiffers;

    public object? Thumbnail
    {
        get
        {
            if (!_made)
            {
                _made = true;
                _thumbnail = _picture();
            }

            return _thumbnail;
        }
    }

    private static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}

/// <summary>
/// CR-36 a: the *Plot frame* dialog - every frame the project can take (its own, the libraries', the shipped ones) with a picture,
/// a large preview filled with this project's and the active page's values, the pages it goes to, and *Also for new pages*. TB-12
/// is asked here, before anything changes; the change is one step (<see cref="PlotFrameChange"/>).
/// </summary>
public sealed partial class PlotFrameDialogViewModel : ObservableObject
{
    private const int ThumbnailWidth = 220;
    private const int PreviewWidth = 640;

    private readonly DocumentStore _store;
    private readonly IReadOnlyList<PlotFrame> _library;
    private readonly IReadOnlyList<TitleBlock> _titleBlocks;
    private IReadOnlyList<PlotFrameEntry> _entries = [];
    private readonly IReadOnlyDictionary<string, string> _sourceNames;
    private readonly SheetId? _page;
    private readonly string _language;
    private readonly Func<PlotFrame, Sheet?, int, object?> _render;
    private PlotFrameChange? _pending;
    private object? _preview;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview), nameof(HasSelection))]
    private PlotFrameOption? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsThisPage), nameof(IsPageRange), nameof(IsAllPages))]
    private PlotFrameScope _scope;

    [ObservableProperty]
    private string _rangeText = string.Empty;

    [ObservableProperty]
    private bool _alsoForNewPages;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    private string _warning = string.Empty;

    [ObservableProperty]
    private bool _canMoveInside;

    [ObservableProperty]
    private string? _error;

    /// <param name="store">The open project.</param>
    /// <param name="library">The libraries' frames (<c>ILibraryService.PlotFrames</c>).</param>
    /// <param name="sourceNames">Library source id → the name shown.</param>
    /// <param name="page">The active page, or null when no page is open.</param>
    /// <param name="language">The language of the frames' names; the UI language when null.</param>
    /// <param name="chosen">The frame chosen at the start; the active page's when null.</param>
    /// <param name="render">Draws a frame (with a page's values, or null for a sample page) at a width; a bitmap by default.</param>
    /// <param name="titleBlocks">The libraries' title blocks: a frame only the project has is out of date when one of its blocks is.</param>
    public PlotFrameDialogViewModel(
        DocumentStore store,
        IEnumerable<PlotFrame> library,
        IReadOnlyDictionary<string, string> sourceNames,
        SheetId? page,
        string? language = null,
        string? chosen = null,
        Func<PlotFrame, Sheet?, int, object?>? render = null,
        IReadOnlyList<TitleBlock>? titleBlocks = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(sourceNames);
        _store = store;
        _sourceNames = sourceNames;
        _page = page is { } p && store.Current.Sheets.ContainsKey(p) ? p : null;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _render = render ?? ((frame, sheet, width) => PlotFrameThumbnail.Render(frame, store.Current, width, _language, sheet));
        _library = [.. library];
        _titleBlocks = titleBlocks ?? [];
        _scope = _page is null ? PlotFrameScope.AllPages : PlotFrameScope.ThisPage;
        Read();
        var start = chosen ?? (_page is { } at ? store.Current.Sheets[at].PlotFrameId : store.Current.Settings.DefaultPlotFrameId);
        Selected = Options.FirstOrDefault(o => o.Id == start) ?? Options.FirstOrDefault();
    }

    /// <summary>Raised when the change is made; the window closes.</summary>
    public event EventHandler? Applied;

    /// <summary>The frames that pass the search, the project's default first.</summary>
    public ObservableCollection<PlotFrameOption> Options { get; } = [];

    public bool HasSelection => Selected is not null;

    /// <summary>The chosen frame drawn large, with the active page's values (or a sample page's).</summary>
    public object? Preview => Selected is null ? null : _preview ??= _render(Selected.Entry.Frame, ActiveSheet, PreviewWidth);

    public bool HasActivePage => _page is not null;

    public string ThisPageLabel => SchematicStrings.Format(SchematicStrings.PlotFrameThisPage, _page is { } p ? _store.Current.Sheets[p].Number : string.Empty);

    public string AllPagesLabel => SchematicStrings.Format(SchematicStrings.PlotFrameAllPages, _store.Current.Sheets.Count);

    public bool IsThisPage
    {
        get => Scope == PlotFrameScope.ThisPage;
        set
        {
            if (value)
            {
                Scope = PlotFrameScope.ThisPage;
            }
        }
    }

    public bool IsPageRange
    {
        get => Scope == PlotFrameScope.PageRange;
        set
        {
            if (value)
            {
                Scope = PlotFrameScope.PageRange;
            }
        }
    }

    public bool IsAllPages
    {
        get => Scope == PlotFrameScope.AllPages;
        set
        {
            if (value)
            {
                Scope = PlotFrameScope.AllPages;
            }
        }
    }

    /// <summary>CR-36 f: frames of the project are not as the libraries have them; said above the list, with one button.</summary>
    public bool HasUpdates => Updates.Count > 0;

    public string UpdatesText => SchematicStrings.Format(SchematicStrings.PlotFrameUpdates, Updates.Count);

    private List<PlotFrame> Updates => [.. _entries.Select(e => e.Newer).OfType<PlotFrame>()];

    public bool HasWarning => Warning.Length > 0;

    private Sheet? ActiveSheet => _page is { } p ? _store.Current.Sheets[p] : null;

    partial void OnSearchChanged(string value)
    {
        var keep = Selected;
        Refill();
        Selected = keep is not null && Options.Contains(keep) ? keep : Options.FirstOrDefault();
    }

    partial void OnSelectedChanged(PlotFrameOption? value)
    {
        _preview = null;
        OnPropertyChanged(nameof(Preview));
        Reset();
    }

    partial void OnScopeChanged(PlotFrameScope value) => Reset();

    partial void OnRangeTextChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            Scope = PlotFrameScope.PageRange;
        }

        Reset();
    }

    partial void OnAlsoForNewPagesChanged(bool value) => Reset();

    /// <summary>Measures the change; asks first when something would be left outside, else makes it.</summary>
    [RelayCommand]
    private void Apply()
    {
        Reset();
        if (Selected is not { } option)
        {
            Error = SchematicStrings.PlotFrameChooseOne;
            return;
        }

        if (Pages() is not { } pages)
        {
            return;
        }

        var change = PlotFrameChange.Plan(_store, option.Entry.Frame, pages);
        if (!change.ChangesAnything(_store.Current, AlsoForNewPages))
        {
            Error = SchematicStrings.PlotFrameNothingToChange;
            return;
        }

        if (change.Outside > 0)
        {
            _pending = change;
            CanMoveInside = change.CanMoveInside;
            var text = SchematicStrings.Format(SchematicStrings.PlotFrameOutside, change.Outside, change.PagesOutside, option.Name);
            Warning = change.PagesThatStayOutside > 0
                ? text + " " + SchematicStrings.Format(SchematicStrings.PlotFrameStayOutside, change.PagesThatStayOutside)
                : text;
            return;
        }

        Commit(change, moveInside: false);
    }

    /// <summary>CR-36 f: every frame of the project as its library has it, one undo step; the dialog goes on with the new ones.</summary>
    [RelayCommand]
    private void UpdateAll()
    {
        var updates = Updates;
        if (PlotFrameCatalog.Update(_store, updates, SchematicStrings.Format(SchematicStrings.UndoPlotFrameUpdates, updates.Count)) is { } failed)
        {
            Error = failed;
            return;
        }

        var keep = Selected?.Id;
        Read();
        Selected = Options.FirstOrDefault(o => o.Id == keep) ?? Options.FirstOrDefault();
    }

    /// <summary>TB-12: changes the frame and moves each page's content inside where it fits - one step.</summary>
    [RelayCommand]
    private void MoveInside()
    {
        if (_pending is { } change)
        {
            Commit(change, moveInside: true);
        }
    }

    /// <summary>TB-12: changes the frame and leaves the content where it is.</summary>
    [RelayCommand]
    private void Keep()
    {
        if (_pending is { } change)
        {
            Commit(change, moveInside: false);
        }
    }

    private void Commit(PlotFrameChange change, bool moveInside)
    {
        var name = Selected?.Name ?? change.Frame.Id;
        if (change.Apply(_store, SchematicStrings.Format(SchematicStrings.UndoPlotFrame, name), moveInside, AlsoForNewPages) is { } failed)
        {
            Error = failed;
            return;
        }

        _pending = null;
        Applied?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The pages the scope names; null (with the error shown) when it names none.</summary>
    private IReadOnlyList<SheetId>? Pages()
    {
        IReadOnlyList<SheetId> pages;
        switch (Scope)
        {
            case PlotFrameScope.ThisPage:
                pages = _page is { } p ? [p] : [];
                break;
            case PlotFrameScope.PageRange:
                var range = PageRanges.Parse(RangeText, _store.Current);
                if (!range.IsValid)
                {
                    Error = SchematicStrings.Format(SchematicStrings.PlotFrameBadRange, range.BadPart ?? range.MissingPage?.ToString(CultureInfo.InvariantCulture));
                    return null;
                }

                pages = range.Sheets;
                break;
            default:
                pages = PageRanges.All(_store.Current);
                break;
        }

        if (pages.Count == 0 && !AlsoForNewPages)
        {
            Error = SchematicStrings.PlotFrameNoPages;
            return null;
        }

        return pages;
    }

    private void Reset()
    {
        _pending = null;
        Warning = string.Empty;
        CanMoveInside = false;
        Error = null;
    }

    private void Read()
    {
        _entries = PlotFrameCatalog.Build(_store.Current, _library, _language, _titleBlocks);
        Refill();
        OnPropertyChanged(nameof(HasUpdates));
        OnPropertyChanged(nameof(UpdatesText));
    }

    private void Refill()
    {
        Options.Clear();
        var current = ActiveSheet?.PlotFrameId;
        foreach (var entry in PlotFrameCatalog.Search(_entries, Search, _language))
        {
            var frame = entry.Frame;
            Options.Add(new PlotFrameOption(entry, frame.NameFor(_language), WhereOf(entry), entry.Id == current, () => _render(frame, null, ThumbnailWidth)));
        }
    }

    private string WhereOf(PlotFrameEntry entry) =>
        entry.InProject ? SchematicStrings.PlotFrameWhereProject
        : entry.InLibrary ? SchematicStrings.Format(SchematicStrings.PlotFrameWhereLibrary, entry.SourceId is { } id && _sourceNames.TryGetValue(id, out var name) ? name : entry.SourceId)
        : SchematicStrings.PlotFrameWhereShipped;
}
