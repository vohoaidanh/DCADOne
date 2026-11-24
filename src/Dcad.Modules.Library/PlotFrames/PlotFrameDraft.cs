// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>A paper size the form offers: landscape size and the reference grid of a landscape sheet (ISO 5457, 50 mm zones).</summary>
public sealed record PaperPreset(string Name, double WidthMm, double HeightMm, int ZoneColumns, int ZoneRows);

/// <summary>
/// CR-34 T3 / CR-35: a plot frame as the form edits it - the page format (paper, margins, reference grid), the standard title
/// block and an optional revision history. Plain data and rules, no window: <see cref="ToPlotFrame"/> makes the frame the form
/// describes, <see cref="From"/> reads one back. A frame with more than the form can say (a company's own title block, elements
/// drawn in the designer) is edited here only for its page format: <see cref="OwnsTitleBlocks"/> is false and its title blocks
/// and elements are kept as they are.
/// </summary>
public sealed partial class PlotFrameDraft : ObservableObject
{
    private const string CustomPaper = "Custom";
    private const double DefaultBlockWidth = 180;

    private bool _loading;

    [ObservableProperty]
    private string _id = string.Empty;

    [ObservableProperty]
    private string _nameEn = string.Empty;

    [ObservableProperty]
    private string _nameVi = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _paper = "A3";

    [ObservableProperty]
    private PaperOrientation _orientation = PaperOrientation.Landscape;

    [ObservableProperty]
    private double _widthMm = 420;

    [ObservableProperty]
    private double _heightMm = 297;

    [ObservableProperty]
    private double _marginLeftMm = 20;

    [ObservableProperty]
    private double _marginTopMm = 5;

    [ObservableProperty]
    private double _marginRightMm = 5;

    [ObservableProperty]
    private double _marginBottomMm = 5;

    [ObservableProperty]
    private double _zoneStripMm = 5;

    [ObservableProperty]
    private int _zoneColumns = 8;

    [ObservableProperty]
    private int _zoneRows = 6;

    [ObservableProperty]
    private bool _hasTitleBlock = true;

    [ObservableProperty]
    private double _titleBlockWidthMm = 180;

    [ObservableProperty]
    private double _titleBlockHeightMm = 40;

    [ObservableProperty]
    private bool _revisionTable;

    [ObservableProperty]
    private int _revisionRows = 6;

    /// <summary>The paper sizes with a preset; anything else is <see cref="CustomPaperName"/>.</summary>
    public static IReadOnlyList<PaperPreset> Presets { get; } =
    [
        new("A4", 297, 210, 6, 4),
        new("A3", 420, 297, 8, 6),
        new("A2", 594, 420, 12, 8),
        new("A1", 841, 594, 16, 12),
    ];

    public static string CustomPaperName => CustomPaper;

    /// <summary>The names the paper choice lists.</summary>
    public static IReadOnlyList<string> PaperNames { get; } = [.. Presets.Select(p => p.Name), CustomPaper];

    /// <summary>The frame this edits, or null for a new one; what the form cannot show is kept from it.</summary>
    public PlotFrame? Basis { get; private init; }

    /// <summary>The form says every title block and element of the frame; false keeps the frame's own as they are.</summary>
    public bool OwnsTitleBlocks { get; private init; } = true;

    /// <summary>A blank A3 landscape frame with the standard title block.</summary>
    public static PlotFrameDraft Blank() => new();

