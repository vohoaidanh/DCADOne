// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The lines of an Output tab (SH-12). Keeps the newest in view, only while on screen: switching tabs creates
/// the view again over the same log, and a list inside the collapsed panel cannot scroll until the panel opens.</summary>
public sealed partial class OutputLinesView : UserControl
{
    private OutputLogViewModel? _following;
    private bool _scrollWhenShown;

    public OutputLinesView()
    {
        InitializeComponent();
        LayoutUpdated += (_, _) =>
        {
            if (_scrollWhenShown && IsEffectivelyVisible)
            {
                _scrollWhenShown = false;
                ShowNewest();
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (VisualRoot is not null)
        {
            Follow(DataContext as OutputLogViewModel);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as OutputLogViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    private void Follow(OutputLogViewModel? log)
    {
        if (ReferenceEquals(_following, log))
        {
            return;
        }

        if (_following is { } previous)
        {
            previous.Lines.CollectionChanged -= OnLinesChanged;
        }

        _following = log;
        if (log is not null)
        {
            log.Lines.CollectionChanged += OnLinesChanged;
            ShowNewest(); // posted: the list has no layout yet
        }
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e) => ShowNewest();

    private void ShowNewest() => Dispatcher.UIThread.Post(
        () =>
        {
            if (_following is not { Lines.Count: > 0 } log)
            {
                return;
            }

            if (IsEffectivelyVisible)
            {
                LinesList.ScrollIntoView(log.Lines.Count - 1);
            }
            else
            {
                _scrollWhenShown = true;
            }
        },
        DispatcherPriority.Loaded);
}
