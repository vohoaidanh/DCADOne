// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Modules.Library.TitleBlocks;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Creation;

/// <summary>The three steps of a new plot frame.</summary>
public enum NewFrameStep
{
    Start,
    TitleBlock,
    Name,
}

/// <summary>What the title block step chose.</summary>
public enum TitleBlockChoiceKind
{
    /// <summary>The blocks of the frame it starts from, as they are.</summary>
    Keep,

    /// <summary>No title block.</summary>
    None,

    /// <summary>A copy of a library title block.</summary>
    Library,

    /// <summary>A new title block in the same library (a copy of the standard one to start from), opened in its editor next.</summary>
    DesignNew,
}

/// <summary>A card of the first step: a blank paper, or a frame to start from.</summary>
public sealed class FrameStartOption(string name, string detail, PlotFrame frame, bool isBlank, Func<object?> picture)
{
    private object? _thumbnail;
    private bool _made;

    public string Name { get; } = name;

    public string Detail { get; } = detail;

    /// <summary>The frame the new one starts as.</summary>
    public PlotFrame Frame { get; } = frame;

    public bool IsBlank { get; } = isBlank;

    public object? Thumbnail
    {
        get
        {
            if (!_made)
            {
                _made = true;
                _thumbnail = picture();
            }

            return _thumbnail;
        }
    }
}

/// <summary>A card of the second step.</summary>
public sealed class TitleBlockOption(TitleBlockChoiceKind kind, string name, string detail, TitleBlock? block, Func<object?> picture)
{
    private object? _thumbnail;
    private bool _made;

    public TitleBlockChoiceKind Kind { get; } = kind;

    public string Name { get; } = name;

    public string Detail { get; } = detail;

    /// <summary>The library block (<see cref="TitleBlockChoiceKind.Library"/>), else null.</summary>
    public TitleBlock? Block { get; } = block;

    public object? Thumbnail
    {
        get
        {
            if (!_made)
            {
                _made = true;
                _thumbnail = picture();
            }

            return _thumbnail;
        }
    }
}

