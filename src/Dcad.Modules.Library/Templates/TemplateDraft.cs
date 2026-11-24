// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.Templates;

/// <summary>A paper size the form offers: landscape size and the zone grid of a landscape sheet (ISO 5457, 50 mm zones).</summary>
public sealed record PaperPreset(string Name, double WidthMm, double HeightMm, int ZoneColumns, int ZoneRows);

/// <summary>
/// CR-34 T3: a page template as the form edits it - paper, margins, zones, a standard title block and an optional
/// revision history table. Plain data and rules, no window: <see cref="ToTemplate"/> makes the template the form describes,
/// <see cref="From"/> reads one back. A template whose blocks are more than the form can say (a company's own title block,
/// built in the designer) is edited here only for its paper, margins and zones: <see cref="OwnsBlocks"/> is false and
/// its blocks are kept as they are.
/// </summary>
public sealed partial class TemplateDraft : ObservableObject
{
    public const string TitleBlockId = "titleblock";
    public const string RevisionsId = "revisions";

    private const string CustomPaper = "Custom";
    private const double RevisionColumnsFixed = 70;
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

    /// <summary>The template this edits, or null for a new one; what the form cannot show is kept from it.</summary>
    public SheetTemplate? Basis { get; private init; }

    /// <summary>The form says every block of the template; false keeps the template's own blocks as they are.</summary>
    public bool OwnsBlocks { get; private init; } = true;

    /// <summary>A blank A3 landscape template with the standard title block.</summary>
    public static TemplateDraft Blank() => new();

    /// <summary>The form's view of <paramref name="template"/>.</summary>
    public static TemplateDraft From(SheetTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        var blocks = template.Blocks;
        var tableOfForm = blocks.OfType<TableBlock>().FirstOrDefault(b => b.Id == RevisionsId && b.Source == TableBlock.RevisionsSource);
        var titleOfForm = blocks.OfType<CellBlock>().FirstOrDefault(b => b.Id == TitleBlockId);
        var (hasTitle, width, height) = blocks.Count == 0
            ? (template.HasTitleBlock, template.TitleBlockWidthMm, template.TitleBlockHeightMm)
            : (titleOfForm is not null, titleOfForm?.Width ?? template.TitleBlockWidthMm, titleOfForm?.Height ?? template.TitleBlockHeightMm);
        var read = new TemplateDraft { _loading = true };
        read.Id = template.Id;
        read.NameEn = template.Names.GetValueOrDefault("en", string.Empty);
        read.NameVi = template.Names.GetValueOrDefault("vi", string.Empty);
        read.Description = template.Description;
        read.Paper = PaperNames.Contains(template.Paper, StringComparer.Ordinal) ? template.Paper : CustomPaper;
        read.Orientation = template.Orientation;
        read.WidthMm = template.WidthMm;
        read.HeightMm = template.HeightMm;
        read.MarginLeftMm = template.MarginLeftMm;
        read.MarginTopMm = template.MarginTopMm;
        read.MarginRightMm = template.MarginRightMm;
        read.MarginBottomMm = template.MarginBottomMm;
        read.ZoneStripMm = template.ZoneStripWidthMm;
        read.ZoneColumns = template.ZoneColumns;
        read.ZoneRows = template.ZoneRows;
        read.HasTitleBlock = hasTitle;
        read.TitleBlockWidthMm = width;
        read.TitleBlockHeightMm = height;
        read.RevisionTable = tableOfForm is not null;
        read.RevisionRows = tableOfForm?.Rows ?? 6;
        read._loading = false;

        // The form owns the blocks when it would make exactly them.
        return new TemplateDraft { Basis = template, OwnsBlocks = read.FormBlocks().SequenceEqual(blocks) }.CopyFrom(read);
    }

    /// <summary>Sets paper, orientation, size and the zone grid from a preset (a Custom paper changes nothing but its name).</summary>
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

