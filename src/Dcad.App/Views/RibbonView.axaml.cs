// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The ribbon (SH-05): tab row with an optional leading element (the File button) and the groups of the
/// selected tab. Double-clicking a tab collapses / expands the body.</summary>
public sealed partial class RibbonView : UserControl
{
    public static readonly StyledProperty<object?> LeadingProperty =
        AvaloniaProperty.Register<RibbonView, object?>(nameof(Leading));

    public RibbonView() => InitializeComponent();

    /// <summary>Shown at the start of the tab row (the File button).</summary>
    public object? Leading
    {
        get => GetValue(LeadingProperty);
        set => SetValue(LeadingProperty, value);
    }

    private void OnTabDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is RibbonViewModel ribbon)
        {
            ribbon.ToggleCollapsedCommand.Execute(null);
        }
    }
}
