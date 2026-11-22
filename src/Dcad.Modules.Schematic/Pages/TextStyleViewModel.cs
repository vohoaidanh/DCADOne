// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One colour a text can take in the Text properties dialog; null <see cref="Rgb"/> = the one it inherits.</summary>
public sealed record TextColorChoice(uint? Rgb, IBrush Brush, string Label, IRelayCommand Choose);

/// <summary>CR-22: which texts the Text properties dialog changes.</summary>
public enum TextScope
{
    /// <summary>The text (and the same text of the other selected symbols when its symbol is one of them).</summary>
    Text,

    /// <summary>Every text of its kind on the symbol (on each selected symbol when its symbol is one of them).</summary>
    Symbol,

    /// <summary>Every text of its kind on the page.</summary>
    Page,

    /// <summary>The project's look of the kind (Settings ▸ Drawing): every text of it that has no look of its own.</summary>
    Project,
}

/// <summary>CR-22: what the Text properties dialog opens with, read from the page (<see cref="SheetEditorViewModel.TextPropertiesAt"/>).</summary>
/// <param name="Text">What the text says (read only: it comes from the device and its part).</param>
/// <param name="Kind">Its kind (<see cref="TextField.KindOf"/>).</param>
/// <param name="DeviceTag">The device the text belongs to.</param>
/// <param name="Own">The text's own entry, or null when it has none.</param>
/// <param name="Under">Its look without its own: the part's, the project's (<see cref="SymbolTextFields.StyleUnder"/>).</param>
/// <param name="DefaultHeightMm">The height it takes without one of its own.</param>
/// <param name="Offset">How far it sits from its default place, on the page (mm).</param>
/// <param name="Source">Where its look comes from, said in the UI language.</param>
public sealed record TextPropertiesInput(string Text, string Kind, string DeviceTag, SymbolText? Own, TextStyle Under, double DefaultHeightMm, Point2 Offset, string Source);

/// <summary>
/// CR-21, CR-22: the Text properties dialog - one text of a placed symbol: its font, height, bold, italic, colour, frame and mask,
/// which way it reads and where it sits, with a preview; applied to the text, its kind on the symbol or the page, or as the
/// project's look of the kind. A member left as it inherits stays out of the text's own entry; <see cref="Accept"/> sets
/// <see cref="Result"/> with only the members changed.
/// </summary>
public sealed partial class TextStyleViewModel : ObservableObject
{
    private static readonly Rotation[] Rotations = [Rotation.R0, Rotation.R90, Rotation.R180, Rotation.R270];

    private readonly TextStyle _opened;
    private readonly Rotation _openedRotation;
    private readonly TextStyle _under;
    private readonly double _defaultHeight;
    private readonly Point2 _openedOffset;

    [ObservableProperty]
    private string _heightText = string.Empty;

