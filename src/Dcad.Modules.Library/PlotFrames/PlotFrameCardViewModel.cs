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

    private readonly ProjectDocument? _preview;
    private readonly string _language;
    private Bitmap? _thumbnail;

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

    public bool IsBuiltInOnly => Entry.IsShipped && !Entry.InLibrary;

    public bool HasRevisionTable => Entry.HasRevisionTable;

    public bool IsOutdated => Entry.ProjectCopyDiffers;

    public string LibraryPill => SourceName.Length == 0 ? PlotFrameStrings.PillLibrary : $"{PlotFrameStrings.PillLibrary}: {SourceName}";

    /// <summary>The frame drawn with the project's data (or a sample); made when the card is first shown.</summary>
    public Bitmap Thumbnail => _thumbnail ??= PlotFrameThumbnail.Render(Entry.Frame, _preview, ThumbnailWidth, _language);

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
    }
}
