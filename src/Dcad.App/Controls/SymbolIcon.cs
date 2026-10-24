// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Dcad.App.Controls;

/// <summary>
/// A monochrome Material Symbols icon (SH-22) drawn from <see cref="IconData"/> in the inherited foreground colour,
/// scaled from the icon's own square to <see cref="Size"/> device-independent pixels (crisp at any DPI, SH-23).
/// An unknown <see cref="Kind"/> draws nothing but keeps its size, so a missing icon never shifts the layout.
/// </summary>
public sealed class SymbolIcon : Control
{
    public static readonly StyledProperty<string?> KindProperty =
        AvaloniaProperty.Register<SymbolIcon, string?>(nameof(Kind));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<SymbolIcon, double>(nameof(Size), 20);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<SymbolIcon>();

    private Geometry? _geometry;
    private IconGeometry? _source;

    static SymbolIcon()
    {
        AffectsRender<SymbolIcon>(KindProperty, ForegroundProperty, SizeProperty);
        AffectsMeasure<SymbolIcon>(SizeProperty);
    }

    /// <summary>The icon name (Material Symbols name, e.g. <c>timeline</c>).</summary>
    public string? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
        {
            _geometry = null;
            _source = Kind is { } kind ? IconData.Paths.GetValueOrDefault(kind) : null;
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (_source is null || Foreground is null)
        {
            return;
        }

        _geometry ??= StreamGeometry.Parse(_source.PathData);
        var scale = Size / _source.Size;
        var transform = Matrix.CreateTranslation(-_source.MinX, -_source.MinY) * Matrix.CreateScale(scale, scale);
        using (context.PushTransform(transform))
        {
            context.DrawGeometry(Foreground, null, _geometry);
        }
    }
}
