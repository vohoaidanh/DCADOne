// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One colour a text can take in the Format text dialog; null <see cref="Rgb"/> = the drawing's own (it follows the theme).</summary>
public sealed record TextColorChoice(uint? Rgb, IBrush Brush, string Label, IRelayCommand Choose);

/// <summary>
/// CR-21: the Format text dialog - one text of a placed symbol (or every text of its kind on the symbols it applies to): its
/// height, font, colour, bold, italic and which way it reads. Each member may stay at its default (the part's or the project's
/// look, <see cref="SymbolTextFields.StyleOf"/>); <see cref="Accept"/> checks the height and sets <see cref="Result"/>.
/// </summary>
public sealed partial class TextStyleViewModel : ObservableObject
{
    private static readonly Rotation[] Rotations = [Rotation.R0, Rotation.R90, Rotation.R180, Rotation.R270];

    private readonly TextStyle _opened;
    private readonly Rotation _openedRotation;

    [ObservableProperty]
    private string _heightText = string.Empty;

    [ObservableProperty]
    private int _fontIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorBrush))]
    private uint? _color;

    [ObservableProperty]
    private bool? _bold;

    [ObservableProperty]
    private bool? _italic;

    [ObservableProperty]
    private int _rotationIndex;

    [ObservableProperty]
    private bool _sameKind;

    [ObservableProperty]
    private string? _error;

    /// <param name="text">What the text says (the dialog's subject).</param>
    /// <param name="kind">Its kind (<see cref="TextField.KindOf"/>): "every text of this kind" is offered for all but the tag.</param>
    /// <param name="own">The text's own entry, or null when it has none.</param>
    /// <param name="defaultHeightMm">The height it takes when none is set (shown as the box's hint).</param>
    public TextStyleViewModel(string text, string kind, SymbolText? own, double defaultHeightMm)
    {
        ArgumentNullException.ThrowIfNull(text);
        Subject = text;
        OffersSameKind = kind != TextField.KindTag;
        HeightHint = SchematicStrings.Format(SchematicStrings.TextStyleHeightDefault, Format(defaultHeightMm));
        var style = own?.Style ?? TextStyle.Empty;
        _opened = style;
        _openedRotation = own?.Rotation ?? Rotation.R0;
        _heightText = style.HeightMm is { } height ? Format(height) : string.Empty;
        _fontIndex = style.Font is { } font && TextFonts.All.Contains(font) ? TextFonts.All.ToList().IndexOf(font) + 1 : 0;
        _color = style.Color;
        _bold = style.Bold;
        _italic = style.Italic;
        _rotationIndex = Array.IndexOf(Rotations, own?.Rotation ?? Rotation.R0);
        Colors =
        [
            new TextColorChoice(null, Brushes.Transparent, SchematicStrings.TextStyleColorDefault, new RelayCommand(() => Color = null)),
            .. TextColors.Palette.Select(c => new TextColorChoice(c.Rgb, BrushOf(c.Rgb), c.Code, new RelayCommand(() => Color = c.Rgb))),
        ];
    }

    public string Subject { get; }

    public string HeightHint { get; }

    public bool OffersSameKind { get; }

    public IReadOnlyList<string> Heights { get; } = [.. TextStyle.Heights.Select(Format)];

    public IReadOnlyList<string> Fonts { get; } = [SchematicStrings.TextStyleDefaultChoice, .. TextFonts.All];

    public IReadOnlyList<string> RotationNames { get; } = [.. Rotations.Select(r => string.Create(CultureInfo.InvariantCulture, $"{(int)r * 90}°"))];

    public IReadOnlyList<TextColorChoice> Colors { get; }

    /// <summary>The colour shown beside the palette: the one picked, or none.</summary>
    public IBrush ColorBrush => Color is { } rgb ? BrushOf(rgb) : Brushes.Transparent;

    /// <summary>What was accepted - the members changed from what the dialog opened with, and whether every text of the kind
    /// takes them; null until <see cref="Accept"/> succeeds (or when cancelled).</summary>
    public (SymbolTextEdit Edit, bool SameKind)? Result { get; private set; }

    /// <summary>Raised by a successful <see cref="Accept"/>; the dialog closes on it.</summary>
    public event EventHandler? Accepted;

    [RelayCommand]
    private void PickHeight(string height) => HeightText = height;

    [RelayCommand]
    private void Accept()
    {
        double? height = null;
        if (HeightText.Trim().Length > 0)
        {
            if (!double.TryParse(HeightText.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var typed)
                || typed < TextStyle.MinHeightMm || typed > TextStyle.MaxHeightMm)
            {
                Error = SchematicStrings.Format(SchematicStrings.TextStyleBadHeight, HeightText.Trim(), Format(TextStyle.MinHeightMm), Format(TextStyle.MaxHeightMm));
                return;
            }

            height = typed;
        }

        var style = new TextStyle
        {
            HeightMm = height,
            Font = FontIndex > 0 ? TextFonts.All[FontIndex - 1] : null,
            Color = Color,
            Bold = Bold,
            Italic = Italic,
        };
        var rotation = Rotations[Math.Clamp(RotationIndex, 0, Rotations.Length - 1)];
        var changed = SymbolTextMembers.None;
        changed |= style.HeightMm != _opened.HeightMm ? SymbolTextMembers.Height : 0;
        changed |= style.Font != _opened.Font ? SymbolTextMembers.Font : 0;
        changed |= style.Color != _opened.Color ? SymbolTextMembers.Color : 0;
        changed |= style.Bold != _opened.Bold ? SymbolTextMembers.Bold : 0;
        changed |= style.Italic != _opened.Italic ? SymbolTextMembers.Italic : 0;
        changed |= rotation != _openedRotation ? SymbolTextMembers.Rotation : 0;
        Result = (new SymbolTextEdit(style, rotation, changed), OffersSameKind && SameKind);
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    private static string Format(double mm) => mm.ToString("0.##", CultureInfo.InvariantCulture);

    private static SolidColorBrush BrushOf(uint rgb) => new(Avalonia.Media.Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}
