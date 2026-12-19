// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Canvas.Avalonia;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>One frame as a card of the page of frames (CR-34 T3): its picture, name, paper, where it is held and what
/// the open project does with it. A card is rebuilt whenever anything it shows changes, so it holds no state of its own.</summary>
public sealed class PlotFrameCardViewModel : ObservableObject, IDisposable
{
    private const int ThumbnailWidth = 300;
    private const int PreviewWidth = 1000;

    private readonly ProjectDocument? _preview;
    private readonly string _language;
    private Bitmap? _thumbnail;
    private Bitmap? _largePreview;

    public PlotFrameCardViewModel(PlotFrameEntry entry, ProjectDocument? previewData, string language, string? sourceName, bool isNewProjectDefault = false)
    {
        IsNewProjectDefault = isNewProjectDefault;
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
        _preview = previewData;
        _language = language;
        SourceName = sourceName ?? string.Empty;
    }

    public PlotFrameEntry Entry { get; }

    public string Id => Entry.Id;

    public string Name => Entry.Frame.NameFor(_language);

    public string Description => Entry.Frame.Description;

    public string SourceName { get; }

    public string PaperLine => PlotFrameStrings.Format(
        PlotFrameStrings.PaperLine,
        Entry.Frame.Format.Paper,
        Entry.Frame.Format.Orientation == PaperOrientation.Landscape ? PlotFrameStrings.OrientationLandscape : PlotFrameStrings.OrientationPortrait,
        Entry.Frame.Format.WidthMm,
        Entry.Frame.Format.HeightMm);

    public string UsedText => Entry.PagesUsing > 0 ? PlotFrameStrings.Format(PlotFrameStrings.UsedPages, Entry.PagesUsing) : PlotFrameStrings.NotUsed;

    public bool IsDefault => Entry.IsDefault;

    /// <summary>TB-13: new projects start with this frame (the app's new project defaults).</summary>
    public bool IsNewProjectDefault { get; }

    public bool IsInProject => Entry.InProject;

    public bool IsInLibrary => Entry.InLibrary;

    /// <summary>A library's frame the project has not taken.</summary>
    public bool IsLibraryOnly => Entry.InLibrary && !Entry.InProject;

    public bool HasRevisionTable => Entry.HasRevisionTable;

    public bool IsOutdated => Entry.ProjectCopyDiffers;

    /// <summary>CR-36 g: the one place whose frame is shown: this project's copy, else the library's, else dcad's.</summary>
    public string Where => IsInProject ? PlotFrameStrings.WhereProject : IsInLibrary ? SourceName : PlotFrameStrings.WhereShipped;

    /// <summary>"Also in My library" for a project's copy; empty otherwise.</summary>
    public string AlsoIn => IsInProject && IsInLibrary ? PlotFrameStrings.Format(PlotFrameStrings.AlsoIn, SourceName) : string.Empty;

    /// <summary>The names of its title blocks.</summary>
    public string TitleBlocksLine => Entry.Frame.TitleBlocks.Count == 0
        ? PlotFrameStrings.DetailNoTitleBlocks
        : PlotFrameStrings.Format(PlotFrameStrings.DetailTitleBlocks, string.Join(", ", Entry.Frame.TitleBlocks.Select(p => string.IsNullOrWhiteSpace(p.Block.Description) ? p.Block.Id : p.Block.Description)));

    /// <summary>The frame drawn with the project's data (or a sample); made when the card is first shown.</summary>
    public Bitmap Thumbnail => _thumbnail ??= PlotFrameThumbnail.Render(Entry.Frame, _preview, ThumbnailWidth, _language);

    /// <summary>The same picture large enough to read; made when the frame is chosen.</summary>
    public Bitmap LargePreview => _largePreview ??= PlotFrameThumbnail.Render(Entry.Frame, _preview, PreviewWidth, _language);

    /// <summary>What a picture of a frame shows its blocks with: the open project when it has revisions to show, else a sample.</summary>
    public static ProjectDocument? PreviewData(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Store?.Current is { Revisions.Count: > 0 } document ? document : null;
    }

    public void Dispose()
    {
        _thumbnail?.Dispose();
        _thumbnail = null;
        _largePreview?.Dispose();
        _largePreview = null;
    }
}
