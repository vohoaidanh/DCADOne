// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Variants;

namespace Dcad.Core.Validation;

/// <summary>
/// Single source of truth for the document invariants (docs/04-domain-model.md section 5 and extensions).
/// Commands are accepted only if they introduce no new error.
/// </summary>
public static class DocumentValidator
{
    private static readonly ConditionalWeakTable<ProjectDocument, CacheEntry> Cache = new();

    /// <summary>All invariant violations of <paramref name="document"/>, sorted by subject and code.</summary>
    public static IReadOnlyList<ValidationError> Validate(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        if (Cache.TryGetValue(document, out var entry) && ReferenceEquals(entry.Catalog, catalog.Revision))
        {
            return entry.Errors;
        }

        var revision = catalog.Revision;
        var errors = new Checker(document, catalog).Run();
        Cache.AddOrUpdate(document, new CacheEntry(revision, errors));
        return errors;
    }

    /// <summary>Errors of <paramref name="after"/> that did not already exist in <paramref name="before"/> (by code and subject).</summary>
    public static IReadOnlyList<ValidationError> IntroducedErrors(ProjectDocument before, ProjectDocument after, IPartCatalog catalog)
    {
        var afterErrors = Validate(after, catalog);
        if (afterErrors.Count == 0)
        {
            return [];
        }

        var existing = Validate(before, catalog).Select(e => (e.Code, e.Subject)).ToHashSet();
        return afterErrors.Where(e => !existing.Contains((e.Code, e.Subject))).ToList();
    }

    private sealed record CacheEntry(object Catalog, IReadOnlyList<ValidationError> Errors);

    private sealed class Checker(ProjectDocument doc, IPartCatalog catalog)
    {
        private readonly List<ValidationError> _errors = [];
        private readonly Dictionary<DeviceId, Part?> _parts = [];
        private readonly SymbolLookup _symbols = new(doc, catalog);
        private readonly HashSet<(DeviceId, string)> _placedFunctions = [];
        private readonly HashSet<SegmentId> _allSegments = [];

        public List<ValidationError> Run()
        {
            foreach (var topology in doc.Topologies.Values)
            {
                _allSegments.UnionWith(topology.Segments.Keys);
            }

            CheckProject();
            CheckLocalParts();
            CheckDevices();
            CheckWires();
            CheckCables();
            CheckNetworks();
            CheckSheets();
            CheckHarnesses();
            CheckExtensionFiles();
            return _errors
                .Distinct()
                .OrderBy(e => e.Subject, StringComparer.Ordinal)
                .ThenBy(e => e.Code, StringComparer.Ordinal)
                .ThenBy(e => e.Message, StringComparer.Ordinal)
                .ToList();
        }

        private void Add(string code, string message, string subject) => _errors.Add(new ValidationError(code, message, subject));

        private void Keys<TKey, TValue>(ValueDictionary<TKey, TValue> map, Func<TValue, TKey> id, string kind)
            where TKey : notnull
        {
            foreach (var (key, value) in map)
            {
                if (!EqualityComparer<TKey>.Default.Equals(key, id(value)))
                {
                    Add("ENTITY_KEY_MISMATCH", $"Key '{key}' does not match the {kind} id '{id(value)}'.", $"{kind}:{key}");
                }
            }
        }

        private void Duplicates<T>(IEnumerable<T> items, Func<T, string> key, Func<T, string> subject, string code, string what)
        {
            foreach (var group in items.GroupBy(i => key(i).Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1))
            {
                foreach (var item in group)
                {
                    Add(code, $"{what} '{group.Key}' is used more than once.", subject(item));
                }
            }
        }

        private void Variant(string? expression, string subject)
        {
            if (string.IsNullOrWhiteSpace(expression))
            {
                return;
            }

            if (!VariantExpression.TryParse(expression, out var parsed, out var error))
            {
                Add("VARIANT_INVALID", $"Invalid variant expression at {error!.Position}: {error.Message}", subject);
                return;
            }

            foreach (var code in parsed.ReferencedCodes.Where(c => !doc.Options.ContainsKey(c)))
            {
                Add("VARIANT_UNKNOWN_OPTION", $"Option '{code}' is not defined.", subject);
            }
        }

        private Part? PartOf(DeviceId id)
        {
            if (_parts.TryGetValue(id, out var cached))
            {
                return cached;
            }

            Part? part = null;
            if (doc.Devices.TryGetValue(id, out var device))
            {
                DeviceParts.TryMain(doc, catalog, device, out part);
            }

            _parts[id] = part;
            return part;
        }

        private bool PinExists(PinRef pin) =>
            doc.Devices.TryGetValue(pin.Device, out var device) && DevicePins.Has(doc, catalog, device, pin.Local);

        private bool HarnessExists(HarnessId? id) => id is null || doc.Harnesses.ContainsKey(id.Value);

