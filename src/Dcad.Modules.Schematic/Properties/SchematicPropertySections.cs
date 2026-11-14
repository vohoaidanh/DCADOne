// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>
/// The Schematic module's sections of the Properties column (D-72, CR-12): Device, Symbol, Wire (with splices and
/// off-sheet arrows) and Page (texts, labels, graphics, the page itself), with the selection's header, the symbol
/// preview and Change part. The shell only lays them out and runs the edits.
/// </summary>
public sealed class SchematicPropertySections : IPropertySectionContribution
{
    public const string SectionsId = "schematic.properties";

    public string Id => SectionsId;

    public int Order => 100;

    public PropertyContent? Create(PropertyContext context) => new SchematicPropertyBuilder(context).Build();

    /// <summary>"3 symbols, 2 wires" when several things are selected (SC-PROP-09); null for one or none.</summary>
    public static string? SummaryOf(IEnumerable<EntityRef> selection) => SchematicPropertyBuilder.SummaryOf(selection);

    /// <summary>The selection holds more than one kind of thing (SC-PROP-09).</summary>
    public static bool IsMixed(IEnumerable<EntityRef> selection) => SchematicPropertyBuilder.IsMixed(selection);
}
