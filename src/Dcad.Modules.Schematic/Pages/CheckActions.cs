// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>The checks of the Check tab: they open a table with a filter, or select and show what they find. A part of <see cref="SchematicPages"/>.</summary>
public sealed class CheckActions
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal CheckActions(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    /// <summary>SR-CHECK-02: Enable / disable rules and view active rules.</summary>
    public void ShowRules()
    {
        _host.RunCommand("DRC");
        _host.Report(SchematicStrings.Said("DRCRULES", SchematicStrings.MsgDrcRules), MessageSeverity.Info);
    }

    /// <summary>SR-CHECK-04: Filter the Design tab to devices with open pins.</summary>
    public void FilterOpenPins()
    {
        _pages.FilterDesign(DesignFilter.OpenPins);
    }

    /// <summary>SR-CHECK-05: Filter the Design tab to devices with no symbol.</summary>
    public void FilterUnplaced()
    {
        _pages.FilterDesign(DesignFilter.NotPlaced);
    }

    /// <summary>SR-CHECK-11 (SF-07): selects every device that has no part yet (drawn symbol first, or temporary).</summary>
    public void SelectGenericParts()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var document = store.Current;
        var generic = document.Devices.Values
            .Where(DeviceParts.LacksPart)
            .Select(d => d.Id)
            .ToImmutableHashSet();
        if (generic.IsEmpty)
        {
            _host.Report(SchematicStrings.GenericPartsNone, MessageSeverity.Info);
            return;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = generic });
        _host.Report(SchematicStrings.Format(SchematicStrings.GenericPartsSelected, generic.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)), MessageSeverity.Info);
    }

    /// <summary>SR-CHECK-06: Finds dangling off-sheet arrows whose other end is not drawn.</summary>
    public void FindDanglingOffSheet()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var xrefs = CrossReferenceCache.For(doc, catalog);

        var dangling = new List<(SheetId SheetId, WireGraphic Graphic, Point2 Position)>();
        foreach (var xref in xrefs.OffSheetReferences)
        {
            if (xref.Target is null)
            {
                if (doc.Sheets.TryGetValue(xref.Sheet, out var sheet) &&
                    sheet.WireGraphics.TryGetValue(xref.Graphic, out var g))
                {
                    var pos = (xref.AtStart ? g.Start : g.End) is OffSheetAnchor off ? off.Position : default;
                    dangling.Add((sheet.Id, g, pos));
                }
            }
        }

        if (dangling.Count == 0)
        {
            _host.Report(SchematicStrings.Said("DANGLING", SchematicStrings.MsgNoDangling), MessageSeverity.Info);
            return;
        }

        _host.Report(SchematicStrings.Said("DANGLING", SchematicStrings.MsgDanglingFound, dangling.Count), MessageSeverity.Warning);
        var first = dangling[0];
        _pages.Navigation.NavigateTo(first.SheetId, first.Position, EntityRef.Of(first.Graphic.Id));
    }
}