        private void CheckProject()
        {
            if (string.IsNullOrWhiteSpace(doc.Meta.Name))
            {
                Add("PROJECT_NAME_EMPTY", "Project name is empty.", "project");
            }

            if (!DrawingSettings.IsValidTagFormat(doc.Settings.Drawing.TagFormat))
            {
                Add("SETTINGS_TAG_FORMAT_INVALID", $"Tag format '{doc.Settings.Drawing.TagFormat}' is not one of the supported formats.", "project");
            }

            if (!DrawingSettings.IsValidCrossReferenceFormat(doc.Settings.Drawing.CrossReferenceFormat))
            {
                Add("SETTINGS_XREF_FORMAT_INVALID", $"Cross-reference format '{doc.Settings.Drawing.CrossReferenceFormat}' is not one of the supported formats.", "project");
            }

            foreach (var (quantityId, unit) in doc.Settings.Units)
            {
                if (!Quantities.TryGet(quantityId, out var quantity) || !DisplayUnits.IsChoice(quantity, unit))
                {
                    Add("UNIT_UNKNOWN", $"'{unit}' is not a unit the project can show {quantityId} in.", "project"); // CR-24
                }
            }

            foreach (var (kind, style) in doc.Settings.Drawing.TextStyles)
            {
                if (!style.IsValid)
                {
                    Add("TEXT_HEIGHT_INVALID", $"The {kind} texts' height {style.HeightMm} is not {TextStyle.MinHeightMm}…{TextStyle.MaxHeightMm} mm.", "project");
                }
            }

            if (!GroundStyle.IsValid(doc.Settings.Drawing.GroundSymbol))
            {
                Add("SETTINGS_GROUND_SYMBOL_INVALID", $"Ground symbol '{doc.Settings.Drawing.GroundSymbol}' is not chassis, earth or signal.", "project");
            }

            if (!doc.PlotFrames.ContainsKey(doc.Settings.DefaultPlotFrameId))
            {
                Add("SETTINGS_PLOTFRAME_MISSING", $"Default plot frame '{doc.Settings.DefaultPlotFrameId}' does not exist.", "project");
            }

            Keys(doc.Locations, l => l.Code, "location");
            foreach (var location in doc.Locations.Values)
            {
                if (string.IsNullOrWhiteSpace(location.Code))
                {
                    Add("LOCATION_CODE_EMPTY", "Location code is empty.", $"location:{location.Code}");
                }

                if (!HarnessExists(location.HarnessId))
                {
                    Add("LOCATION_HARNESS_MISSING", $"Harness '{location.HarnessId}' does not exist.", $"location:{location.Code}");
                }
            }

            Keys(doc.ColorTable, c => c.Code, "color");
            foreach (var color in doc.ColorTable.Values)
            {
                if (string.IsNullOrWhiteSpace(color.Code))
                {
                    Add("COLOR_CODE_EMPTY", "Color code is empty.", $"color:{color.Code}");
                }

                if (color.Rgb > 0xFFFFFF)
                {
                    Add("COLOR_RGB_INVALID", "RGB value must be 0xRRGGBB.", $"color:{color.Code}");
                }
            }

            Keys(doc.PlotFrames, t => t.Id, "plot frame");
            foreach (var frame in doc.PlotFrames.Values)
            {
                foreach (var problem in FrameValidator.ValidateForLoad(frame))
                {
                    Add(problem.Code, problem.Message, $"frame:{frame.Id}");
                }
            }

            Keys(doc.Options, o => o.Code, "option");
            foreach (var option in doc.Options.Values.Where(o => !VariantExpression.IsValidCode(o.Code)))
            {
                Add("OPTION_CODE_INVALID", "Option codes use only letters, digits and '_'.", $"option:{option.Code}");
            }

            Keys(doc.Configurations, c => c.Name, "configuration");
            foreach (var configuration in doc.Configurations.Values)
            {
                foreach (var code in configuration.OptionCodes.Where(c => !doc.Options.ContainsKey(c)))
                {
                    Add("CONFIGURATION_OPTION_MISSING", $"Option '{code}' is not defined.", $"configuration:{configuration.Name}");
                }
            }

            Duplicates(doc.Revisions, r => r.Rev, r => $"revision:{r.Rev}", "REVISION_DUPLICATE", "Revision");
        }

        private void CheckExtensionFiles()
        {
            foreach (var path in doc.ExtFiles.Keys.Where(p => !ExtensionKeys.IsValidFilePath(p)))
            {
                Add("EXT_FILE_PATH_INVALID", "Extension file paths are 'pluginId/name.json' (lower case, portable names).", $"ext:{path}");
            }
        }

        private void CheckLocalParts()
        {
            Keys(doc.LocalParts, p => p.Id, "part");
            Keys(doc.LocalSymbols, s => s.Id, "symbol");
            foreach (var symbol in doc.LocalSymbols.Values)
            {
                _errors.AddRange(SymbolValidator.Validate(symbol));
            }

            foreach (var part in doc.LocalParts.Values)
            {
                _errors.AddRange(PartValidator.Validate(part).Errors);
                _errors.AddRange(SymbolValidator.CheckFunctions(part, id => SymbolResolver.TryResolveLibrary(doc, catalog, id, out var symbol) ? symbol : null));
            }
        }

