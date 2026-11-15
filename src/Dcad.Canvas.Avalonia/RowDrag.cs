// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// A drag of a list row as text (SY-18, D-100): a left press on a row that moves past a threshold starts a drag of the
/// row's text; a row whose text is null is not dragged. Shared by every module's lists, so a row dragged from the
/// Devices tree and a card dragged from the Library page reach a page the same way (the text is
/// <c>Dcad.Sdk.Ui.PlacementText</c>).
/// </summary>
public static class RowDrag
{
    private const double ThresholdPixels = 16;

    /// <summary>The row an event hit; null off the rows (a scrollbar, the empty area), whatever is selected.</summary>
    public static T? RowAt<T>(RoutedEventArgs e)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(e);
        return (e.Source as StyledElement)?.DataContext as T;
    }

    /// <summary>Starts drags of the rows of <paramref name="list"/>; a failed drag goes to <paramref name="failed"/>, a row
    /// some target took (the drop was not refused or cancelled) to <paramref name="dropped"/>.</summary>
    public static void Attach<T>(Control list, Func<T, string?> textOf, Action<Exception> failed, Action<T>? dropped = null)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(textOf);
        ArgumentNullException.ThrowIfNull(failed);
        PointerPressedEventArgs? pressed = null;
        var from = default(Point);
        var row = default(T);
        list.AddHandler(
            InputElement.PointerPressedEvent,
            (_, e) =>
            {
                row = e.GetCurrentPoint(list).Properties.IsLeftButtonPressed ? RowAt<T>(e) : null;
                pressed = row is null ? null : e;
                from = e.GetPosition(list);
            },
            RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerReleasedEvent, (_, _) => pressed = null, RoutingStrategies.Tunnel);
        list.AddHandler(
            InputElement.PointerMovedEvent,
            (_, e) =>
            {
                if (pressed is not { } press || row is null)
                {
                    return;
                }

                if (!e.GetCurrentPoint(list).Properties.IsLeftButtonPressed)
                {
                    pressed = null; // the release went elsewhere (a window took the pointer)
                    return;
                }

                var now = e.GetPosition(list);
                if (Math.Abs(now.X - from.X) + Math.Abs(now.Y - from.Y) >= ThresholdPixels)
                {
                    pressed = null;
                    if (textOf(row) is { } text)
                    {
                        var taken = row;
                        _ = StartAsync(press, text, failed, dropped is null ? null : () => dropped(taken));
                    }
                }
            },
            RoutingStrategies.Tunnel);
    }

    /// <summary>Never throws: nothing awaits it, and an exception out of a drag would end the application.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "A failed drag is reported, not worth failing the application for.")]
    private static async Task StartAsync(PointerPressedEventArgs press, string text, Action<Exception> failed, Action? dropped)
    {
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(text));
            var effect = await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Copy);
            if (effect != DragDropEffects.None)
            {
                dropped?.Invoke();
            }
        }
        catch (Exception e)
        {
            failed(e);
        }
    }
}