    /// <summary>The template the form describes: the original with the form's fields applied (or a new one).</summary>
    public SheetTemplate ToTemplate()
    {
        // The names of other languages (de, fr, ...) are not on the form; they stay as the template has them.
        var names = (Basis?.Names ?? ValueDictionary<string, string>.Empty).Where(n => n.Key is not ("en" or "vi")).ToList();
        if (!string.IsNullOrWhiteSpace(NameEn))
        {
            names.Add(new("en", NameEn.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(NameVi))
        {
            names.Add(new("vi", NameVi.Trim()));
        }

        var basis = Basis ?? new SheetTemplate
        {
            Id = Id,
            Paper = Paper,
            WidthMm = WidthMm,
            HeightMm = HeightMm,
            ZoneColumns = ZoneColumns,
            ZoneRows = ZoneRows,
            TitleBlockFields = SheetTemplateDefaults.Iso7200Fields,
        };
        return basis with
        {
            Id = Id.Trim(),
            Description = Description.Trim(),
            Names = ValueDictionary.Create(names),
            Paper = Paper == CustomPaper && Basis is { } own && !PaperNames.Contains(own.Paper, StringComparer.Ordinal) ? own.Paper : Paper,
            Orientation = Orientation,
            WidthMm = WidthMm,
            HeightMm = HeightMm,
            MarginLeftMm = MarginLeftMm,
            MarginTopMm = MarginTopMm,
            MarginRightMm = MarginRightMm,
            MarginBottomMm = MarginBottomMm,
            ZoneStripWidthMm = ZoneStripMm,
            ZoneColumns = ZoneColumns,
            ZoneRows = ZoneRows,
            HasTitleBlock = OwnsBlocks ? HasTitleBlock : basis.HasTitleBlock,
            TitleBlockWidthMm = OwnsBlocks ? TitleBlockWidthMm : basis.TitleBlockWidthMm,
            TitleBlockHeightMm = OwnsBlocks ? TitleBlockHeightMm : basis.TitleBlockHeightMm,
            Blocks = OwnsBlocks ? FormBlocks() : basis.Blocks,
            SourceLibrary = null,
        };
    }

    /// <summary>What is wrong with the form, as sentences (the form's own checks, then the template's).</summary>
    public IReadOnlyList<string> Errors(bool forLibrary)
    {
        var errors = new List<string>();
        if (OwnsBlocks && RevisionTable && RevisionRows < 1)
        {
            errors.Add(TemplateStrings.FormRevisionRowsInvalid);
        }

        if (string.IsNullOrWhiteSpace(Id))
        {
            errors.Add(TemplateStrings.FormIdEmpty);
            return errors;
        }

        if (forLibrary && !TemplateValidator.IsLibraryId(Id.Trim()))
        {
            errors.Add(TemplateStrings.FormIdInvalid);
        }

        errors.AddRange(TemplateValidator.Validate(ToTemplate(), forLibrary: false).Select(e => e.Message));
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

    /// <summary>The blocks the form makes: none when it is the plain standard title block (the template then draws it by itself).</summary>
    private ValueList<PageBlock> FormBlocks()
    {
        if (!RevisionTable)
        {
            return [];
        }

        var width = HasTitleBlock ? TitleBlockWidthMm : DefaultBlockWidth;
        var blocks = new List<PageBlock>();
        if (HasTitleBlock)
        {
            blocks.Add(StandardTitleBlock.Create(TitleBlockWidthMm, TitleBlockHeightMm));
        }

        blocks.Add(new TableBlock
        {
            Id = RevisionsId,
            Source = TableBlock.RevisionsSource,
            OffsetYMm = HasTitleBlock ? TitleBlockHeightMm : 0,
            Rows = RevisionRows,
            FillFromBottom = true,
            Columns =
            [
                new TableColumn { WidthMm = 15, HeaderKey = "Revision", Value = "{row.rev}" },
                new TableColumn { WidthMm = 25, HeaderKey = "Date", Value = "{row.date}" },
                new TableColumn { WidthMm = 30, HeaderKey = "Author", Value = "{row.author}" },
                new TableColumn { WidthMm = width - RevisionColumnsFixed, HeaderKey = "Description", Value = "{row.description}" },
            ],
        });
        return ValueList.From(blocks);
    }

    private TemplateDraft CopyFrom(TemplateDraft other)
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