        private void CheckDevices()
        {
            Keys(doc.Devices, d => d.Id, "device");
            Duplicates(doc.Devices.Values, d => d.Tag, d => $"device:{d.Id}", "DEVICE_TAG_DUPLICATE", "Device tag");
            foreach (var device in doc.Devices.Values)
            {
                var subject = $"device:{device.Id}";
                if (string.IsNullOrWhiteSpace(device.Tag))
                {
                    Add("DEVICE_TAG_EMPTY", "Device tag is empty.", subject);
                }

                CheckParent(device, subject);
                CheckFunctionLoads(device, subject);
                Variant(device.VariantExpr, subject);

                foreach (var listed in device.Parts)
                {
                    if (listed.Quantity < 1)
                    {
                        Add("DEVICE_PART_QUANTITY", $"Part '{listed.PartId}' is listed {listed.Quantity} times; at least once.", subject);
                    }

                    if (!PartResolver.TryResolve(doc, catalog, listed.PartId, out _))
                    {
                        Add("DEVICE_PART_MISSING", $"Part '{listed.PartId}' was not found.", subject);
                    }
                }

                var part = PartOf(device.Id);
                if (part is null)
                {
                    if (device.Parts.Count == 0)
                    {
                        CheckOwnFunctions(device, subject);
                    }

                    continue;
                }

                // ADR 0023 §3 invariant 2: with a part, every function is one of the part's, with its pins and its type or
                // one of the part function's alternatives.
                foreach (var (id, function) in device.Functions)
                {
                    if (function.PartFunction is not { } template
                        || PartFunctions.Find(doc, catalog, part, template) is not { } partFunction
                        || (partFunction.Type != function.Type && !partFunction.Alternatives.Contains(function.Type))
                        || !partFunction.Points.Equals(function.Points))
                    {
                        Add("DEVICE_FUNCTION_NOT_IN_PART", $"Function '{id}' is not a function of part '{part.Id}' as the part has it.", $"{subject}:function:{id}");
                    }
                }

                foreach (var pin in device.PinNotes.Keys.Where(p => !DevicePins.Has(device, part, p)))
                {
                    Add("DEVICE_PIN_MISSING", $"Pin note refers to unknown pin '{pin}'.", $"{subject}:pin:{pin}");
                }

                CheckConnectors(device, part, subject);
            }
        }

        /// <summary>
        /// ADR 0023 §3 invariant 1: a device with no part has the pins of its functions - each function's points fit its
        /// type and no pin belongs to two functions.
        /// </summary>
        private void CheckOwnFunctions(Device device, string subject)
        {
            var owners = new Dictionary<LocalPinRef, string>();
            foreach (var (id, function) in device.Functions)
            {
                var functionSubject = $"{subject}:function:{id}";
                if (function.PartFunction is not null)
                {
                    Add("DEVICE_FUNCTION_NOT_IN_PART", $"Function '{id}' names a part function, but the device has no part.", functionSubject);
                }

                if (!FunctionTypes.TryFind(doc, catalog, function.Type, out var block))
                {
                    Add("DEVICE_FUNCTION_TYPE_UNKNOWN", $"Function type '{function.Type}' was not found.", functionSubject);
                }
                else if (!PointsFit(block, function.Points.Keys.ToList()))
                {
                    Add("DEVICE_FUNCTION_POINTS", $"The points of function '{id}' do not fit its type '{block.Id}'.", functionSubject);
                }

                foreach (var pin in function.Points.Values)
                {
                    if (!owners.TryAdd(pin, id))
                    {
                        Add("DEVICE_FUNCTION_PIN_SHARED", $"Pin '{pin}' belongs to functions '{owners[pin]}' and '{id}'.", $"{subject}:pin:{pin}");
                    }
                }
            }
        }

        private static bool PointsFit(FunctionDefinition block, List<string> points)
        {
            // A dynamic type (a black box, a splice) takes points of any name, as many as drawn so far.
            if (block.MinPoints is not null)
            {
                return true;
            }

            return points.All(block.Points.Contains) && block.Points.All(p => points.Contains(p) || block.Optional.Contains(p));
        }

        private void CheckParent(Device device, string subject)
        {
            if (device.ParentId is not { } parent)
            {
                return;
            }

            if (!doc.Devices.ContainsKey(parent))
            {
                Add("DEVICE_PARENT_MISSING", $"Parent device '{parent}' does not exist.", subject);
                return;
            }

            var visited = new HashSet<DeviceId> { device.Id };
            DeviceId? current = parent;
            while (current is { } id && doc.Devices.TryGetValue(id, out var ancestor))
            {
                if (!visited.Add(id))
                {
                    Add("DEVICE_PARENT_CYCLE", "Device parent chain forms a cycle.", subject);
                    return;
                }

                current = ancestor.ParentId;
            }
        }

