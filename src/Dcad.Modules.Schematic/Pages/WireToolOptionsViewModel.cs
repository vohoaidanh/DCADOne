// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Ribbon;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// SC-TOOL-01: what the wire tool makes, over <see cref="WireDefaults"/>, which the ribbon's wire combos share (SR-WIRE-04…06).
/// A choice applies to the next wire and leaves the keys with the page.
/// </summary>
public sealed partial class WireToolOptionsViewModel : ObservableObject, IDisposable
{
    private readonly SheetEditorViewModel _editor;
    private readonly WireTool _tool;
    private readonly WireDefaults _defaults;
    private readonly Func<ProjectDocument> _document;
    private readonly IPartCatalog _catalog;

    public WireToolOptionsViewModel(SheetEditorViewModel editor, WireTool tool, WireDefaults defaults, Func<ProjectDocument> document, IPartCatalog catalog)
    {
        _editor = editor;
        _tool = tool;
        _defaults = defaults;
        _document = document;
        _catalog = catalog;
        defaults.Changed += OnDefaultsChanged;
    }

    private WireSizeDisplay Display => _document().Settings.WireSizeDisplay;

    public IReadOnlyList<string> Csas => WireDefaultEdits.Csas(Display);

    /// <summary>"CSA (mm²)".</summary>
    public string SizeLabel => $"{SchematicStrings.ToolOptionCsa} ({(Display == WireSizeDisplay.Awg ? "AWG" : "mm²")})";

    /// <summary>The most styles offered: the ones the drawing uses most.</summary>
    private const int MostStyles = 8;

    /// <summary>CR-55: each size and colour the drawing already has together, the most used first; one click takes both.</summary>
    public IReadOnlyList<WireChoice> Styles =>
        [.. _document().Wires.Values.GroupBy(w => (w.CsaMm2, w.Color)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.CsaMm2).ThenBy(g => g.Key.Color, StringComparer.Ordinal)
            .Take(MostStyles).Select(g => new WireChoice(
                $"{WireSizes.Number(g.Key.CsaMm2, Display)} {g.Key.Color}",
                SwatchOf(g.Key.Color),
                g.Key.CsaMm2 == _defaults.LastCsaMm2 && g.Key.Color == _defaults.LastColor,
                new RelayCommand(() =>
                {
                    _defaults.LastCsaMm2 = g.Key.CsaMm2;
                    _defaults.LastColor = g.Key.Color;
                }))
            { Tip = SchematicStrings.Format(SchematicStrings.ToolOptionStyleTip, WireSizes.Label(g.Key.CsaMm2, Display), g.Key.Color) })];

    public bool HasStyles => _document().Wires.Count > 0;

    /// <summary>Every standard size, a button each.</summary>
    public IReadOnlyList<WireChoice> SizeChoices => [.. WireSizes.Standard(Display).Select(mm2 => new WireChoice(WireSizes.Number(mm2, Display), null, WireSizes.Number(mm2, Display) == WireSizes.Number(_defaults.LastCsaMm2, Display), new RelayCommand(() => _defaults.LastCsaMm2 = mm2)))];

    /// <summary>Every colour of the project, a button each.</summary>
    public IReadOnlyList<WireChoice> ColourChoices => [.. Colours.Select(c => new WireChoice(c, SwatchOf(c), c == Colour, new RelayCommand(() => Colour = c)))];

    private Avalonia.Media.IBrush? SwatchOf(string code)
    {
        var table = _document().ColorTable;
        return table.TryGetValue(code, out var colour) || table.TryGetValue(code.Split('/')[0], out colour) ? WireChoice.BrushOf(colour.Rgb) : null;
    }

    public string Csa
    {
        get => WireSizes.Format(_defaults.LastCsaMm2, Display);
        set
        {
            if (value != Csa && WireSizes.TryParse(value, out var csa, Display))
            {
                _defaults.LastCsaMm2 = csa;
            }
        }
    }