/// <summary>A corner of the drawing area a title block sits against.</summary>
public sealed record CornerOption(PlacementCorner Corner, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// CR-36 b: a new plot frame in three steps with pictures - what it starts from (a blank paper or a frame), its title block (and the
/// corner), its name and where it is kept - then the editor opens on it. The id is made from the place's namespace and the name until
/// it is changed by hand. Nothing is saved before *Create*.
/// </summary>
public sealed partial class NewPlotFrameViewModel : ObservableObject
{
    private const int CardWidth = 200;
    private const int PreviewWidth = 520;

    private static readonly (string Paper, PaperOrientation Orientation)[] Blanks =
    [
        ("A4", PaperOrientation.Landscape), ("A4", PaperOrientation.Portrait), ("A3", PaperOrientation.Landscape),
        ("A2", PaperOrientation.Landscape), ("A1", PaperOrientation.Landscape),
    ];

    private readonly IUiHost _host;
    private readonly string _language;
    private readonly Func<PlotFrame, int, object?> _render;
    private object? _preview;
    private bool _idTouched;
    private string _suggested = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartStep), nameof(IsTitleBlockStep), nameof(IsNameStep), nameof(CanGoBack), nameof(IsLastStep), nameof(StepTitle))]
    private NewFrameStep _step;

    [ObservableProperty]
    private FrameStartOption? _selectedStart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCorner))]
    private TitleBlockOption? _selectedTitleBlock;

    [ObservableProperty]
    private CornerOption _corner;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private PlotFrameTarget? _target;

    [ObservableProperty]
    private string _id = string.Empty;

    [ObservableProperty]
    private bool _isIdEditable;

    [ObservableProperty]
    private string? _error;

    /// <param name="host">The app.</param>
    /// <param name="startFrom">A frame chosen as the start (Duplicate); the second step then keeps its title blocks.</param>
    /// <param name="language">The language the name is kept in; the UI language when null.</param>
    /// <param name="render">Draws a frame at a width; a bitmap by default.</param>
    public NewPlotFrameViewModel(IUiHost host, PlotFrame? startFrom = null, string? language = null, Func<PlotFrame, int, object?>? render = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _render = render ?? ((frame, width) => PlotFrameThumbnail.Render(frame, PlotFrameCardViewModel.PreviewData(host), width, _language));
        Corners =
        [
            new CornerOption(PlacementCorner.BottomRight, PlotFrameStrings.CornerBottomRight),
            new CornerOption(PlacementCorner.BottomLeft, PlotFrameStrings.CornerBottomLeft),
            new CornerOption(PlacementCorner.TopRight, PlotFrameStrings.CornerTopRight),
            new CornerOption(PlacementCorner.TopLeft, PlotFrameStrings.CornerTopLeft),
        ];
        _corner = Corners[0];
        Targets = PlotFrameOperations.Targets(host);
        _target = Targets.Count > 0 ? Targets[0] : null; // a library first (CR-36: the company's library by default)
        if (Targets.Count == 0)
        {
            _error = PlotFrameStrings.NoWritableLibrary;
        }

        foreach (var (paper, orientation) in Blanks)
        {
            var blank = BlankFrame(paper, orientation);
            Starts.Add(new FrameStartOption(
                PlotFrameStrings.Format(PlotFrameStrings.NewBlankPaper, paper, Orientation(orientation)),
                PlotFrameStrings.Format(PlotFrameStrings.NewPaperSize, Mm(blank.Format.WidthMm), Mm(blank.Format.HeightMm)),
                blank,
                isBlank: true,
                () => _render(blank, CardWidth)));
        }

        foreach (var entry in PlotFrameCatalog.Build(host.Store?.Current, host.Library.PlotFrames, _language))
        {
            var frame = entry.Frame with { SourceLibrary = null };
            Starts.Add(new FrameStartOption(frame.NameFor(_language), entry.Id, frame, isBlank: false, () => _render(frame, CardWidth)));
        }

        _selectedStart = startFrom is null
            ? Starts.First(s => s.IsBlank && s.Frame.Format.Paper == "A3")
            : Starts.FirstOrDefault(s => !s.IsBlank && s.Frame.Id == startFrom.Id) ?? AddStart(startFrom);
        if (startFrom is not null)
        {
            Name = startFrom.NameFor(_language) + PlotFrameStrings.NewCopySuffix;
        }

        RefillTitleBlocks();
    }

    /// <summary>The dialog closes (created, or cancelled).</summary>
    public event EventHandler? Closed;

    public ObservableCollection<FrameStartOption> Starts { get; } = [];

    public ObservableCollection<TitleBlockOption> TitleBlocks { get; } = [];

    public IReadOnlyList<CornerOption> Corners { get; }

    public IReadOnlyList<PlotFrameTarget> Targets { get; }

    public bool CanChooseTarget => Targets.Count > 1;

    public bool IsStartStep => Step == NewFrameStep.Start;

    public bool IsTitleBlockStep => Step == NewFrameStep.TitleBlock;

    public bool IsNameStep => Step == NewFrameStep.Name;

    public bool CanGoBack => Step != NewFrameStep.Start;

    public bool IsLastStep => Step == NewFrameStep.Name;

    public string StepTitle => PlotFrameStrings.Format(PlotFrameStrings.NewStepOf, (int)Step + 1, 3, Step switch
    {
        NewFrameStep.Start => PlotFrameStrings.NewStepStart,
        NewFrameStep.TitleBlock => PlotFrameStrings.NewStepTitleBlock,
        _ => PlotFrameStrings.NewStepName,
    });

    /// <summary>A corner is asked only for a block put in by this dialog.</summary>
    public bool ShowsCorner => SelectedTitleBlock?.Kind is TitleBlockChoiceKind.Library or TitleBlockChoiceKind.DesignNew;

    /// <summary>The frame as it would be made, drawn.</summary>
    public object? Preview => _preview ??= _render(Build(), PreviewWidth);

    /// <summary>Opens the dialog.</summary>
    public static Task ShowAsync(IUiHost host, PlotFrame? startFrom = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ShowDialogAsync(new NewPlotFrameDialog { DataContext = new NewPlotFrameViewModel(host, startFrom) });
    }

    /// <summary>The id suggested for a frame named <paramref name="name"/> kept at <paramref name="target"/>: the library's namespace and the
    /// name as a slug (<c>acme/a3-landscape</c>), <c>mine/…</c> for the project.</summary>
    public static string SuggestId(string name, PlotFrameTarget? target, string fallback)
    {
        var slug = Slug(name);
        if (slug.Length == 0)
        {
            return fallback;
        }

        var space = target?.SourceId is { } source ? Slug(source.Split('.')[0]) : "mine";
        return $"{(space.Length == 0 ? "mine" : space)}/{slug}";
    }

    /// <summary>The frame the three steps describe (the id and name as they are now).</summary>
    public PlotFrame Build()
    {
        var start = SelectedStart?.Frame ?? Starts[0].Frame;
        var names = string.IsNullOrWhiteSpace(Name) ? ValueDictionary<string, string>.Empty : ValueDictionary.Create([new KeyValuePair<string, string>(NameLanguage, Name.Trim())]);
        IReadOnlyList<TitleBlockPlacement> blocks = SelectedTitleBlock?.Kind switch
        {
            TitleBlockChoiceKind.Keep or null => start.TitleBlocks,
            TitleBlockChoiceKind.None => [],
            TitleBlockChoiceKind.Library => [new TitleBlockPlacement { Block = SelectedTitleBlock.Block! with { SourceLibrary = null }, Corner = Corner.Corner }],
            _ => [new TitleBlockPlacement { Block = NewBlock(), Corner = Corner.Corner }],
        };
        return start with
        {
            Id = Id.Trim(),
            Names = names,
            Description = string.Empty,
            TitleBlocks = [.. blocks],
            SourceLibrary = null,
        };
    }

    private string NameLanguage => _language is "vi" ? "vi" : "en";

    [RelayCommand]
    private void Back()
    {
        Error = null;
        if (Step != NewFrameStep.Start)
        {
            Step--;
        }
    }

    [RelayCommand]
    private void Next()
    {
        Error = null;
        if (Step == NewFrameStep.Start && SelectedStart is null)
        {
            Error = PlotFrameStrings.NewChooseStart;
            return;
        }

        if (Step != NewFrameStep.Name)
        {
            Step++;
        }
    }

    [RelayCommand]
    private void ChangeId() => IsIdEditable = true;

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>Saves the frame (and a new title block) and opens the editor on it.</summary>
    [RelayCommand]
    private void Create()
    {
        Error = null;
        if (Target is not { } target)
        {
            Error = PlotFrameStrings.NoWritableLibrary;
            return;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            Error = PlotFrameStrings.NewNeedName;
            Step = NewFrameStep.Name;
            return;
        }

        var frame = Build();
        if (!FrameValidator.IsLibraryId(frame.Id))
        {
            Error = PlotFrameStrings.Format(PlotFrameStrings.NewBadId, frame.Id);
            IsIdEditable = true;
            return;
        }

        if (Taken(frame.Id, target) is { } taken)
        {
            Error = taken;
            IsIdEditable = true;
            return;
        }

        if (SelectedTitleBlock?.Kind == TitleBlockChoiceKind.DesignNew)
        {
            var block = frame.TitleBlocks[0].Block;
            var saved = _host.Library.SaveTitleBlock(target.SourceId!, block);
            if (!saved.Succeeded)
            {
                Error = saved.Error;
                return;
            }
        }

        if (PlotFrameOperations.Save(_host, frame, target) is { } failed)
        {
            Error = failed;
            return;
        }

        _host.Report(target.IsProject ? PlotFrameStrings.Format(PlotFrameStrings.SavedProject, frame.Id) : PlotFrameStrings.Format(PlotFrameStrings.Saved, frame.Id, target.Label), MessageSeverity.Success);
        PlotFrameEditorOpening.Open(_host, target, frame.Id);
        if (SelectedTitleBlock?.Kind == TitleBlockChoiceKind.DesignNew)
        {
            _host.OpenView(TitleBlockEditorDocumentKind.KindId, TitleBlockEditorOpening.Key(target.SourceId!, frame.TitleBlocks[0].Block.Id));
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnStepChanged(NewFrameStep value) => Redraw();

    partial void OnSelectedStartChanged(FrameStartOption? value)
    {
        RefillTitleBlocks();
        Redraw();
    }

    partial void OnSelectedTitleBlockChanged(TitleBlockOption? value) => Redraw();

    partial void OnCornerChanged(CornerOption value) => Redraw();

    partial void OnNameChanged(string value)
    {
        Suggest();
        Redraw();
    }

    partial void OnTargetChanged(PlotFrameTarget? value)
    {
        Suggest();
        RefillTitleBlocks();
    }

    partial void OnIdChanged(string value)
    {
        if (value != _suggested)
        {
            _idTouched = true;
        }
    }

    private static PlotFrame BlankFrame(string paper, PaperOrientation orientation)
    {
        var draft = PlotFrameDraft.Blank();
        draft.UsePaper(paper, orientation);
        draft.Id = "new/frame";
        return draft.ToPlotFrame() with { TitleBlocks = [] };
    }

    private static string Slug(string text)
    {
        var slug = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            slug.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' ? c : '-');
        }

        return string.Join("-", slug.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Orientation(PaperOrientation orientation) =>
        orientation == PaperOrientation.Landscape ? PlotFrameStrings.OrientationLandscape : PlotFrameStrings.OrientationPortrait;

    private FrameStartOption AddStart(PlotFrame frame)
    {
        var copy = frame with { SourceLibrary = null };
        var option = new FrameStartOption(copy.NameFor(_language), copy.Id, copy, isBlank: false, () => _render(copy, CardWidth));
        Starts.Insert(0, option);
        return option;
    }

    /// <summary>The title block of dcad for the chosen page (CR-52): with the revision history, as wide as the page allows.</summary>
    private TitleBlock StandardBlock => SelectedStart?.Frame is { } frame ? RevisionTitleBlock.For(frame.Format) : StandardTitleBlock.Create();

    /// <summary>The new block of *Design a new one*: the standard block to start from, named after the frame, in the same library.</summary>
    private TitleBlock NewBlock()
    {
        var baseId = (Id.Trim().Length > 0 ? Id.Trim() : "mine/frame") + "-title-block";
        var id = baseId;
        var held = Target?.SourceId is { } source ? _host.Library.TitleBlocks.Where(b => _host.Library.SourcesHavingTitleBlock(b.Id).Contains(source)).Select(b => b.Id).ToHashSet(StringComparer.Ordinal) : [];
        for (var n = 2; held.Contains(id); n++)
        {
            id = baseId + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        return StandardBlock with { Id = id, Description = Name.Trim(), SourceLibrary = null };
    }

    private void RefillTitleBlocks()
    {
        var keep = SelectedTitleBlock;
        TitleBlocks.Clear();
        var start = SelectedStart?.Frame;
        if (start is { TitleBlocks.Count: > 0 })
        {
            TitleBlocks.Add(new TitleBlockOption(TitleBlockChoiceKind.Keep, PlotFrameStrings.NewKeepTitleBlocks,
                string.Join(", ", start.TitleBlocks.Select(p => p.Block.Id)), null, () => _render(start with { Elements = [] }, CardWidth)));
        }

        TitleBlocks.Add(new TitleBlockOption(TitleBlockChoiceKind.None, PlotFrameStrings.NewNoTitleBlock, PlotFrameStrings.NewNoTitleBlockDetail, null, () => null));
        foreach (var block in _host.Library.TitleBlocks.Where(b => start is null || (b.WidthMm <= start.Format.DrawingWidthMm && b.HeightMm <= start.Format.DrawingHeightMm)))
        {
            var shown = block;
            TitleBlocks.Add(new TitleBlockOption(TitleBlockChoiceKind.Library, string.IsNullOrWhiteSpace(block.Description) ? block.Id : block.Description,
                PlotFrameStrings.Format(PlotFrameStrings.NewBlockSize, block.Id, Mm(block.WidthMm), Mm(block.HeightMm)), block, () => _render(TitleBlockPage.For(shown), CardWidth)));
        }

        if (Target is { IsProject: false })
        {
            TitleBlocks.Add(new TitleBlockOption(TitleBlockChoiceKind.DesignNew, PlotFrameStrings.NewDesignTitleBlock, PlotFrameStrings.NewDesignTitleBlockDetail, null,
                () => _render(TitleBlockPage.For(StandardBlock), CardWidth)));
        }

        // dcad's blocks with the history are one choice in three sizes: another page takes its own.
        var isOwn = keep?.Block is { } kept && RevisionTitleBlock.Shipped.Any(b => b.Id == kept.Id);
        SelectedTitleBlock = (keep is null || isOwn ? null : TitleBlocks.FirstOrDefault(o => o.Kind == keep.Kind && o.Block?.Id == keep.Block?.Id))
            ?? TitleBlocks.FirstOrDefault(o => o.Kind == TitleBlockChoiceKind.Keep)
            ?? TitleBlocks.FirstOrDefault(o => o.Block?.Id == StandardBlock.Id)
            ?? TitleBlocks.FirstOrDefault(o => o.Block?.Id == StandardTitleBlock.Id)
            ?? TitleBlocks.FirstOrDefault(o => o.Kind == TitleBlockChoiceKind.Library)
            ?? TitleBlocks[0];
    }

    private void Suggest()
    {
        if (_idTouched)
        {
            return;
        }

        _suggested = SuggestId(Name, Target, string.Empty);
        Id = _suggested;
    }

    private string? Taken(string id, PlotFrameTarget target) =>
        target.IsProject
            ? _host.Store?.Current.PlotFrames.ContainsKey(id) == true ? PlotFrameStrings.Format(PlotFrameStrings.FormIdProjectTaken, id) : null
            : _host.Library.SourcesHavingPlotFrame(id).Contains(target.SourceId!) ? PlotFrameStrings.Format(PlotFrameStrings.FormIdTaken, id, target.Label) : null;

    private void Redraw()
    {
        _preview = null;
        OnPropertyChanged(nameof(Preview));
    }
}