    /// <summary>The form's view of <paramref name="frame"/>.</summary>
    public static PlotFrameDraft From(PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var standard = frame.TitleBlocks.FirstOrDefault(p => p.Block.Id == StandardTitleBlock.Id)?.Block;
        var history = frame.TitleBlocks.FirstOrDefault(p => RevisionHistoryBlock.IsRevisionHistory(p.Block.Id))?.Block;
        var format = frame.Format;
        var read = new PlotFrameDraft { _loading = true };
        read.Id = frame.Id;
        read.NameEn = frame.Names.GetValueOrDefault("en", string.Empty);
        read.NameVi = frame.Names.GetValueOrDefault("vi", string.Empty);
        read.Description = frame.Description;
        read.Paper = PaperNames.Contains(format.Paper, StringComparer.Ordinal) ? format.Paper : CustomPaper;
        read.Orientation = format.Orientation;
        read.WidthMm = format.WidthMm;
        read.HeightMm = format.HeightMm;
        read.MarginLeftMm = format.MarginLeftMm;
        read.MarginTopMm = format.MarginTopMm;
        read.MarginRightMm = format.MarginRightMm;
        read.MarginBottomMm = format.MarginBottomMm;
        read.ZoneStripMm = format.Grid.StripWidthMm;
        read.ZoneColumns = format.Grid.Columns;
        read.ZoneRows = format.Grid.Rows;
        read.HasTitleBlock = standard is not null;
        read.TitleBlockWidthMm = standard?.WidthMm ?? read.TitleBlockWidthMm;
        read.TitleBlockHeightMm = standard?.HeightMm ?? read.TitleBlockHeightMm;
        read.RevisionTable = history is not null;
        read.RevisionRows = history is null ? read.RevisionRows : Math.Max(1, (int)Math.Round((history.HeightMm - RevisionHistoryBlock.HeaderHeightMm) / RevisionHistoryBlock.RowHeightMm));
        read._loading = false;

        // The form owns the title blocks when it would make exactly them (and the frame draws nothing else).
        return new PlotFrameDraft { Basis = frame, OwnsTitleBlocks = frame.Elements.Count == 0 && SamePlacements(read.FormTitleBlocks(), frame.TitleBlocks) }.CopyFrom(read);
    }

    /// <summary>Sets paper, orientation, size and the reference grid from a preset (a Custom paper changes nothing but its name).</summary>
    public void UsePaper(string name, PaperOrientation orientation)
    {
        _loading = true;
        Paper = name;
        Orientation = orientation;
        if (Presets.FirstOrDefault(p => p.Name == name) is { } preset)
        {
            var landscape = orientation == PaperOrientation.Landscape;
            WidthMm = landscape ? preset.WidthMm : preset.HeightMm;
            HeightMm = landscape ? preset.HeightMm : preset.WidthMm;
            ZoneColumns = landscape ? preset.ZoneColumns : preset.ZoneRows;
            ZoneRows = landscape ? preset.ZoneRows : preset.ZoneColumns;
        }

        _loading = false;
    }