    public IReadOnlyList<string> Colours => [.. _document().ColorTable.Keys.Order(StringComparer.Ordinal)];

    public string Colour
    {
        get => _defaults.LastColor;
        set
        {
            if (!string.IsNullOrEmpty(value))
            {
                _defaults.LastColor = value;
            }
        }
    }

    /// <summary>The next wire's number: the typed one, else the next free one.</summary>
    public string Number => _defaults.TypedNumberPending(_document())
        ? _defaults.NumberFor(_document())
        : $"{SchematicStrings.ToolOptionAuto} ({_defaults.NumberFor(_document())})";

    public IReadOnlyList<string> WireTypes =>
    [
        SchematicStrings.ToolOptionNone,
        .. _document().LocalParts.Values.Concat(_catalog.Parts)
            .Where(p => p.Group == ProductGroupId.WireType)
            .Select(p => p.Id.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    public string WireType
    {
        get => _defaults.LastWireType?.Value ?? SchematicStrings.ToolOptionNone;
        set
        {
            if (value is not null)
            {
                _defaults.LastWireType = value == SchematicStrings.ToolOptionNone ? null : PartId.Parse(value);
            }
        }
    }

    public IReadOnlyList<string> FirstBends { get; } = [SchematicStrings.ToolOptionHorizontal, SchematicStrings.ToolOptionVertical];

    public string FirstBend
    {
        get => _tool.HorizontalFirst ? SchematicStrings.ToolOptionHorizontal : SchematicStrings.ToolOptionVertical;
        set
        {
            if (value is not null)
            {
                _tool.HorizontalFirst = value == SchematicStrings.ToolOptionHorizontal;
            }
        }
    }

    public IReadOnlyList<string> SecondWires { get; } = [SchematicStrings.ToolOptionAsk, SchematicStrings.ToolOptionAllow, SchematicStrings.ToolOptionSplice];

    public string SecondWire
    {
        get => _defaults.SecondWire switch
        {
            SecondWireMode.Allow => SchematicStrings.ToolOptionAllow,
            SecondWireMode.Splice => SchematicStrings.ToolOptionSplice,
            _ => SchematicStrings.ToolOptionAsk,
        };
        set
        {
            if (value is not null)
            {
                _defaults.SecondWire = value == SchematicStrings.ToolOptionAllow ? SecondWireMode.Allow
                    : value == SchematicStrings.ToolOptionSplice ? SecondWireMode.Splice
                    : SecondWireMode.Ask;
            }
        }
    }

    public bool Continuous
    {
        get => _defaults.Continuous;
        set => _defaults.Continuous = value;
    }

    /// <summary>A drop-down closed: the next key is for the page again.</summary>
    public void ReturnKeys() => _editor.ClaimPlacementKeys();

    /// <summary>Colours, numbers and parts change with the document.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Colours));
        OnPropertyChanged(nameof(WireTypes));
        ShowDefaults();
    }

    /// <summary>The defaults outlive this tool; it stops following them when it ends.</summary>
    public void Dispose() => _defaults.Changed -= OnDefaultsChanged;

    // Not the lists: a choice arrives here from its own combo, which must not get new items while it selects.
    private void OnDefaultsChanged(object? sender, EventArgs e) => ShowDefaults();

    private void ShowDefaults()
    {
        _tool.HorizontalFirst = _defaults.HorizontalFirst; // the tool of another page's tab flipped it
        OnPropertyChanged(nameof(Csa));
        OnPropertyChanged(nameof(Styles));
        OnPropertyChanged(nameof(HasStyles));
        OnPropertyChanged(nameof(SizeLabel));
        OnPropertyChanged(nameof(SizeChoices));
        OnPropertyChanged(nameof(ColourChoices));
        OnPropertyChanged(nameof(Colour));
        OnPropertyChanged(nameof(Number));
        OnPropertyChanged(nameof(WireType));
        OnPropertyChanged(nameof(FirstBend));
        OnPropertyChanged(nameof(SecondWire));
        OnPropertyChanged(nameof(Continuous));
    }
}
