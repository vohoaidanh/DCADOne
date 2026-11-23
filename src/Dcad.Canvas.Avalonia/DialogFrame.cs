// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// CR-26 (D-111): the frame of every dialog - a title with an optional detail line, an optional page list on the left
/// (<see cref="Navigation"/>), the body (<see cref="ContentControl.Content"/>), and a footer with an error line and the
/// buttons (<see cref="Footer"/>). It has no look of its own: the application's control theme draws it (the shell's
/// <c>Styles/DialogTheme.axaml</c>), so how every dialog looks changes in that one file. A dialog never lays out its own
/// header, footer or margins.
/// </summary>
public class DialogFrame : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<DialogFrame, string?>(nameof(Title));

    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<DialogFrame, string?>(nameof(Detail));

    public static readonly StyledProperty<string?> ErrorProperty =
        AvaloniaProperty.Register<DialogFrame, string?>(nameof(Error));

    public static readonly StyledProperty<object?> NavigationProperty =
        AvaloniaProperty.Register<DialogFrame, object?>(nameof(Navigation));

    public static readonly StyledProperty<object?> FooterProperty =
        AvaloniaProperty.Register<DialogFrame, object?>(nameof(Footer));

    /// <summary>The leading part of the footer (a Reset button, a hint), on the side opposite the buttons.</summary>
    public static readonly StyledProperty<object?> FooterStartProperty =
        AvaloniaProperty.Register<DialogFrame, object?>(nameof(FooterStart));

    /// <summary>The body scrolls (forms, lists of fields); off for a body that holds its own list or grid.</summary>
    public static readonly StyledProperty<bool> ScrollsProperty =
        AvaloniaProperty.Register<DialogFrame, bool>(nameof(Scrolls), true);

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public string? Error
    {
        get => GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    public object? Navigation
    {
        get => GetValue(NavigationProperty);
        set => SetValue(NavigationProperty, value);
    }

    public object? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public object? FooterStart
    {
        get => GetValue(FooterStartProperty);
        set => SetValue(FooterStartProperty, value);
    }

    public bool Scrolls
    {
        get => GetValue(ScrollsProperty);
        set => SetValue(ScrollsProperty, value);
    }
}
