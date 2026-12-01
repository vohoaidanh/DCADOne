// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>One library title block as a card of the Title blocks tab: its picture, id, size, library and how many plot frames place it.</summary>
public sealed class TitleBlockCardViewModel(TitleBlock block, string sourceName, int placedBy, bool writable) : ObservableObject, IDisposable
{
    private const int ThumbnailWidth = 300;
    private Bitmap? _thumbnail;

    public TitleBlock Block { get; } = block ?? throw new ArgumentNullException(nameof(block));

    public string Id => Block.Id;

    public string Description => Block.Description;

    public string SourceId => Block.SourceLibrary ?? string.Empty;

    public string LibraryPill => $"{PlotFrameStrings.PillLibrary}: {sourceName}";

    public string SizeLine => PlotFrameStrings.Format(PlotFrameStrings.BlockSize, Block.WidthMm, Block.HeightMm);

    public string UsedText => placedBy > 0 ? PlotFrameStrings.Format(PlotFrameStrings.PlacedByFrames, placedBy) : PlotFrameStrings.NotPlaced;

    /// <summary>The block's library can be written to (it can be deleted there).</summary>
    public bool IsWritable { get; } = writable;

    /// <summary>The block on a page its own size, with a sample's data; made when the card is first shown.</summary>
    public Bitmap Thumbnail => _thumbnail ??= PlotFrameThumbnail.Render(TitleBlockPage.For(Block), null, ThumbnailWidth);

    public void Dispose()
    {
        _thumbnail?.Dispose();
        _thumbnail = null;
    }
}

/// <summary>
/// CR-35 step 7: the Title blocks tab of the page of plot frames - every title block of the libraries as a card, a search, and the
/// actions: create (an id, then the editor), design, duplicate into a writable library, delete from it (asked first; the plot frames
/// keep their copies). Thin: the editor and the library service do the work.
/// </summary>
public sealed partial class TitleBlocksViewModel : ObservableObject, IDisposable
{
    private readonly IUiHost _host;
    private bool _isShown;
    private bool _stale = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(CanDelete))]
    private TitleBlockCardViewModel? _selected;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    private string _newId = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _messageIsError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingDelete), nameof(DeleteQuestion))]
    private TitleBlockCardViewModel? _pendingDelete;

    public TitleBlocksViewModel(IUiHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _host.Library.Changed += OnLibraryChanged;
    }

    public ObservableCollection<TitleBlockCardViewModel> Cards { get; } = [];

    public bool HasSelection => Selected is not null;

    public bool CanDelete => Selected is { IsWritable: true };

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public bool HasPendingDelete => PendingDelete is not null;

    public bool IsEmpty => Cards.Count == 0;

    public string DeleteQuestion => PendingDelete is { } card ? PlotFrameStrings.Format(PlotFrameStrings.DeleteTitleBlockQuestion, card.Id, SourceName(card.SourceId)) : string.Empty;

    /// <summary>The tab is on screen: the cards are read when it is, and when the libraries change while it is.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (SetProperty(ref _isShown, value) && value && _stale)
            {
                Refresh();
            }
        }
    }

    /// <summary>Reads the blocks again and rebuilds the cards, keeping the selection.</summary>
    public void Refresh()
    {
        if (!_isShown)
        {
            _stale = true;
            return;
        }

        _stale = false;
        var keep = (Selected?.Id, Selected?.SourceId);
        var frames = _host.Library.PlotFrames.Concat(_host.Store?.Current.PlotFrames.Values ?? []).ToList();
        var writable = PlotFrameCatalog.WritableSources(_host.Library.Sources).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var old in Cards)
        {
            old.Dispose();
        }

        Cards.Clear();
        foreach (var block in _host.Library.TitleBlocks.Where(Matches))
        {
            var placedBy = frames.Count(f => f.TitleBlocks.Any(p => p.Block.Id == block.Id));
            Cards.Add(new TitleBlockCardViewModel(block, SourceName(block.SourceLibrary), placedBy, block.SourceLibrary is { } source && writable.Contains(source)));
        }

        Selected = Cards.FirstOrDefault(c => (c.Id, c.SourceId) == keep);
        PendingDelete = null;
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Dispose()
    {
        _host.Library.Changed -= OnLibraryChanged;
        foreach (var card in Cards)
        {
            card.Dispose();
        }

        Cards.Clear();
    }

    partial void OnSearchChanged(string value) => Refresh();

    /// <summary>A new block by the id typed: the editor opens on it in the first writable library.</summary>
    [RelayCommand]
    private void Create()
    {
        Message = null;
        TitleBlockEditorOpening.New(_host, NewId);
        NewId = string.Empty;
    }

    [RelayCommand]
    private void Design()
    {
        if (Selected is { } card)
        {
            _host.OpenView(TitleBlockEditorDocumentKind.KindId, TitleBlockEditorOpening.Key(card.SourceId, card.Id));
        }
    }

    /// <summary>A copy of the selected block, <c>&lt;id&gt;-copy</c>, saved in the first writable library and opened.</summary>
    [RelayCommand]
    private void Duplicate()
    {
        if (Selected is not { } card)
        {
            return;
        }

        var writable = PlotFrameCatalog.WritableSources(_host.Library.Sources);
        if (writable.Count == 0)
        {
            Say(PlotFrameStrings.NoWritableLibrary, error: true);
            return;
        }

        var target = writable[0];

        var id = FreeId(card.Id + "-copy");
        var saved = _host.Library.SaveTitleBlock(target.Id, card.Block with { Id = id, SourceLibrary = null });
        if (!saved.Succeeded)
        {
            Say(saved.Error ?? PlotFrameStrings.NoWritableLibrary, error: true);
            return;
        }

        Say(PlotFrameStrings.Format(PlotFrameStrings.DuplicatedTitleBlock, id, target.Name), error: false);
        _host.OpenView(TitleBlockEditorDocumentKind.KindId, TitleBlockEditorOpening.Key(target.Id, id));
    }

    [RelayCommand]
    private void Delete()
    {
        if (CanDelete)
        {
            PendingDelete = Selected;
        }
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (PendingDelete is not { } card)
        {
            return;
        }

        PendingDelete = null;
        var deleted = _host.Library.DeleteTitleBlock(card.SourceId, card.Id);
        if (!deleted.Succeeded)
        {
            Say(deleted.Error ?? string.Empty, error: true);
            return;
        }

        Say(PlotFrameStrings.Format(PlotFrameStrings.DeletedTitleBlock, card.Id, SourceName(card.SourceId)), error: false);
        Refresh();
    }

    [RelayCommand]
    private void CancelDelete() => PendingDelete = null;

    private bool Matches(TitleBlock block) =>
        Search.Trim() is not { Length: > 0 } term
        || block.Id.Contains(term, StringComparison.OrdinalIgnoreCase)
        || block.Description.Contains(term, StringComparison.OrdinalIgnoreCase);

    private string FreeId(string wanted)
    {
        var id = wanted;
        for (var n = 2; _host.Library.SourcesHavingTitleBlock(id).Count > 0; n++)
        {
            id = wanted + "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return id;
    }

    private string SourceName(string? sourceId) => _host.Library.Sources.FirstOrDefault(s => s.Id == sourceId)?.Name ?? sourceId ?? string.Empty;

    private void Say(string message, bool error)
    {
        Message = message;
        MessageIsError = error;
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => Refresh();
}
