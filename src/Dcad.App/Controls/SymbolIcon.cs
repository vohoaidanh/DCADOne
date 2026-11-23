// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;

namespace Dcad.App.Controls;

/// <summary>
/// An icon (SH-22) drawn from <see cref="IconData"/>, scaled from the icon's own square to <see cref="Size"/>
/// device-independent pixels (crisp at any DPI, SH-23). CR-27 (D-112): dcad's command icons are layers painted by role -
/// ink in the inherited foreground, the colours from the theme's <c>ShIcon&lt;Role&gt;Brush</c> resources; the shell's
/// chrome icons (Material Symbols) are one ink layer. A disabled icon is drawn in its foreground only, so it greys out
/// with its button. An unknown <see cref="Kind"/> draws nothing but keeps its size, so a missing icon never shifts the
/// layout.
/// </summary>
public sealed class SymbolIcon : Control
{
    public static readonly StyledProperty<string?> KindProperty =
        AvaloniaProperty.Register<SymbolIcon, string?>(nameof(Kind));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<SymbolIcon, double>(nameof(Size), 20);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<SymbolIcon>();

    private Geometry?[]? _geometries;
    private IconGeometry? _source;

    static SymbolIcon()
    {
        AffectsRender<SymbolIcon>(KindProperty, ForegroundProperty, SizeProperty);
        AffectsMeasure<SymbolIcon>(SizeProperty);
    }

    /// <summary>The icon name (a dcad icon, e.g. <c>wire</c>, or a Material Symbols name for the chrome, e.g. <c>close</c>).</summary>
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
            _geometries = null;
            _source = Kind is { } kind ? IconData.Paths.GetValueOrDefault(kind) : null;
        }
        else if (change.Property == IsEffectivelyEnabledProperty || change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (_source is null || Foreground is not { } ink)
        {
            return;
        }

        var layers = _source.Layers;
        _geometries ??= new Geometry?[layers.Count];
        var scale = Size / _source.Size;
        var transform = Matrix.CreateTranslation(-_source.MinX, -_source.MinY) * Matrix.CreateScale(scale, scale);
        var coloured = IsEffectivelyEnabled;
        using (context.PushTransform(transform))
        {
            for (var i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                var geometry = _geometries[i] ??= StreamGeometry.Parse(layer.PathData);
                var fill = layer.Fill is { } f ? BrushOf(f, ink, coloured) : null;
                var pen = layer.Stroke is { } s && layer.Width > 0
                    ? new Pen(BrushOf(s, ink, coloured), layer.Width,
                        layer.Dash is { Count: > 0 } dash ? new DashStyle(dash.Select(d => d / layer.Width), 0) : null,
                        layer.RoundCap ? PenLineCap.Round : PenLineCap.Flat,
                        layer.RoundJoin ? PenLineJoin.Round : PenLineJoin.Miter)
                    : null;
                if (layer.Opacity < 1)
                {
                    using (context.PushOpacity(layer.Opacity))
                    {
                        context.DrawGeometry(fill, pen, geometry);
                    }
                }
                else
                {
                    context.DrawGeometry(fill, pen, geometry);
                }
            }
        }
    }

    /// <summary>A role's brush: ink is the foreground; a disabled icon draws every colour in it (paper stays paper).</summary>
    private IBrush BrushOf(IconRole role, IBrush ink, bool coloured)
    {
        if (role == IconRole.Ink || (!coloured && role is not (IconRole.Paper or IconRole.White)))
        {
            return ink;
        }

        return this.TryFindResource($"ShIcon{role}Brush", ActualThemeVariant, out var found) && found is IBrush brush ? brush : ink;
    }
}