        private void CheckConnectors(Device device, Part part, string subject)
        {
            Keys(device.HarnessConnectors, c => c.PortId, $"device:{device.Id}:connector");
            foreach (var connector in device.HarnessConnectors.Values)
            {
                var connectorSubject = $"{subject}:connector:{connector.PortId}";
                var port = part.FindPort(connector.PortId);
                if (port is null)
                {
                    Add("DEVICE_CONNECTOR_PORT_MISSING", $"Port '{connector.PortId}' does not exist on the part.", connectorSubject);
                }

                if (string.IsNullOrWhiteSpace(connector.Tag))
                {
                    Add("DEVICE_CONNECTOR_TAG_EMPTY", "Connector tag is empty.", connectorSubject);
                }

                if (!HarnessExists(connector.HarnessId))
                {
                    Add("DEVICE_CONNECTOR_HARNESS_MISSING", $"Harness '{connector.HarnessId}' does not exist.", connectorSubject);
                }

                if (connector.NodeId is { } node)
                {
                    if (connector.HarnessId is not { } harnessId)
                    {
                        Add("DEVICE_CONNECTOR_NODE_WITHOUT_HARNESS", "A connector placed on a node must belong to a harness.", connectorSubject);
                    }
                    else if (doc.Harnesses.TryGetValue(harnessId, out var harness)
                             && (!doc.Topologies.TryGetValue(harness.TopologyId, out var topology) || !topology.Nodes.ContainsKey(node)))
                    {
                        Add("DEVICE_CONNECTOR_NODE_MISSING", $"Node '{node}' is not in the topology of the connector's harness.", connectorSubject);
                    }
                }

                if (port is not null)
                {
                    foreach (var pin in connector.Cavities.Keys.Where(p => !DevicePins.Has(device, part, new LocalPinRef(port.Id, p))))
                    {
                        Add("DEVICE_CAVITY_PIN_MISSING", $"Cavity assignment refers to unknown pin '{port.Id}.{pin}'.", connectorSubject);
                    }
                }
            }
        }

        /// <summary>ADR 0023 §8: a function's load (an ECU channel's) is a device of the project, and a load current it gives is
        /// not negative.</summary>
        private void CheckFunctionLoads(Device device, string subject)
        {
            foreach (var (id, function) in device.Functions)
            {
                if (function.Load is { } load && !doc.Devices.ContainsKey(load))
                {
                    Add("DEVICE_FUNCTION_LOAD_MISSING", $"The load '{load}' of function '{id}' does not exist.", $"{subject}:function:{id}");
                }

                if (function.Values.TryGetValue(DeviceIo.LoadCurrent, out var text)
                    && (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var amps) || !(amps >= 0)))
                {
                    Add("DEVICE_FUNCTION_LOAD_INVALID", $"The load current of function '{id}' must be a number, not negative.", $"{subject}:function:{id}");
                }
            }
        }

        private void CheckWires()
        {
            Keys(doc.Wires, w => w.Id, "wire");
            Duplicates(doc.Wires.Values, w => w.Number, w => $"wire:{w.Id}", "WIRE_NUMBER_DUPLICATE", "Wire number");
            foreach (var wire in doc.Wires.Values)
            {
                var subject = $"wire:{wire.Id}";
                if (string.IsNullOrWhiteSpace(wire.Number))
                {
                    Add("WIRE_NUMBER_EMPTY", "Wire number is empty.", subject);
                }

                if (wire.A == wire.B)
                {
                    Add("WIRE_SAME_PIN", "Both wire ends are on the same pin.", subject);
                }

                foreach (var end in new[] { WireEnd.A, WireEnd.B })
                {
                    if (!PinExists(wire.End(end)))
                    {
                        Add("WIRE_PIN_MISSING", $"End {end} references unknown pin '{wire.End(end)}'.", $"{subject}:{end}");
                    }
                }

                if (!(wire.CsaMm2 > 0) || double.IsInfinity(wire.CsaMm2))
                {
                    Add("WIRE_CSA_INVALID", "Cross-section must be a positive number.", subject);
                }

                if (string.IsNullOrWhiteSpace(wire.Color))
                {
                    Add("WIRE_COLOR_EMPTY", "Wire color is empty.", subject);
                }

                if (!HarnessExists(wire.HarnessId))
                {
                    Add("WIRE_HARNESS_MISSING", $"Harness '{wire.HarnessId}' does not exist.", subject);
                }

                if (wire.LengthOverrideMm is { } length && !(length > 0))
                {
                    Add("WIRE_LENGTH_INVALID", "Length override must be positive.", subject);
                }

                foreach (var segment in wire.RouteViaSegments.Where(s => !_allSegments.Contains(s)))
                {
                    Add("WIRE_ROUTE_SEGMENT_MISSING", $"Route segment '{segment}' does not exist.", subject);
                }

                CheckWireCable(wire, subject);
                Variant(wire.VariantExpr, subject);
            }
        }