    [ObservableProperty]
    private int _fontIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorBrush))]
    private uint? _color;

    [ObservableProperty]
    private bool _bold;

    [ObservableProperty]
    private bool _italic;

    [ObservableProperty]
    private bool _frame;

    [ObservableProperty]
    private bool _mask;

    [ObservableProperty]
    private int _rotationIndex;

    [ObservableProperty]
    private string _offsetXText;

    [ObservableProperty]
    private string _offsetYText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScopeHint), nameof(PlacesThisText), nameof(TurnsTexts))]
    private int _scopeIndex;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private Scene _previewScene = new([]);

    public TextStyleViewModel(TextPropertiesInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Content = input.Text;
        _under = input.Under;
        _defaultHeight = input.DefaultHeightMm;
        _openedOffset = input.Offset;
        IsTag = input.Kind == TextField.KindTag;
        KindName = KindNameOf(input.Kind);
        Subject = $"{input.DeviceTag} • {KindName}";
        Source = SchematicStrings.Format(SchematicStrings.TextPropsSource, input.Source);
        HeightHint = SchematicStrings.Format(SchematicStrings.TextStyleHeightDefault, Format(input.DefaultHeightMm));
        Scopes = IsTag
            ? [SchematicStrings.TextScopeText, SchematicStrings.TextScopePage, SchematicStrings.TextScopeProject] // a symbol has one tag
            : [SchematicStrings.TextScopeText, SchematicStrings.TextScopeSymbol, SchematicStrings.TextScopePage, SchematicStrings.TextScopeProject];
        var style = input.Own?.Style ?? TextStyle.Empty;
        _opened = style;
        _openedRotation = input.Own?.Rotation ?? Rotation.R0;
        _heightText = style.HeightMm is { } height ? Format(height) : string.Empty;
        _fontIndex = style.Font is { } font && TextFonts.All.Contains(font) ? TextFonts.All.ToList().IndexOf(font) + 1 : 0;
        _color = style.Color;
        _bold = (style.Bold ?? _under.Bold) == true;
        _italic = (style.Italic ?? _under.Italic) == true;
        _frame = (style.Frame ?? _under.Frame) == true;
        _mask = (style.Mask ?? _under.Mask) == true;
        _rotationIndex = Array.IndexOf(Rotations, _openedRotation);
        _offsetXText = Format(input.Offset.X);
        _offsetYText = Format(input.Offset.Y);
        Fonts = [SchematicStrings.Format(SchematicStrings.TextPropsFontDefault, _under.Font ?? TextFonts.Inter), .. TextFonts.All];
        Colors =
        [
            new TextColorChoice(null, Brushes.Transparent, SchematicStrings.TextStyleColorDefault, new RelayCommand(() => Color = null)),
            .. TextColors.Palette.Select(c => new TextColorChoice(c.Rgb, BrushOf(c.Rgb), c.Code, new RelayCommand(() => Color = c.Rgb))),
        ];
        UpdatePreview();
    }

    /// <summary>"K1 • Pin number": the device and the kind of text.</summary>
    public string Subject { get; }

    public string KindName { get; }

    public bool IsTag { get; }

    /// <summary>What the text says; changed where it comes from (the device, its part), not here.</summary>
    public string Content { get; }

    /// <summary>"Style: from the component" - where the look it has now comes from.</summary>
    public string Source { get; }

    public string HeightHint { get; }

    public IReadOnlyList<string> Heights { get; } = [.. TextStyle.Heights.Select(Format)];

    public IReadOnlyList<string> Fonts { get; }

    public IReadOnlyList<string> RotationNames { get; } = [.. Rotations.Select(r => string.Create(CultureInfo.InvariantCulture, $"{(int)r * 90}°"))];

    public IReadOnlyList<TextColorChoice> Colors { get; }

    public IReadOnlyList<string> Scopes { get; }

    /// <summary>The colour shown beside the palette: the one picked, or the one it inherits, or none.</summary>
    public IBrush ColorBrush => (Color ?? _under.Color) is { } rgb ? BrushOf(rgb) : Brushes.Transparent;

    /// <summary>The scope picked (the tag's list has no "on the symbol": a symbol has one tag).</summary>
    public TextScope Scope => IsTag && ScopeIndex > 0 ? (TextScope)(ScopeIndex + 1) : (TextScope)Math.Clamp(ScopeIndex, 0, 3);

    /// <summary>Only one text is moved by an offset.</summary>
    public bool PlacesThisText => Scope == TextScope.Text;

    /// <summary>The project's look has no direction: each text keeps its own.</summary>
    public bool TurnsTexts => Scope != TextScope.Project;

    public string ScopeHint => Scope switch
    {
        TextScope.Symbol => SchematicStrings.Format(SchematicStrings.TextScopeSymbolHint, KindName),
        TextScope.Page => SchematicStrings.Format(SchematicStrings.TextScopePageHint, KindName),
        TextScope.Project => SchematicStrings.Format(SchematicStrings.TextScopeProjectHint, KindName),
        _ => SchematicStrings.TextScopeTextHint,
    };

    /// <summary>What the preview shows, for its fit.</summary>
    public Rect2 PreviewExtent { get; private set; }

    /// <summary>What was accepted - the members changed from what the dialog opened with, where, and the new offset when it
    /// moved; null until <see cref="Accept"/> or <see cref="ResetDefault"/> succeeds (or when cancelled).</summary>
    public (SymbolTextEdit Edit, TextScope Scope, Point2? Offset)? Result { get; private set; }

    /// <summary>Raised when the dialog has a result; it closes on it.</summary>
    public event EventHandler? Accepted;

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(HeightText) or nameof(FontIndex) or nameof(Color) or nameof(Bold) or nameof(Italic)
            or nameof(Frame) or nameof(Mask) or nameof(RotationIndex))
        {
            UpdatePreview();
        }
    }

    [RelayCommand]
    private void PickHeight(string height) => HeightText = height;

    /// <summary>↻ 90°: the next direction, counter-clockwise like R on the page.</summary>
    [RelayCommand]
    private void TurnOnce() => RotationIndex = (RotationIndex + 1) % Rotations.Length;

    [RelayCommand]
    private void ResetDefault()
    {
        Result = (SymbolTextEdit.Reset, Scope, null);
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Accept()
    {
        double? height = null;
        var typed = HeightText.Trim();
        if (typed.Length > 0)
        {
            if (!TryRead(typed, out var value) || value < TextStyle.MinHeightMm || value > TextStyle.MaxHeightMm)
            {
                Error = SchematicStrings.Format(SchematicStrings.TextStyleBadHeight, typed, Format(TextStyle.MinHeightMm), Format(TextStyle.MaxHeightMm));
                return;
            }

            height = value;
        }

        if (!TryRead(OffsetXText, out var dx) || !TryRead(OffsetYText, out var dy))
        {
            Error = SchematicStrings.TextPropsBadOffset;
            return;
        }

        var style = Style(height);
        var rotation = Rotations[Math.Clamp(RotationIndex, 0, Rotations.Length - 1)];
        var changed = SymbolTextMembers.None;
        changed |= style.HeightMm != _opened.HeightMm ? SymbolTextMembers.Height : 0;
        changed |= style.Font != _opened.Font ? SymbolTextMembers.Font : 0;
        changed |= style.Color != _opened.Color ? SymbolTextMembers.Color : 0;
        changed |= style.Bold != _opened.Bold ? SymbolTextMembers.Bold : 0;
        changed |= style.Italic != _opened.Italic ? SymbolTextMembers.Italic : 0;
        changed |= style.Frame != _opened.Frame ? SymbolTextMembers.Frame : 0;
        changed |= style.Mask != _opened.Mask ? SymbolTextMembers.Mask : 0;
        changed |= TurnsTexts && rotation != _openedRotation ? SymbolTextMembers.Rotation : 0;
        var offset = new Point2(dx, dy);
        var moved = PlacesThisText && (Math.Abs(offset.X - _openedOffset.X) > 1e-6 || Math.Abs(offset.Y - _openedOffset.Y) > 1e-6);
        Result = (new SymbolTextEdit(style, rotation, changed), Scope, moved ? offset : null);
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The text's own style as the dialog shows it: a member equal to what it inherits is left to inherit.</summary>
    private TextStyle Style(double? height) => new()
    {
        HeightMm = height,
        Font = FontIndex > 0 && FontIndex <= TextFonts.All.Count ? TextFonts.All[FontIndex - 1] : null,
        Color = Color,
        Bold = Bold == (_under.Bold == true) ? null : Bold,
        Italic = Italic == (_under.Italic == true) ? null : Italic,
        Frame = Frame == (_under.Frame == true) ? null : Frame,
        Mask = Mask == (_under.Mask == true) ? null : Mask,
    };

    /// <summary>The text drawn as it will look, a wire running under it (to show the mask), by the drawing's own renderer.</summary>
    private void UpdatePreview()
    {
        var height = TryRead(HeightText, out var typed) && typed >= TextStyle.MinHeightMm && typed <= TextStyle.MaxHeightMm ? typed : _defaultHeight;
        var look = Style(null).Over(_under);
        var rotation = Rotations[Math.Clamp(RotationIndex, 0, Rotations.Length - 1)];
        var text = Content.Length == 0 ? "?" : Content;
        var width = Math.Max(1, text.Length) * height * DrawingFonts.WidthFactor(look.Font);
        Point2[] corners = [new(0, 0), new(width, 0), new(width, height), new(0, height)];
        var turned = corners.Select(c => c.Rotate(rotation)).ToList();
        var box = new Rect2(turned.Min(c => c.X), turned.Min(c => c.Y), turned.Max(c => c.X), turned.Max(c => c.Y));
        var reach = (Math.Max(box.Width, box.Height) / 2) + (4 * height); // the wire runs well past the text on both sides
        var middle = box.Centre;
        PreviewExtent = new Rect2(middle.X - reach, box.MinY - height, middle.X + reach, box.MaxY + height);
        PreviewScene = new Scene(
        [
            new WireRenderItem
            {
                Owner = new EntityRef(EntityKind.Wire, Guid.Empty),
                Bounds = new Rect2(middle.X - reach, middle.Y, middle.X + reach, middle.Y),
                Points = Dcad.Core.Collections.ValueList.From([new Point2(middle.X - reach, middle.Y), new Point2(middle.X + reach, middle.Y)]),
            },
            new SymbolTextRenderItem
            {
                Owner = new EntityRef(EntityKind.Symbol, Guid.Empty),
                Bounds = box,
                Kind = SymbolTextKind.Property,
                Field = "preview",
                Position = Point2.Origin,
                Rotation = rotation,
                Text = text,
                HeightMm = height,
                Bold = look.Bold == true,
                Italic = look.Italic == true,
                Color = look.Color,
                Font = look.Font,
                Frame = look.Frame == true,
                Mask = look.Mask == true,
            },
        ]);
    }

    private static string KindNameOf(string kind) => kind switch
    {
        TextField.KindTag => SchematicStrings.TextKindTag,
        TextField.KindPinNumber => SchematicStrings.TextKindPinNumber,
        TextField.KindPinName => SchematicStrings.TextKindPinName,
        _ => SchematicStrings.TextKindProperty,
    };

    private static bool TryRead(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string Format(double mm) => mm.ToString("0.##", CultureInfo.InvariantCulture);

    private static SolidColorBrush BrushOf(uint rgb) => new(Avalonia.Media.Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}
