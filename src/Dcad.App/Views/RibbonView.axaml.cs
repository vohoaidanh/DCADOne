// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The ribbon (SH-05): tab row with an optional leading element (the File button) and the groups of the
/// selected tab. Double-clicking a tab collapses / expands the body.</summary>
public sealed partial class RibbonView : UserControl
{
    public static readonly StyledProperty<object?> LeadingProperty =
        AvaloniaProperty.Register<RibbonView, object?>(nameof(Leading));

    private RibbonViewModel? _ribbon;

    public RibbonView()
    {
        InitializeComponent();
        Body.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 0.5)
            {
                FitSoon();
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_ribbon is not null)
        {
            _ribbon.PropertyChanged -= OnRibbonChanged;
        }

        _ribbon = DataContext as RibbonViewModel;
        if (_ribbon is not null)
        {
            _ribbon.PropertyChanged += OnRibbonChanged;
        }
    }

    private void OnRibbonChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RibbonViewModel.SelectedTab))
        {
            FitSoon();
        }
    }

    private void FitSoon() => Dispatcher.UIThread.Post(Fit, DispatcherPriority.Loaded); // the groups of the tab are made by then

    /// <summary>CR-55: every item stays in reach on a narrow window - group by group from the last, the small items lose their names until
    /// the tab fits.</summary>
    private void Fit()
    {
        var groups = GroupsHost.GetRealizedContainers().ToList();
        foreach (var group in groups)
        {
            group.Classes.Remove("compact");
        }

        for (var i = groups.Count - 1; i >= 0 && Wanted() > Body.Bounds.Width + 0.5; i--)
        {
            groups[i].Classes.Add("compact");
        }

        double Wanted()
        {
            GroupsHost.UpdateLayout();
            return groups.Sum(g => g.DesiredSize.Width);
        }
    }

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