        private void CheckWireCable(Wire wire, string subject)
        {
            if (wire.CableId is not { } cableId)
            {
                if (wire.CoreId is not null)
                {
                    Add("WIRE_CABLE_CORE_MISMATCH", "Wire has a core id but no cable.", subject);
                }

                return;
            }

            if (!doc.Cables.TryGetValue(cableId, out var cable))
            {
                Add("WIRE_CABLE_MISSING", $"Cable '{cableId}' does not exist.", subject);
            }
            else if (wire.CoreId is null || !cable.Cores.TryGetValue(wire.CoreId, out var coreWire) || coreWire != wire.Id)
            {
                Add("WIRE_CABLE_CORE_MISMATCH", "The cable does not list this wire under its core id.", subject);
            }
        }

        private void CheckCables()
        {
            Keys(doc.Cables, c => c.Id, "cable");
            Duplicates(doc.Cables.Values, c => c.Tag, c => $"cable:{c.Id}", "CABLE_TAG_DUPLICATE", "Cable tag");
            foreach (var cable in doc.Cables.Values)
            {
                var subject = $"cable:{cable.Id}";
                if (string.IsNullOrWhiteSpace(cable.Tag))
                {
                    Add("CABLE_TAG_EMPTY", "Cable tag is empty.", subject);
                }

                if (!HarnessExists(cable.HarnessId))
                {
                    Add("CABLE_HARNESS_MISSING", $"Harness '{cable.HarnessId}' does not exist.", subject);
                }

                foreach (var shield in new[] { cable.ShieldA, cable.ShieldB })
                {
                    if (shield is { } pin && !PinExists(pin))
                    {
                        Add("CABLE_SHIELD_PIN_MISSING", $"Shield termination references unknown pin '{pin}'.", subject);
                    }
                }

                Variant(cable.VariantExpr, subject);

                if (!PartResolver.TryResolve(doc, catalog, cable.CablePartId, out var part))
                {
                    Add("CABLE_PART_MISSING", $"Part '{cable.CablePartId}' was not found.", subject);
                    continue;
                }

                if (part.Cable is null)
                {
                    Add("CABLE_PART_NOT_CABLE", $"Part '{cable.CablePartId}' is not a cable.", subject);
                    continue;
                }

                foreach (var group in cable.Cores.GroupBy(c => c.Value).Where(g => g.Count() > 1))
                {
                    Add("CABLE_CORE_WIRE_DUPLICATE", $"Wire '{group.Key}' is used by more than one core.", subject);
                }

                foreach (var (core, wireId) in cable.Cores)
                {
                    var coreSubject = $"{subject}:core:{core}";
                    if (!part.Cable.HasCore(core))
                    {
                        Add("CABLE_CORE_UNKNOWN", $"Core '{core}' does not exist on the cable part.", coreSubject);
                    }

                    if (!doc.Wires.TryGetValue(wireId, out var wire))
                    {
                        Add("CABLE_CORE_WIRE_MISSING", $"Wire '{wireId}' does not exist.", coreSubject);
                    }
                    else if (wire.CableId != cable.Id || wire.CoreId != core)
                    {
                        Add("CABLE_CORE_MISMATCH", $"Wire '{wireId}' does not point back to this cable core.", coreSubject);
                    }
                }
            }
        }

        private void CheckNetworks()
        {
            Keys(doc.Networks, n => n.Id, "network");
            Duplicates(doc.Networks.Values, n => n.Name, n => $"network:{n.Id}", "NETWORK_NAME_DUPLICATE", "Network name");
            foreach (var network in doc.Networks.Values)
            {
                var subject = $"network:{network.Id}";
                if (string.IsNullOrWhiteSpace(network.Name))
                {
                    Add("NETWORK_NAME_EMPTY", "Network name is empty.", subject);
                }

                if (network.BitrateKbps <= 0 || network.DataBitrateKbps is <= 0)
                {
                    Add("NETWORK_BITRATE_INVALID", "Bitrates must be positive.", subject);
                }

                foreach (var member in network.Members)
                {
                    foreach (var pin in new[] { (LocalPinRef?)member.High, member.Low })
                    {
                        if (pin is { } local && !PinExists(new PinRef(member.Device, local)))
                        {
                            Add("NETWORK_MEMBER_PIN_MISSING", $"Member pin '{local}' of device '{member.Device}' does not exist.", $"{subject}:member:{member.Device}:{local}");
                        }
                    }
                }

                foreach (var termination in network.Terminations)
                {
                    if (termination.Device is { } device && !doc.Devices.ContainsKey(device))
                    {
                        Add("NETWORK_TERMINATION_DEVICE_MISSING", $"Termination device '{device}' does not exist.", subject);
                    }

                    if (!(termination.ResistanceOhm > 0))
                    {
                        Add("NETWORK_TERMINATION_INVALID", "Termination resistance must be positive.", subject);
                    }
                }
            }
        }

