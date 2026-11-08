// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Dcad.Core;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>What a drag from a navigator carries onto a page (SY-18, SY-19): a device or a part, as text with a prefix.</summary>
public static class PlacementDrag
{
    private const string DevicePrefix = "dcad-device:";
    private const string PartPrefix = "dcad-part:";
    private const string SymbolPrefix = "dcad-symbol:";
    private const double ThresholdPixels = 16;

    public static string TextOf(DeviceId device) => DevicePrefix + device.Value;

    public static string TextOf(PartId part) => PartPrefix + part.Value;

    public static string TextOf(SymbolRef symbol) => SymbolPrefix + symbol.Value;

    /// <summary>Reads a drag's text; all null when it is not one of ours.</summary>
    public static (DeviceId? Device, PartId? Part, SymbolRef? Symbol) Read(string? text)
    {
        if (text is null)
        {
            return (null, null, null);
        }

        if (text.StartsWith(DevicePrefix, StringComparison.Ordinal) && Guid.TryParse(text[DevicePrefix.Length..], out var id))
        {
            return (new DeviceId(id), null, null);
        }

        if (text.StartsWith(PartPrefix, StringComparison.Ordinal) && PartId.TryParse(text[PartPrefix.Length..], out var part))
        {
            return (null, part, null);
        }

        if (text.StartsWith(SymbolPrefix, StringComparison.Ordinal) && SymbolRef.TryParse(text[SymbolPrefix.Length..], out var symbol))
        {
            return (null, null, symbol);
        }

        return (null, null, null);
    }

    /// <summary>The row an event hit; null off the rows (a scrollbar, the empty area), whatever is selected.</summary>
    public static T? RowAt<T>(RoutedEventArgs e)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(e);
        return (e.Source as StyledElement)?.DataContext as T;
    }

    /// <summary>A left press on a row of <paramref name="list"/> that moves starts a drag of that row; a failure goes to <paramref name="report"/>.</summary>
    public static void Attach<T>(Control list, Func<T, string> textOf, Action<string> report)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(textOf);
        ArgumentNullException.ThrowIfNull(report);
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
                    _ = StartAsync(press, textOf(row), report);
                }
            },
            RoutingStrategies.Tunnel);
    }

    /// <summary>Never throws: nothing awaits it, and an exception out of a drag would end the application.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "A failed drag is reported, not worth failing the application for.")]
    private static async Task StartAsync(PointerPressedEventArgs press, string text, Action<string> report)
    {
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(text));
            await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Copy);
        }
        catch (Exception e)
        {
            report(SchematicStrings.PlacementDragFailed.Replace("{0}", e.Message, StringComparison.Ordinal));
        }
    }
}
