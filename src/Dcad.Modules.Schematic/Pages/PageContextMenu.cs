// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One item of a page's context menu: what it shows, its key or alias, and the command line it runs.</summary>
public sealed record PageMenuEntry(string Label, string? Keys, string CommandLine, bool IsSeparatorBefore = false);

/// <summary>
/// The page's context menu (docs/ui SH-28), built from the page's own selection (what ROTATE / DELETE act on, not the
/// shared one, which may hold another page's symbols or grid-selected devices). Every item runs a typed command through
/// <see cref="IUiHost.RunCommand"/>, the same command objects as the command line.
/// </summary>
public static class PageContextMenu
{
    private static CompositeFormat RepeatFormat => CompositeFormat.Parse(SchematicStrings.ContextRepeat);

    public static IReadOnlyList<PageMenuEntry> Entries(IUiHost host, SheetEditorViewModel? page)
    {
        ArgumentNullException.ThrowIfNull(host);
        var entries = new List<PageMenuEntry>();
        if (page is null || page.State.Selected.Count == 0)
        {
            if (host.LastCommand is { } last)
            {
                entries.Add(new PageMenuEntry(string.Format(CultureInfo.CurrentCulture, RepeatFormat, last), "Enter", last));
            }

            if (SchematicPages.For(host).Clipboard is not null)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextPaste, "Ctrl+V", "PASTE"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextPasteMultiple + "…", null, "PASTEMULTIPLE ?"));
            }

            // SC-CTX-01.
            entries.Add(new PageMenuEntry(SchematicStrings.ContextPlaceDevice, PageCommands.FirstAliases.GetValueOrDefault("PLACEDEVICE"), "PLACEDEVICE"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextNewDevice, "ND", "NEWDEVICE"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextText, PageCommands.FirstAliases.GetValueOrDefault("TEXT"), "TEXT"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextFit, "Ctrl+8", "ZOOM E"));

            // CR-36 a: the page and its frame - its values, another frame, the frame's design (the Library's editor, by command name).
            entries.Add(new PageMenuEntry(SchematicStrings.ContextPageProperties, null, "PAGEPROPERTIES", IsSeparatorBefore: true));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextChangePlotFrame, null, "PLOTFRAME"));
            if (page?.Sheet is { } sheet && host.Store?.Current.PlotFrames.ContainsKey(sheet.PlotFrameId) == true)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextDesignPlotFrame, null, "EDITPLOTFRAME " + sheet.PlotFrameId));
            }

            return entries;
        }

        if (page.SelectedSymbols.Count > 0)
        {
            // SC-CTX-02 (entries of later steps - Variant, Lock, Show all locations, ... - arrive with them).
            if (page.SelectedBox is not null)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextChooseChannels + "…", null, "CHANNELBOX")); // CR-50: first, it is what a box is for
            }

            entries.Add(new PageMenuEntry(SchematicStrings.ContextCopy, "Ctrl+C", "COPY", IsSeparatorBefore: page.SelectedBox is not null));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextCut, "Ctrl+X", "CUT"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextMove, PageCommands.FirstAliases.GetValueOrDefault("MOVE"), "MOVE"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextRotate, PageCommands.FirstAliases.GetValueOrDefault("ROTATE"), "ROTATE"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextMirror, PageCommands.FirstAliases.GetValueOrDefault("MIRROR"), "MIRROR"));
            if (page.SelectedBox is null && SchematicPages.For(host).Placing.ChannelsSelected(page) is not null)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextGatherBox + "…", null, "CHANNELBOX", IsSeparatorBefore: true));
            }

            if (page.SelectedSymbols.Count == 1)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextAssignPart + "…", null, "CHANGEPART"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextJoinToDevice + "…", "JN", "JOIN"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextShowAllLocations + "…", null, "SHOWLOCATIONS"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextGoToRelated, null, "GOTORELATED"));
            }

            if (page.ContextPoint is { } onText && page.SymbolTextAt(onText) is not null)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextTextStyle + "…", null, "TEXTSTYLE"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextTurnText, null, "TURNTEXT"));
                entries.Add(new PageMenuEntry(SchematicStrings.ContextHideText, null, "HIDETEXT"));
            }

            entries.Add(new PageMenuEntry(SchematicStrings.ContextResetTexts, null, "RESETTEXTS"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextSelectDevice, null, "SELECTDEVICE", IsSeparatorBefore: true));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextSelectPart, null, "SELECTSAME"));
            if (page.SelectedSymbols.Count > 1)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextAlign + "…", PageCommands.FirstAliases.GetValueOrDefault("ALIGN"), "ALIGN"));
            }

            entries.Add(page.SelectionIsLocked
                ? new PageMenuEntry(SchematicStrings.ContextUnlock, null, "UNLOCK")
                : new PageMenuEntry(SchematicStrings.ContextLock, null, "LOCK"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextDeleteDevice, "Shift+Del", "DELETEDEVICE"));
        }

        var selectedGraphicIds = page.SelectedWireGraphics.ToHashSet();
        var selectedWireIds = page.SelectedWires.ToHashSet();
        var hasOffSheet = page.Sheet?.WireGraphics.Values.Any(g =>
            (selectedWireIds.Contains(g.WireId) || selectedGraphicIds.Contains(g.Id))
            && (g.Start is OffSheetAnchor || g.End is OffSheetAnchor)) == true;

        if (hasOffSheet)
        {
            entries.Add(new PageMenuEntry(SchematicStrings.ContextRotate, PageCommands.FirstAliases.GetValueOrDefault("ROTATE"), "ROTATE"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextMirror, PageCommands.FirstAliases.GetValueOrDefault("MIRROR"), "MIRROR"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextGoToOtherEnd, null, "GOTOOTHEREND"));
        }

        if (page.SelectedWires.Count > 0)
        {
            entries.Add(new PageMenuEntry(SchematicStrings.ContextHighlightNet, null, "HIGHLIGHTNET"));
            if (page.SelectedWires.Count == 1)
            {
                entries.Add(new PageMenuEntry(SchematicStrings.ContextInsertSplice, "SP", "SPLICE"));
            }

            if (page.ContextPoint is { } at)
            {
                if (page.HasWireCornerAt(at))
                {
                    entries.Add(new PageMenuEntry(SchematicStrings.ContextRemoveBend, null, "REMOVEBEND"));
                }
                else if (page.HasWireAt(at))
                {
                    entries.Add(new PageMenuEntry(SchematicStrings.ContextAddBend, null, "ADDBEND"));
                }
            }

            entries.Add(new PageMenuEntry(SchematicStrings.ContextResetRouting, "Ctrl+K", "RESETROUTING"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextSignalName + "…", null, "SIGNALNAME"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextTwist, null, "TWIST"));
            entries.Add(new PageMenuEntry(SchematicStrings.ContextApplyToNet, null, "APPLYTONET"));
        }

        entries.Add(new PageMenuEntry(SchematicStrings.ContextProperties + "…", "Ctrl+E", "PROPERTIES", IsSeparatorBefore: entries.Count > 0));
        entries.Add(new PageMenuEntry(SchematicStrings.ContextDelete, "Del", "DELETE"));
        return entries;
    }
}
