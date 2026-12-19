// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Ribbon;

/// <summary>
/// The Schematic workspace's ribbon (SH-05, REP-12): the specified layout (<see cref="SchematicRibbonLayout"/>,
/// generated from docs/ui/schematic) with the items that already work bound to the typed command they run - the same
/// path as typing it - or to a drawing aid's state. Every other item stays disabled and names the plan step that
/// brings it; a step that delivers an item adds its binding here.
/// </summary>
public sealed class SchematicRibbon : IRibbonContribution
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Schematic.Resources.SchematicRibbon", typeof(SchematicRibbon).Assembly);

    /// <summary>Item id → the command line it runs.</summary>
    public static IReadOnlyDictionary<string, string> Commands { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Home
        ["SR-HOME-01"] = "PASTE",
        ["SR-HOME-02"] = "CUT",
        ["SR-HOME-03"] = "COPY",
        ["SR-HOME-04"] = "DUPLICATE",
        ["SR-HOME-05"] = "SELECT",
        ["SR-HOME-06"] = "SELECTALL",
        ["SR-HOME-07"] = "SELECTSAME",
        ["SR-HOME-09"] = "MOVE",
        ["SR-HOME-10"] = "ROTATE",
        ["SR-HOME-11"] = "MIRROR",
        ["SR-HOME-12"] = "ALIGN",
        ["SR-HOME-13"] = "DELETE",
        ["SR-HOME-14"] = "PROPERTIES",
        ["SR-HOME-15"] = "MATCHPROP",
        ["SR-HOME-16"] = "FIND",

        // Insert
        ["SR-INS-01"] = "PLACEDEVICE",
        ["SR-INS-02"] = "NEWDEVICE",
        ["SR-INS-03"] = "PLACEAGAIN",
        ["SR-INS-04"] = "PLACEPART", // CR-37: the Insert dialog on its Part tab, as P
        ["SR-INS-05"] = "WIRE",
        ["SR-INS-06"] = "SPLICE",
        ["SR-INS-07"] = "GROUND",
        ["SR-INS-08"] = "OFFSHEET",
        ["SR-INS-09"] = "LABEL",
        ["SR-INS-10"] = "TEXT",
        ["SR-INS-11"] = "LINE",
        ["SR-INS-12"] = "RECTANGLE",
        ["SR-INS-13"] = "ELLIPSE",
        ["SR-INS-14"] = "POLYLINE",
        ["SR-INS-16"] = "NEWSHEET",

        // Wiring
        ["SR-WIRE-01"] = "WIRE",
        ["SR-WIRE-02"] = "OFFSHEET",
        ["SR-WIRE-03"] = "PICKPIN",
        ["SR-WIRE-07"] = "RESETROUTING",
        ["SR-WIRE-08"] = "SELECT",
        ["SR-WIRE-09"] = "ADDBEND",
        ["SR-WIRE-10"] = "HIGHLIGHTNET",
        ["SR-WIRE-11"] = "LABEL",
        ["SR-WIRE-12"] = "NETPINS",
        ["SR-WIRE-13"] = "APPLYTONET",
        ["SR-WIRE-14"] = "TWIST",
        ["SR-WIRE-17"] = "RENUMBER",
        ["SR-WIRE-18"] = "LOCKNUMBERS",
        ["SR-WT-04"] = "RESETROUTING",
        ["SR-WT-05"] = "ADDBEND",
        ["SR-WT-06"] = "SELECT",
        ["SR-WT-07"] = "SPLICE",
        ["SR-WT-08"] = "HIGHLIGHTNET",
        ["SR-WT-09"] = "GOTOOTHEREND",

        // Page (NEXTPAGE / PREVPAGE run beside a waiting command)
        ["SR-PAGE-01"] = "NEWSHEET",
        ["SR-PAGE-02"] = "DUPSHEET",
        ["SR-PAGE-03"] = "DELETEPAGE",
        ["SR-PAGE-04"] = "RENUMBERPAGES",
        ["SR-PAGE-05"] = "PREVPAGE",
        ["SR-PAGE-06"] = "NEXTPAGE",
        ["SR-PAGE-07"] = "GOTOPAGE",
        ["SR-PAGE-08"] = "PAGEPROPERTIES",
        ["SR-PAGE-10"] = "PAGEPROPERTIES",
        ["SR-PAGE-11"] = "NEWCOVER",
        ["SR-PAGE-12"] = "NEWCONTENTS",
        ["SR-PAGE-13"] = "NEWDEVICELIST",

        // Devices
        ["SR-DEV-01"] = "DEVICEPROPERTIES",
        ["SR-DEV-02"] = "RENAMETAG",
        ["SR-DEV-03"] = "CHANGEPART",
        ["SR-DEV-04"] = "DUPLICATEDEVICE",
        ["SR-DEV-05"] = "SHOWLOCATIONS",
        ["SR-DEV-06"] = "SHOWINDESIGN",
        ["SR-DEV-07"] = "GOTORELATED",
        ["SR-DEV-08"] = "DEVICES",
        ["SR-DEV-09"] = "WIRES",
        ["SR-DEV-10"] = "PINOUT",
        ["SR-DEV-11"] = "IOLIST",
        ["SR-DEV-12"] = "NETWORKS",
        ["SR-DEV-13"] = "LOCATIONS",
        ["SR-DEV-14"] = "COLORTABLE",
        ["SR-DEV-15"] = "PROJECTPROPERTIES",
        ["SR-DEV-16"] = "UPDATEPARTS",
        ["SR-DEV-17"] = "PROMOTE",
        ["SR-DEV-18"] = "RETAG",

        // Check
        ["SR-CHECK-01"] = "DRC",
        ["SR-CHECK-02"] = "DRCRULES",
        ["SR-CHECK-04"] = "OPENPINS",
        ["SR-CHECK-05"] = "UNPLACED",
        ["SR-CHECK-06"] = "DANGLINGOFFSHEET",
        ["SR-CHECK-07"] = "DEVICES",
        ["SR-CHECK-08"] = "WIRES",
        ["SR-CHECK-09"] = "BOM",
        ["SR-CHECK-10"] = "EXPORTTABLES",

        // Output (RP-09): the shell's EXPORTPDF / PRINT / EXPORTTABLES by name, the module's BOM / RENUMBER
        ["SR-OUT-01"] = "EXPORTPDF",
        ["SR-OUT-02"] = "PRINT",
        ["SR-OUT-03"] = "EXPORTTABLES",
        ["SR-OUT-04"] = "BOM",
        ["SR-OUT-05"] = "RENUMBER",
        ["SR-OUT-06"] = "RELEASE",
        ["SR-CHECK-11"] = "GENERICPARTS",
        ["SR-LIB-01"] = "LIBRARY",
        ["SR-LIB-02"] = "NEWPART",
        ["SR-LIB-03"] = "NEWSYMBOL",
        ["SR-LIB-04"] = "NEWCONNECTOR",
        ["SR-LIB-07"] = "EDITPART",
        ["SR-LIB-08"] = "PURGEPARTS",
        ["SR-LIB-09"] = "UPDATEPARTS",
        ["SR-LIB-10"] = "PROMOTE",
        ["SR-LIB-11"] = "LIBEXPORT",
        ["SR-LIB-12"] = "LIBIMPORT",
        ["SR-LIB-05"] = "LIBSOURCES",
        ["SR-LIB-13"] = "PLOTFRAMES",
        ["SR-LIB-14"] = "PARTS",
        ["SR-LIB-15"] = "PRODUCTGROUPS",
        ["SR-LIB-16"] = "FUNCTIONTYPES",
        ["SR-LIB-06"] = "LIBRELOAD",

        // View
        ["SR-VIEW-01"] = "ZOOM P",
        ["SR-VIEW-02"] = "ZOOM E",
        ["SR-VIEW-03"] = "ZOOM S",
        ["SR-VIEW-04"] = "ZOOM W",
        ["SR-VIEW-05"] = "ZOOM 1",
        ["SR-VIEW-06"] = "PINNUMBERS",
        ["SR-VIEW-07"] = "WIRENUMBERS",
        ["SR-VIEW-08"] = "WIRECOLOURS",
        ["SR-VIEW-09"] = "XREFS",
        ["SR-VIEW-12"] = "SIGNALNAMES",

        // Symbol Tools (contextual)
        ["SR-SYM-01"] = "ROTATE",
        ["SR-SYM-02"] = "MIRROR",
        ["SR-SYM-03"] = "ALIGN",
        ["SR-SYM-04"] = "LOCKPOSITION",
        ["SR-SYM-07"] = "RESETTEXTS",
        ["SR-SYM-08"] = "PROPERTIES",
        ["SR-SYM-09"] = "SHOWLOCATIONS",
        ["SR-SYM-10"] = "GOTORELATED",

        // Text Tools (contextual)
        ["SR-TXT-01"] = "EDITTEXT",
        ["SR-TXT-04"] = "ROTATE",
        ["SR-TXT-05"] = "TEXTBOLD",
        ["SR-TXT-06"] = "TEXTFRAME",
    };

    /// <summary>Item id → the drawing aid it toggles (the host's states, as in the page's status fields).</summary>
    public static IReadOnlyDictionary<string, string> States { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["SR-HOME-17"] = "grid",
        ["SR-HOME-18"] = "snap",
        ["SR-HOME-19"] = "ortho",
        ["SR-VIEW-10"] = "showgrid",
        ["SR-CHECK-03"] = "showmarkers",
        ["SR-VIEW-11"] = "showmarkers",
    };

    public IReadOnlyList<RibbonTabSpec> Tabs { get; } =
        [.. SchematicRibbonLayout.Tabs.Concat(SchematicRibbonLayout.ContextTabs).Select(t => t.MapItems(Bind))];

    public IReadOnlyList<RibbonGroupAddition> GroupAdditions => [];

    public string? Label(string labelKey, CultureInfo culture) => RibbonLabels.Find(Resources, labelKey, culture);

    /// <summary>The wire-default combos (SR-WIRE-04…06) over the module's <see cref="Pages.WireDefaults"/>.</summary>
    public IRibbonChoices? Choices(string itemId, IUiHost host) => itemId switch
    {
        "SR-HOME-20" => new GridStepChoices(host),
        "SR-SYM-05" => new SymbolVariantChoices(host),
        "SR-WIRE-04" => new CsaChoices(host),
        "SR-WT-01" => new CsaChoices(host, ofSelection: true),
        "SR-WIRE-05" => new ColorChoices(host),
        "SR-WT-02" => new ColorChoices(host, ofSelection: true),
        "SR-WIRE-06" => new NumberChoices(host),
        "SR-WT-03" => new SelectedWireNumberChoices(host),
        "SR-HOME-08" => new SelectionFilterChoices(host),
        "SR-TXT-02" => new TextHeightChoices(host),
        "SR-TXT-03" => new TextAlignChoices(host),
        "SR-PAGE-09" => new PlotFrameChoices(host),
        _ => null,
    };

    /// <summary>The pressed look of the view switches, Lock position, Bold and Frame (D-104).</summary>
    public IRibbonToggle? Toggle(string itemId, IUiHost host) => itemId switch
    {
        "SR-VIEW-06" => new PageToggle(host, (_, d) => d?.Settings.Drawing.ShowPinNumbers == true),
        "SR-VIEW-07" => new PageToggle(host, (_, d) => d?.Settings.Drawing.ShowWireNumbers == true),
        "SR-VIEW-12" => new PageToggle(host, (_, d) => d?.Settings.Drawing.ShowSignalNames == true),
        "SR-VIEW-08" => new PageToggle(host, (_, d) => d?.Settings.Drawing.ShowWireColours == true),
        "SR-VIEW-09" => new PageToggle(host, (p, _) => p.ShowCrossReferences),
        "SR-SYM-04" => new PageToggle(host, (p, _) => p.Active?.SelectionIsLocked == true),
        "SR-TXT-05" => new PageToggle(host, (p, _) => PageToggle.AllTexts(p, t => t.Bold)),
        "SR-TXT-06" => new PageToggle(host, (p, _) => PageToggle.AllTexts(p, t => t.Framed)),
        _ => null,
    };

    private static RibbonItemSpec Bind(RibbonItemSpec item) =>
        item.Id == "SR-HOME-08" ? item with { Kind = RibbonItemKind.Combo } // a drop-down of check items (DP-G1)
        : Commands.TryGetValue(item.Id, out var command) ? item with { CommandName = command }
        : States.TryGetValue(item.Id, out var state) ? item with { State = state }
        : item;
}
