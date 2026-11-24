// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Canvas.Avalonia;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Templates;

/// <summary>One template as a card of the page of templates (CR-34 T3): its picture, name, paper, where it is held and what
/// the open project does with it. A card is rebuilt whenever anything it shows changes, so it holds no state of its own.</summary>
public sealed class TemplateCardViewModel : ObservableObject, IDisposable
{
    private const int ThumbnailWidth = 300;

    private readonly ProjectDocument? _preview;
    private readonly string _language;
    private Bitmap? _thumbnail;

    public TemplateCardViewModel(TemplateEntry entry, ProjectDocument? previewData, string language, string? sourceName)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
        _preview = previewData;
        _language = language;
        SourceName = sourceName ?? string.Empty;
    }

    public TemplateEntry Entry { get; }

    public string Id => Entry.Id;

    public string Name => Entry.Template.NameFor(_language);

    public string Description => Entry.Template.Description;

    public string SourceName { get; }

    public string PaperLine => TemplateStrings.Format(
        TemplateStrings.PaperLine,
        Entry.Template.Paper,
        Entry.Template.Orientation == PaperOrientation.Landscape ? TemplateStrings.OrientationLandscape : TemplateStrings.OrientationPortrait,
        Entry.Template.WidthMm,
        Entry.Template.HeightMm);

    public string UsedText => Entry.PagesUsing > 0 ? TemplateStrings.Format(TemplateStrings.UsedPages, Entry.PagesUsing) : TemplateStrings.NotUsed;

    public bool IsDefault => Entry.IsDefault;

    public bool IsInProject => Entry.InProject;

    public bool IsInLibrary => Entry.InLibrary;

    public bool IsBuiltInOnly => Entry.IsShipped && !Entry.InLibrary;

    public bool HasRevisionTable => Entry.HasRevisionTable;

    public bool IsOutdated => Entry.ProjectCopyDiffers;

    public string LibraryPill => SourceName.Length == 0 ? TemplateStrings.PillLibrary : $"{TemplateStrings.PillLibrary}: {SourceName}";

    /// <summary>The template drawn with the project's data (or a sample); made when the card is first shown.</summary>
    public Bitmap Thumbnail => _thumbnail ??= TemplateThumbnail.Render(Entry.Template, _preview, ThumbnailWidth, _language);

    /// <summary>What a picture of a template shows its blocks with: the open project when it has revisions to show, else a sample.</summary>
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