        private void CheckSheets()
        {
            Keys(doc.Sheets, s => s.Id, "sheet");
            Duplicates(doc.Sheets.Values, s => s.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), s => $"sheet:{s.Id}", "SHEET_NUMBER_DUPLICATE", "Sheet number");
            Duplicates(doc.Sheets.Values.SelectMany(s => s.Symbols.Keys), id => id.ToString(), id => $"symbol:{id}", "ITEM_ID_DUPLICATE", "Symbol id");
            Duplicates(doc.Sheets.Values.SelectMany(s => s.WireGraphics.Keys), id => id.ToString(), id => $"graphic:{id}", "ITEM_ID_DUPLICATE", "Wire graphic id");
            foreach (var sheet in doc.Sheets.Values)
            {
                var subject = $"sheet:{sheet.Id}";
                if (sheet.Number < 1)
                {
                    Add("SHEET_NUMBER_INVALID", "Sheet numbers start at 1.", subject);
                }

                if (!doc.PlotFrames.ContainsKey(sheet.PlotFrameId))
                {
                    Add("SHEET_PLOTFRAME_MISSING", $"Plot frame '{sheet.PlotFrameId}' does not exist.", subject);
                }

                if (sheet.Kind == SheetKind.Formboard && sheet.HarnessId is null)
                {
                    Add("FORMBOARD_HARNESS_REQUIRED", "Formboard sheets require a harness.", subject);
                }

                if (sheet.HarnessId is not null && !HarnessExists(sheet.HarnessId))
                {
                    Add("SHEET_HARNESS_MISSING", $"Harness '{sheet.HarnessId}' does not exist.", subject);
                }

                Keys(sheet.Symbols, s => s.Id, $"{subject}:symbol");
                Keys(sheet.WireGraphics, g => g.Id, $"{subject}:graphic");
                Keys(sheet.Labels, l => l.Id, $"{subject}:label");
                Keys(sheet.Texts, t => t.Id, $"{subject}:text");
                Keys(sheet.Graphics, g => g.Id, $"{subject}:sheet-graphic");

                foreach (var symbol in sheet.Symbols.Values)
                {
                    CheckSymbol(symbol, $"{subject}:symbol:{symbol.Id}");
                }

                foreach (var graphic in sheet.WireGraphics.Values)
                {
                    CheckGraphic(sheet, graphic, $"{subject}:graphic:{graphic.Id}");
                }

                foreach (var label in sheet.Labels.Values)
                {
                    if (string.IsNullOrWhiteSpace(label.SignalName))
                    {
                        Add("LABEL_NAME_EMPTY", "Signal label is empty.", $"{subject}:label:{label.Id}");
                    }

                    if (!(label.HeightMm > 0))
                    {
                        Add("LABEL_HEIGHT_INVALID", "Signal label height must be positive.", $"{subject}:label:{label.Id}");
                    }

                    if (label.AttachedWireId is { } wire && !doc.Wires.ContainsKey(wire))
                    {
                        Add("LABEL_WIRE_MISSING", $"Attached wire '{wire}' does not exist.", $"{subject}:label:{label.Id}");
                    }
                }

                foreach (var text in sheet.Texts.Values)
                {
                    if (string.IsNullOrWhiteSpace(text.Text))
                    {
                        Add("TEXT_EMPTY", "Text is empty.", $"{subject}:text:{text.Id}");
                    }

                    if (!(text.HeightMm > 0))
                    {
                        Add("TEXT_HEIGHT_INVALID", "Text height must be positive.", $"{subject}:text:{text.Id}");
                    }
                }

                foreach (var graphic in sheet.Graphics.Values)
                {
                    CheckSheetGraphic(graphic, $"{subject}:sheet-graphic:{graphic.Id}");
                }
            }
        }

        private void CheckSymbol(SymbolInstance symbol, string subject)
        {
            foreach (var (field, text) in symbol.Texts)
            {
                if (text.Style is { IsValid: false } style)
                {
                    Add("TEXT_HEIGHT_INVALID", $"The text {field} is {style.HeightMm} mm high, not {TextStyle.MinHeightMm}…{TextStyle.MaxHeightMm} mm.", subject);
                }
            }

            if (!doc.Devices.TryGetValue(symbol.DeviceId, out var device))
            {
                Add("SYMBOL_DEVICE_MISSING", $"Device '{symbol.DeviceId}' does not exist.", subject);
                return;
            }

            // A listed part that is missing is reported on the device; a device with no part has only its own functions.
            var part = PartOf(device.Id);
            if (part is null && device.Parts.Count > 0)
            {
                return;
            }

            if (symbol.IsBox)
            {
                CheckBox(symbol, device, part, subject);
                return;
            }

            SymbolDef? definition = null;
            if (symbol.Function is { } symbolId)
            {
                // ADR 0023 §3 invariant 3: a symbol draws a function of its device, and a function is drawn once.
                if (!device.Functions.ContainsKey(symbolId) && (part is null || PartFunctions.Of(doc, catalog, part).Count > 0))
                {
                    Add("SYMBOL_FUNCTION_MISSING", $"Device '{device.Tag}' has no function '{symbolId}'.", subject);
                    return;
                }

                if (!_placedFunctions.Add((device.Id, symbolId)))
                {
                    Add("SYMBOL_FUNCTION_TWICE", $"Function '{symbolId}' of '{device.Tag}' is drawn more than once.", subject);
                }

                // ADR 0023 §3 invariant 4: a symbol's type equals its function's type.
                if (symbol.Symbol is { } chosen && device.Functions.TryGetValue(symbolId, out var drawn)
                    && SymbolResolver.TryResolveLibrary(doc, catalog, chosen, out var library) && FunctionTypes.ForSymbol(library) != drawn.Type)
                {
                    Add("SYMBOL_TYPE_MISMATCH", $"Symbol '{chosen}' draws {FunctionTypes.ForSymbol(library)}, not {drawn.Type} as function '{symbolId}' of '{device.Tag}' is.", subject);
                    return;
                }

                if (part is null)
                {
                    return;
                }

                definition = symbol.Symbol is null ? _symbols.Find(part, symbolId) : _symbols.ForInstance(part, symbol);
                if (definition is null)
                {
                    Add("SYMBOL_DEF_MISSING", $"Part has no symbol '{symbolId}'.", subject);
                    return;
                }
            }
        }

        /// <summary>CR-50: a box draws functions of its device, each drawn nowhere else; it is not turned - its channels change sides.</summary>
        private void CheckBox(SymbolInstance symbol, Device device, Part? part, string subject)
        {
            if (symbol.Function is not null || symbol.Symbol is not null)
            {
                Add("SYMBOL_BOX_MIXED", "A box names its functions only in its list.", subject);
            }

            if (symbol.Rotation != Rotation.R0 || symbol.Mirrored)
            {
                Add("SYMBOL_BOX_TURNED", $"A box of {device.Tag} is not turned or mirrored; give its channels another side.", subject);
            }

            foreach (var function in symbol.Functions)
            {
                if (!device.Functions.ContainsKey(function) || (part is not null && PartFunctions.Find(doc, catalog, part, function) is null))
                {
                    Add("SYMBOL_FUNCTION_MISSING", $"Device '{device.Tag}' has no function '{function}'.", subject);
                }
                else if (!_placedFunctions.Add((device.Id, function)))
                {
                    Add("SYMBOL_FUNCTION_TWICE", $"Function '{function}' of '{device.Tag}' is drawn more than once.", subject);
                }
            }
        }

        private void CheckGraphic(Sheet sheet, WireGraphic graphic, string subject)
        {
            if (!doc.Wires.TryGetValue(graphic.WireId, out var wire))
            {
                Add("GRAPHIC_WIRE_MISSING", $"Wire '{graphic.WireId}' does not exist.", subject);
                return;
            }

            if (graphic.Routing == WireRouting.Auto && graphic.Vertices.Count > 0)
            {
                Add("GRAPHIC_AUTO_HAS_VERTICES", "An automatically routed wire drawing stores no vertices.", subject);
            }

            if (graphic.Start is OffSheetAnchor && graphic.End is OffSheetAnchor)
            {
                Add("GRAPHIC_BOTH_OFF_SHEET", "A wire drawing needs at least one pin anchor.", subject);
            }

            var ends = new List<WireEnd>();
            foreach (var anchor in new[] { graphic.Start, graphic.End }.OfType<PinGraphicAnchor>())
            {
                if (!sheet.Symbols.TryGetValue(anchor.Symbol, out var symbol))
                {
                    Add("GRAPHIC_ANCHOR_SYMBOL_MISSING", $"Symbol '{anchor.Symbol}' is not on this sheet.", subject);
                    continue;
                }

                var pin = new PinRef(symbol.DeviceId, anchor.Pin);
                WireEnd? end = pin == wire.A ? WireEnd.A : pin == wire.B ? WireEnd.B : null;
                if (end is null)
                {
                    Add("GRAPHIC_ANCHOR_NOT_WIRE_END", $"Pin '{anchor.Pin}' of the symbol is not an end of the wire.", subject);
                    continue;
                }

                ends.Add(end.Value);
                if (!Shows(symbol, anchor.Pin))
                {
                    Add("GRAPHIC_ANCHOR_PIN_HIDDEN", $"Pin '{anchor.Pin}' is not shown by the symbol.", subject);
                }
            }

            if (ends.Count == 2 && ends[0] == ends[1])
            {
                Add("GRAPHIC_SAME_END", "Both anchors are on the same wire end.", subject);
            }
        }

        private void CheckSheetGraphic(SheetGraphic graphic, string subject)
        {
            if (graphic.Primitive is null)
            {
                Add("GRAPHIC_PRIMITIVE_MISSING", "Sheet graphic primitive is missing.", subject);
                return;
            }

            switch (graphic.Primitive)
            {
                case CirclePrimitive circle:
                    if (!(circle.Radius > 0))
                    {
                        Add("GRAPHIC_RADIUS_INVALID", "Circle radius must be positive.", subject);
                    }
                    break;
                case EllipsePrimitive ellipse:
                    if (!(ellipse.RadiusX > 0 && ellipse.RadiusY > 0))
                    {
                        Add("GRAPHIC_RADIUS_INVALID", "Ellipse radii must be positive.", subject);
                    }
                    break;
                case TextPrimitive text:
                    if (string.IsNullOrWhiteSpace(text.Text))
                    {
                        Add("TEXT_EMPTY", "Text is empty.", subject);
                    }

                    if (!(text.HeightMm > 0))
                    {
                        Add("TEXT_HEIGHT_INVALID", "Text height must be positive.", subject);
                    }
                    break;
                case PathPrimitive path:
                    if (string.IsNullOrWhiteSpace(path.Data))
                    {
                        Add("GRAPHIC_PATH_EMPTY", "Path data is empty.", subject);
                    }
                    break;
                case PolylinePrimitive polyline:
                    if (polyline.Points.Count < 2)
                    {
                        Add("GRAPHIC_POINTS_INVALID", "Polyline must have at least 2 points.", subject);
                    }
                    break;
            }

            if (graphic.Primitive.Pin is not null)
            {
                Add("GRAPHIC_PIN_NOT_ALLOWED", "A drawing on a page cannot belong to a symbol pin.", subject);
            }

            if (graphic.Primitive.Style is { } style)
            {
                if (style.StrokeWidthMm is <= 0)
                {
                    Add("GRAPHIC_STROKE_WIDTH_INVALID", "Stroke width must be positive.", subject);
                }
            }
        }

        /// <summary>Whether the placed symbol shows the pin, as drawn (ADR 0021 §2).</summary>
        private bool Shows(SymbolInstance symbol, LocalPinRef pin) =>
            doc.Devices.TryGetValue(symbol.DeviceId, out var device) && DeviceParts.TryBody(doc, catalog, device, out var part)
            && _symbols.ShownPins(part, device, symbol).Contains(pin);

        private void CheckHarnesses()
        {
            Keys(doc.Harnesses, h => h.Id, "harness");
            Keys(doc.Topologies, t => t.Id, "topology");
            Duplicates(doc.Harnesses.Values, h => h.Tag, h => $"harness:{h.Id}", "HARNESS_TAG_DUPLICATE", "Harness tag");
            foreach (var group in doc.Harnesses.Values.GroupBy(h => h.TopologyId).Where(g => g.Count() > 1))
            {
                foreach (var harness in group)
                {
                    Add("HARNESS_TOPOLOGY_SHARED", "In v1 every harness has its own topology.", $"harness:{harness.Id}");
                }
            }

            foreach (var harness in doc.Harnesses.Values)
            {
                var subject = $"harness:{harness.Id}";
                if (string.IsNullOrWhiteSpace(harness.Tag))
                {
                    Add("HARNESS_TAG_EMPTY", "Harness tag is empty.", subject);
                }

                if (!doc.Topologies.ContainsKey(harness.TopologyId))
                {
                    Add("HARNESS_TOPOLOGY_MISSING", $"Topology '{harness.TopologyId}' does not exist.", subject);
                }

                Variant(harness.VariantExpr, subject);
            }

            var used = doc.Harnesses.Values.Select(h => h.TopologyId).ToHashSet();
            foreach (var topology in doc.Topologies.Values)
            {
                var subject = $"topology:{topology.Id}";
                if (!used.Contains(topology.Id))
                {
                    Add("TOPOLOGY_ORPHAN", "Topology does not belong to a harness.", subject);
                }

                Keys(topology.Nodes, n => n.Id, $"{subject}:node");
                Keys(topology.Segments, s => s.Id, $"{subject}:segment");
                var pairs = new HashSet<(NodeId, NodeId)>();
                foreach (var segment in topology.Segments.Values)
                {
                    var segmentSubject = $"{subject}:segment:{segment.Id}";
                    if (!topology.Nodes.ContainsKey(segment.NodeA) || !topology.Nodes.ContainsKey(segment.NodeB))
                    {
                        Add("SEGMENT_NODE_MISSING", "Segment references a node outside its topology.", segmentSubject);
                    }

                    if (segment.NodeA == segment.NodeB)
                    {
                        Add("SEGMENT_SELF_LOOP", "Segment starts and ends at the same node.", segmentSubject);
                    }

                    if (!(segment.LengthMm > 0) || double.IsInfinity(segment.LengthMm))
                    {
                        Add("SEGMENT_LENGTH_INVALID", "Segment length must be a positive number.", segmentSubject);
                    }

                    if (segment.ToleranceMm is { } tolerance && !(tolerance >= 0))
                    {
                        Add("SEGMENT_TOLERANCE_INVALID", "Tolerance must not be negative.", segmentSubject);
                    }

                    var key = segment.NodeA < segment.NodeB ? (segment.NodeA, segment.NodeB) : (segment.NodeB, segment.NodeA);
                    if (!pairs.Add(key))
                    {
                        Add("SEGMENT_DUPLICATE", "Another segment already connects these nodes.", segmentSubject);
                    }
                }
            }
        }
    }
}