    /// <summary>The frame the form describes: the original with the form's fields applied (or a new one).</summary>
    public PlotFrame ToPlotFrame()
    {
        // The names of other languages (de, fr, ...) are not on the form; they stay as the frame has them.
        var names = (Basis?.Names ?? ValueDictionary<string, string>.Empty).Where(n => n.Key is not ("en" or "vi")).ToList();
        if (!string.IsNullOrWhiteSpace(NameEn))
        {
            names.Add(new("en", NameEn.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(NameVi))
        {
            names.Add(new("vi", NameVi.Trim()));
        }

        var paper = Paper == CustomPaper && Basis is { } own && !PaperNames.Contains(own.Format.Paper, StringComparer.Ordinal) ? own.Format.Paper : Paper;
        var format = new PageFormat
        {
            Paper = paper,
            Orientation = Orientation,
            WidthMm = WidthMm,
            HeightMm = HeightMm,
            MarginLeftMm = MarginLeftMm,
            MarginTopMm = MarginTopMm,
            MarginRightMm = MarginRightMm,
            MarginBottomMm = MarginBottomMm,
            Grid = new ReferenceGrid { Columns = ZoneColumns, Rows = ZoneRows, StripWidthMm = ZoneStripMm },
        };
        var basis = Basis ?? new PlotFrame { Id = Id, Format = format };
        return basis with
        {
            Id = Id.Trim(),
            Description = Description.Trim(),
            Names = ValueDictionary.Create(names),
            Format = format,
            TitleBlocks = OwnsTitleBlocks ? FormTitleBlocks() : basis.TitleBlocks,
            SourceLibrary = null,
        };
    }

    /// <summary>What is wrong with the form, as sentences (the form's own checks, then the frame's).</summary>
    public IReadOnlyList<string> Errors(bool forLibrary)
    {
        var errors = new List<string>();
        if (OwnsTitleBlocks && RevisionTable && RevisionRows is < 1 or > RevisionHistoryBlock.MaxRows)
        {
            errors.Add(PlotFrameStrings.FormRevisionRowsInvalid);
        }

        if (string.IsNullOrWhiteSpace(Id))
        {
            errors.Add(PlotFrameStrings.FormIdEmpty);
            return errors;
        }

        if (forLibrary && !FrameValidator.IsLibraryId(Id.Trim()))
        {
            errors.Add(PlotFrameStrings.FormIdInvalid);
        }

        errors.AddRange(FrameValidator.Validate(ToPlotFrame(), forLibrary: false).Select(e => e.Message));
        return errors;
    }

    partial void OnPaperChanged(string value)
    {
        if (!_loading)
        {
            UsePaper(value, Orientation);
        }
    }

    partial void OnOrientationChanged(PaperOrientation value)
    {
        if (!_loading)
        {
            UsePaper(Paper, value);
        }
    }

    /// <summary>The title blocks the form makes: the standard one, and above it a revision history when asked for.</summary>
    private ValueList<TitleBlockPlacement> FormTitleBlocks()
    {
        var placements = new List<TitleBlockPlacement>();
        if (HasTitleBlock)
        {
            placements.Add(new TitleBlockPlacement { Block = StandardTitleBlock.Create(TitleBlockWidthMm, TitleBlockHeightMm) });
        }

        if (RevisionTable)
        {
            placements.Add(new TitleBlockPlacement
            {
                Block = RevisionHistoryBlock.Create(RevisionRows, HasTitleBlock ? TitleBlockWidthMm : DefaultBlockWidth),
                OffsetYMm = HasTitleBlock ? TitleBlockHeightMm : 0,
            });
        }

        return ValueList.From(placements);
    }

    /// <summary>
    /// The title blocks are the form's own when they are the same blocks in the same places. They are compared by what the form says
    /// (which block, its size, where it sits), not by every coordinate: a file writes four decimals, the block is made with more.
    /// </summary>
    private static bool SamePlacements(ValueList<TitleBlockPlacement> made, ValueList<TitleBlockPlacement> stored) =>
        made.Count == stored.Count && made.Zip(stored).All(pair =>
            pair.First.Block.Id == pair.Second.Block.Id
            && pair.First.Block.Elements.Count == pair.Second.Block.Elements.Count
            && pair.First.Corner == pair.Second.Corner
            && Near(pair.First.Block.WidthMm, pair.Second.Block.WidthMm) && Near(pair.First.Block.HeightMm, pair.Second.Block.HeightMm)
            && Near(pair.First.OffsetXMm, pair.Second.OffsetXMm) && Near(pair.First.OffsetYMm, pair.Second.OffsetYMm));

    private static bool Near(double a, double b) => Math.Abs(a - b) < 1e-3;

    private PlotFrameDraft CopyFrom(PlotFrameDraft other)
    {
        _loading = true;
        Id = other.Id;
        NameEn = other.NameEn;
        NameVi = other.NameVi;
        Description = other.Description;
        Paper = other.Paper;
        Orientation = other.Orientation;
        WidthMm = other.WidthMm;
        HeightMm = other.HeightMm;
        MarginLeftMm = other.MarginLeftMm;
        MarginTopMm = other.MarginTopMm;
        MarginRightMm = other.MarginRightMm;
        MarginBottomMm = other.MarginBottomMm;
        ZoneStripMm = other.ZoneStripMm;
        ZoneColumns = other.ZoneColumns;
        ZoneRows = other.ZoneRows;
        HasTitleBlock = other.HasTitleBlock;
        TitleBlockWidthMm = other.TitleBlockWidthMm;
        TitleBlockHeightMm = other.TitleBlockHeightMm;
        RevisionTable = other.RevisionTable;
        RevisionRows = other.RevisionRows;
        _loading = false;
        return this;
    }
}
