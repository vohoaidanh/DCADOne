// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.App.Selection;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>A titled group of fields in the Properties panel (one per kind of selected entity).</summary>
public sealed record PropertySection(string Title, IReadOnlyList<PropertyFieldViewModel> Fields);

/// <summary>
/// The Properties panel (M5-T8): shows and edits what the shared <see cref="SelectionModel"/> holds - devices,
/// wires and canvas symbols, each kind in its own section, or the sheet when nothing else is selected. With
/// several entities of a kind selected, a field shows their common value (or is mixed) and an edit applies to
/// all of them as one <see cref="Transaction"/>, so every edit is one undo step. Invalid values and rejected
/// commands are shown in <see cref="Error"/> and the fields revert to the document.
/// </summary>
public sealed partial class PropertiesViewModel : ObservableObject
{
    private static readonly string[] Rotations = ["0", "90", "180", "270"];

    private readonly ProjectSessionViewModel _session;
    private readonly SelectionModel _selection;
    private readonly WireDefaults? _wireDefaults;
    private readonly IReadOnlyList<IPropertyEditorContribution> _editors;
    private readonly IUiHost? _host;
    private DocumentStore? _attachedStore;
    private (DeviceId Splice, int Lines)? _spliceShown;

    [ObservableProperty]
    private string? _error;

    /// <param name="wireDefaults">Updated with the CSA/color last set on a wire, the "last used" values new wires take.</param>
    /// <param name="editors">Contributed property editors (M5-T13), shown below the built-in fields when they apply.</param>
    /// <param name="host">What the contributed editors are given; required with <paramref name="editors"/>.</param>
    public PropertiesViewModel(
        ProjectSessionViewModel session,
        SelectionModel selection,
        WireDefaults? wireDefaults = null,
        IEnumerable<IPropertyEditorContribution>? editors = null,
        IUiHost? host = null)
    {
        _editors = editors?.ToList() ?? [];
        _host = host;
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(selection);
        _session = session;
        _selection = selection;
        _wireDefaults = wireDefaults;
        _session.PropertyChanged += OnSessionPropertyChanged;
        _selection.Changed += (_, _) => Rebuild();
        Attach(_session.Store);
    }

    public ObservableCollection<PropertySection> Sections { get; } = [];

    public ObservableCollection<ContributedEditor> Editors { get; } = [];

    public bool IsEmpty => Sections.Count == 0 && Editors.Count == 0;

    /// <summary>The header for several selected things (SC-PROP-09); null for one or none.</summary>
    [ObservableProperty]
    private string? _selectionSummary;

    /// <summary>What a single selected wire or splice is, under its header (SC-PROP-03, SC-PROP-04); null otherwise.</summary>
    [ObservableProperty]
    private string? _selectionDetail;

    /// <summary>They are of more than one kind.</summary>
    [ObservableProperty]
    private bool _isMixedSelection;

    public bool CanChangePart => _selection.Current.Devices.Count == 1 || _selection.Current.Symbols.Count == 1;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void ChangePart() => _host?.RunCommand("CHANGEPART");

    /// <summary>Live preview symbol for a single selected device or symbol (SH-09, PN-11).</summary>
    [ObservableProperty]
    private SymbolDef? _previewSymbol;

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Attach(_session.Store);
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Rebuild();
    }

    // Entities that are gone are pruned by the SelectionModel (which then rebuilds the sections); until then the
    // fields skip them. A symbol's variant choices come from its device's part, and a splice has a line per wire, so a
    // part change or a splice's wires changing rebuilds them.
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        var spliceChanged = _spliceShown is { } shown && !e.Changes.Wires.IsEmpty && e.After.Wires.Values.Count(w => w.Touches(shown.Splice)) != shown.Lines;
        if (spliceChanged || (_selection.Current.Symbols.Count > 0 && e.Changes.Devices.Modified.Any(id => e.Before.Devices[id].PartId != e.After.Devices[id].PartId)))
        {
            Rebuild();
        }
        else
        {
            RefreshValues();
        }
    }

    private void RefreshValues()
    {
        if (_attachedStore is not { } store)
        {
            return;
        }

        foreach (var field in Sections.SelectMany(s => s.Fields))
        {
            field.Refresh(store.Current);
        }

        // The header says a wire's number, ends and spec, and a splice's wire count: they change with the document too.
        var selection = _selection.Current.Prune(store.Current);
        SelectionSummary = SummaryOf(selection) ?? HeaderOf(store.Current, selection);
        SelectionDetail = DetailOf(store.Current, selection);
    }

    /// <summary>"3 symbols, 2 wires" when several things are selected (SC-PROP-09); a symbol's device is not counted beside it.</summary>
    public static string? SummaryOf(SelectionSet selection)
    {
        var present = KindsIn(selection);
        if (present.Sum(k => k.Count) < 2)
        {
            return null;
        }

        return string.Join(", ", present.Select(k => (k.Count == 1 ? k.One : k.Many).Replace("{0}", k.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)));
    }

    /// <summary>The selection holds more than one kind of thing (SC-PROP-09).</summary>
    public static bool IsMixed(SelectionSet selection) => KindsIn(selection).Count > 1;

    private static List<(int Count, string One, string Many)> KindsIn(SelectionSet selection)
    {
        var kinds = new (int Count, string One, string Many)[]
        {
            (selection.Symbols.Count, Strings.PropertiesCountSymbol, Strings.PropertiesCountSymbols),
            (selection.Wires.Count, Strings.PropertiesCountWire, Strings.PropertiesCountWires),
            (selection.Symbols.IsEmpty ? selection.Devices.Count : 0, Strings.PropertiesCountDevice, Strings.PropertiesCountDevices),
            (selection.Items.Count(i => i.Kind == EntityKind.Label), Strings.PropertiesCountLabel, Strings.PropertiesCountLabels),
            (selection.Items.Count(i => i.Kind == EntityKind.Text), Strings.PropertiesCountText, Strings.PropertiesCountTexts),
            (selection.Items.Count(i => i.Kind == EntityKind.SheetGraphic), Strings.PropertiesCountGraphic, Strings.PropertiesCountGraphics),
            (selection.Items.Count(i => i.Kind == EntityKind.WireGraphic), Strings.PropertiesCountArrow, Strings.PropertiesCountArrows),
        };
        return kinds.Where(k => k.Count > 0).ToList();
    }

    private void Rebuild()
    {
        Sections.Clear();
        Error = null;
        SelectionSummary = null;
        SelectionDetail = null;
        IsMixedSelection = false;
        PreviewSymbol = null;
        _spliceShown = null;
        OnPropertyChanged(nameof(CanChangePart));
        if (_attachedStore is { } store)
        {
            var document = store.Current;
            var selection = _selection.Current.Prune(document);
            IsMixedSelection = IsMixed(selection);
            var devices = selection.Devices.OrderBy(id => document.Devices[id].Tag, StringComparer.Ordinal).ToList();
            var wires = selection.Wires.ToList();
            var symbols = selection.Symbols.ToList();
            var texts = selection.Items.Where(i => i.Kind == EntityKind.Text).Select(i => new TextNoteId(i.Id)).ToList();
            var labels = selection.Items.Where(i => i.Kind == EntityKind.Label).Select(i => new SignalLabelId(i.Id)).ToList();
            var graphics = selection.Items.Where(i => i.Kind == EntityKind.SheetGraphic).Select(i => new SheetGraphicId(i.Id)).ToList();

            if (symbols.Count == 1
                && document.Sheets.Values.SelectMany(s => s.Symbols.Values.Where(sym => sym.Id == symbols[0])).FirstOrDefault() is { } symMatch
                && document.Devices.TryGetValue(symMatch.DeviceId, out var symDevice)
                && PartResolver.TryResolve(document, store.Context.Parts, symDevice.PartId, out var symPart))
            {
                // The selected symbol as drawn (ADR 0021 §2), not the part's first role.
                PreviewSymbol = SymbolResolver.ForInstance(document, store.Context.Parts, symPart, symMatch)
                    ?? new DefaultSymbolGenerator().Generate(symPart, [.. SymbolResolver.ShownPins(null, symPart, symDevice, symMatch)]);
            }
            else if (devices.Count == 1 && symbols.Count == 0 && document.Devices.TryGetValue(devices[0], out var dev)
                && PartResolver.TryResolve(document, store.Context.Parts, dev.PartId, out var devPart))
            {
                var roles = SymbolResolver.Roles(document, store.Context.Parts, devPart);
                var role = roles.Count > 0 ? roles[0] : string.Empty;
                PreviewSymbol = SymbolResolver.Find(document, store.Context.Parts, devPart, role)
                    ?? new DefaultSymbolGenerator().Generate(devPart, [.. PartPins.Enumerate(devPart, dev.DynamicPinCount)]);
            }

            if (devices.Count > 0)
            {
                Sections.Add(DeviceSection(devices));
            }

            if (symbols.Count > 0)
            {
                Sections.Add(SymbolSection(symbols));
            }

            if (wires.Count > 0)
            {
                Sections.Add(WireSection(wires));
            }

            if (texts.Count > 0)
            {
                Sections.Add(TextSection(texts));
            }

            if (labels.Count > 0)
            {
                Sections.Add(LabelSection(labels));
            }

            if (graphics.Count > 0)
            {
                Sections.Add(GraphicSection(graphics));
            }

            var arrows = selection.Items.Where(i => i.Kind == EntityKind.WireGraphic).Select(i => new WireGraphicId(i.Id)).ToList();
            if (arrows.Count == 1 && OffSheetSection(document, arrows[0]) is { } offSheet)
            {
                Sections.Add(offSheet);
            }

            if (devices.Count == 1 && document.Devices[devices[0]] is { } device && IsSplice(document, device))
            {
                Sections.Add(SpliceSection(device.Id));
            }

            if (devices.Count == 0 && wires.Count == 0 && symbols.Count == 0 && arrows.Count == 0 && texts.Count == 0 && labels.Count == 0 && graphics.Count == 0 && selection.Sheet is { } sheet)
            {
                Sections.Add(SheetSection(sheet));
            }

            RefreshValues();
        }

        Editors.Clear();
        if (_host is { } host && _attachedStore is not null)
        {
            foreach (var editor in _editors.Where(e => e.AppliesTo(host.Selection)))
            {
                Editors.Add(new ContributedEditor(editor.Title, editor.CreateContent(host)));
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void Commit(PropertyFieldViewModel field, string value)
    {
        if (_attachedStore is not { } store)
        {
            return;
        }

        var edit = field.Write(store.Current, value);
        if (edit.Error is null && edit.Commands.Count > 0)
        {
            var result = store.Execute(new Transaction($"Set {field.Label}", edit.Commands));
            Error = result.Succeeded ? null : $"{field.Label}: {string.Join("; ", result.Errors.Select(e => e.Message))}";
            if (result.Succeeded)
            {
                edit.Applied?.Invoke();
            }
        }
        else
        {
            Error = edit.Error is null ? null : $"{field.Label}: {edit.Error}";
        }

        // Re-read from the document: the edited value as applied, or the old one after a rejection.
        RefreshValues();
    }

    private PropertyFieldViewModel Field(
        string label,
        Func<ProjectDocument, IReadOnlyList<string>> read,
        Func<ProjectDocument, string, PropertyEdit>? write = null,
        IReadOnlyList<string>? options = null) =>
        new(label, read, write, write is null ? null : Commit, options);

    private static string Title(string kind, int count) => count == 1 ? kind : $"{kind} ({count})";

    // Devices

    /// <summary>
    /// MD-03: typing another device's tag on a single selected symbol asks to join it to that device instead of failing
    /// on a duplicate tag. True when the question was asked (the rename does not run).
    /// </summary>
    private bool JoinInstead(ProjectDocument document, DeviceId device, string tag)
    {
        if (_host is null || _selection.Current.Symbols.Count != 1
            || document.Devices.Values.FirstOrDefault(d => d.Id != device && string.Equals(d.Tag, tag, StringComparison.Ordinal)) is not { } target)
        {
            return false;
        }

        var symbolId = _selection.Current.Symbols.First();
        if (document.Sheets.Values.FirstOrDefault(s => s.Symbols.TryGetValue(symbolId, out var x) && x.DeviceId == device) is not { } sheet)
        {
            return false;
        }

        Dcad.Modules.Schematic.Pages.SchematicPages.For(_host).AskJoin(sheet.Id, symbolId, target.Id);
        return true;
    }

    private PropertySection DeviceSection(List<DeviceId> ids)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Device, string> value) =>
            ids.Where(d.Devices.ContainsKey).Select(id => value(d.Devices[id])).ToList();

        PropertyEdit Update(ProjectDocument d, Func<Device, Device> change) =>
            PropertyEdit.Of(ids.Where(d.Devices.ContainsKey).Select(id => d.Devices[id]).Select(old => (Old: old, New: change(old)))
                .Where(p => p.New != p.Old).Select(p => (IDocumentCommand)new UpdateDevice(p.New)));

        var locations = _attachedStore!.Current.Locations.Keys.Order(StringComparer.Ordinal).Prepend(string.Empty).ToList();
        return new PropertySection(Title(Strings.PropertiesDevice, ids.Count),
        [
            Field(Strings.DeviceColumnTag, d => Read(d, x => x.Tag),
                ids.Count == 1
                    ? (d, v) => !d.Devices.TryGetValue(ids[0], out var device) || v.Trim() == device.Tag ? PropertyEdit.Of([])
                        : JoinInstead(d, ids[0], v.Trim()) ? PropertyEdit.Of([])
                        : PropertyEdit.Of([new RenameDeviceTag(ids[0], v)])
                    : null),
            Field(Strings.DeviceColumnPart, d => Read(d, x => x.PartId.Value),
                (d, v) => PartId.TryParse(v.Trim(), out var part)
                    ? Update(d, x => x with { PartId = part })
                    : PropertyEdit.Invalid($"'{v}' is not a valid part id (expected 'manufacturer/mpn').")),
            .. ValueFields(ids),
            Field(Strings.DeviceColumnDescription, d => Read(d, x => x.Description), (d, v) => Update(d, x => x with { Description = v })),
            Field(Strings.DeviceColumnLocation, d => Read(d, x => x.Location ?? string.Empty),
                (d, v) => Update(d, x => x with { Location = v.Length == 0 ? null : v }), locations),
            Field(Strings.DeviceColumnParent, d => Read(d, x => x.ParentId is { } p && d.Devices.TryGetValue(p, out var parent) ? parent.Tag : string.Empty),
                (d, v) => SetParent(d, ids, v)),
        ]);
    }

    /// <summary>
    /// SF-04: the device's part and the template its value belongs to - the part itself when it is a template with a value
    /// attribute (the value is empty), or the template a derived part came from. Null: the device's part takes no value.
    /// </summary>
    private (Part Part, Part Template)? ValueOf(ProjectDocument document, Device device)
    {
        if (_attachedStore is not { } store || !PartResolver.TryResolve(document, store.Context.Parts, device.PartId, out var part))
        {
            return null;
        }

        if (part.Template?.ValueAttribute is not null)
        {
            return (part, part);
        }

        return part.DerivedFrom is { } from
               && PartResolver.TryResolve(document, store.Context.Parts, from, out var template)
               && template.Template?.ValueAttribute is not null
            ? (part, template)
            : null;
    }

    /// <summary>The Value field (SF-04): shown when some selected device's part takes a value; devices whose part takes none are skipped.</summary>
    private IEnumerable<PropertyFieldViewModel> ValueFields(List<DeviceId> ids)
    {
        var current = _attachedStore!.Current;
        if (!ids.Any(id => current.Devices.TryGetValue(id, out var device) && ValueOf(current, device) is not null))
        {
            yield break;
        }

        yield return Field(
            Strings.DeviceColumnValue,
            d => ids.Where(d.Devices.ContainsKey)
                .Select(id => ValueOf(d, d.Devices[id]))
                .OfType<(Part Part, Part Template)>()
                .Select(v => PartTemplates.DisplayValue(v.Part, v.Template))
                .ToList(),
            (d, text) => UpdateValue(d, ids, text));
    }

    private PropertyEdit UpdateValue(ProjectDocument document, List<DeviceId> ids, string text)
    {
        if (_attachedStore is not { } store)
        {
            return PropertyEdit.Of([]);
        }

        var commands = new List<IDocumentCommand>();
        var added = new HashSet<PartId>();
        foreach (var id in ids)
        {
            if (!document.Devices.TryGetValue(id, out var device) || ValueOf(document, device) is not var (part, template))
            {
                continue;
            }

            if (!PartTemplates.TryNormalizeValue(template, text, out var value, out var error))
            {
                return PropertyEdit.Invalid(error.StartsWith('\'') ? Dcad.Modules.Schematic.SchematicStrings.ValueInvalid.Replace("{0}", text.Trim(), StringComparison.Ordinal) : error);
            }

            var target = value.Length == 0 ? template : PartTemplates.Derive(template, value);
            if (target.Id == part.Id)
            {
                continue;
            }

            if (!document.LocalParts.ContainsKey(target.Id) && !store.Context.Parts.TryGetPart(target.Id, out _) && added.Add(target.Id))
            {
                commands.Add(new Dcad.Core.Commands.Parts.AddLocalPart(target));
            }

            var identity = ValueDictionary.Create(part.Ports.Where(p => !p.IsDynamic).SelectMany(p => p.Pins.Select(pin => new LocalPinRef(p.Id, pin.Id)))
                .Select(pin => new KeyValuePair<LocalPinRef, LocalPinRef>(pin, pin)));
            commands.Add(new ChangeDevicePart(id, target.Id, identity));
        }

        return PropertyEdit.Of(commands);
    }

    private static PropertyEdit SetParent(ProjectDocument document, List<DeviceId> ids, string tagText)
    {
        DeviceId? parent = null;
        if (!string.IsNullOrWhiteSpace(tagText))
        {
            var trimmed = tagText.Trim();
            if (document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag, trimmed, StringComparison.OrdinalIgnoreCase)) is not { } found)
            {
                return PropertyEdit.Invalid($"No device with tag '{trimmed}'.");
            }

            if (ids.Contains(found.Id))
            {
                return PropertyEdit.Invalid("A device cannot be its own parent.");
            }

            parent = found.Id;
        }

        return PropertyEdit.Of(ids.Where(document.Devices.ContainsKey).Select(id => document.Devices[id])
            .Where(d => d.ParentId != parent).Select(d => (IDocumentCommand)new UpdateDevice(d with { ParentId = parent })));
    }

    // Wires

    /// <summary>"Wire 14", or a splice's tag: the header of one thing selected (SC-PROP-03, SC-PROP-04).</summary>
    private string? HeaderOf(ProjectDocument document, SelectionSet selection)
    {
        if (selection.Wires.Count == 1 && selection.Devices.IsEmpty && selection.Symbols.IsEmpty)
        {
            return $"{Strings.PropertiesWire} {document.Wires[selection.Wires.First()].Number}";
        }

        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && IsSplice(document, document.Devices[selection.Devices.First()]))
        {
            return document.Devices[selection.Devices.First()].Tag;
        }

        var texts = selection.Items.Where(i => i.Kind == EntityKind.Text).Select(i => new TextNoteId(i.Id)).ToList();
        if (texts.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            return Strings.PropertiesText;
        }

        var labels = selection.Items.Where(i => i.Kind == EntityKind.Label).Select(i => new SignalLabelId(i.Id)).ToList();
        if (labels.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            var label = document.Sheets.Values.SelectMany(s => s.Labels.Values).FirstOrDefault(l => l.Id == labels[0]);
            return label is not null ? $"{Strings.PropertiesLabel} {label.SignalName}" : Strings.PropertiesLabel;
        }

        var graphics = selection.Items.Where(i => i.Kind == EntityKind.SheetGraphic).Select(i => new SheetGraphicId(i.Id)).ToList();
        if (graphics.Count == 1 && selection.Symbols.IsEmpty && selection.Wires.IsEmpty && selection.Devices.IsEmpty)
        {
            var g = document.Sheets.Values.SelectMany(s => s.Graphics.Values).FirstOrDefault(x => x.Id == graphics[0]);
            return g is not null ? PrimitiveName(g.Primitive) : Strings.PropertiesGraphic;
        }

        return null;
    }

    private bool IsSplice(ProjectDocument document, Device device) =>
        _attachedStore is { } store && PartResolver.TryResolve(document, store.Context.Parts, device.PartId, out var part) && part.Category == PartCategory.Splice;

    private static string PinText(ProjectDocument document, PinRef pin) =>
        document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

    private static string WireSpec(Wire wire) =>
        string.Create(CultureInfo.InvariantCulture, $"{wire.Number} · {wire.CsaMm2:0.##} {wire.Color}");

    /// <summary>"K1.X1.87 → E1.X1.1 · 1.5 RD" for one wire, "Splice · 3 wires" for one splice.</summary>
    private string? DetailOf(ProjectDocument document, SelectionSet selection)
    {
        if (selection.Wires.Count == 1 && selection.Devices.IsEmpty && selection.Symbols.IsEmpty)
        {
            var wire = document.Wires[selection.Wires.First()];
            return string.Create(CultureInfo.InvariantCulture, $"{PinText(document, wire.A)} → {PinText(document, wire.B)} · {wire.CsaMm2:0.##} {wire.Color}");
        }

        if (selection.Devices.Count == 1 && selection.Wires.IsEmpty && IsSplice(document, document.Devices[selection.Devices.First()]))
        {
            var splice = selection.Devices.First();
            var count = document.Wires.Values.Count(w => w.Touches(splice));
            return Strings.PropertiesSpliceDetail.Replace("{0}", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        var labels = selection.Items.Where(i => i.Kind == EntityKind.Label).Select(i => new SignalLabelId(i.Id)).ToList();
        if (labels.Count == 1)
        {
            var label = document.Sheets.Values.SelectMany(s => s.Labels.Values).FirstOrDefault(l => l.Id == labels[0]);
            if (label?.AttachedWireId is { } wid && document.Wires.TryGetValue(wid, out var w))
            {
                return $"on wire {w.Number}";
            }

            return "Detached";
        }

        var graphics = selection.Items.Where(i => i.Kind == EntityKind.SheetGraphic).Select(i => new SheetGraphicId(i.Id)).ToList();
        if (graphics.Count == 1)
        {
            return Strings.PropertiesGraphic;
        }

        var texts = selection.Items.Where(i => i.Kind == EntityKind.Text).Select(i => new TextNoteId(i.Id)).ToList();
        if (texts.Count == 1)
        {
            return Strings.PropertiesText;
        }

        return null;
    }

    /// <summary>SC-PROP-04: the wires of a splice, one line each.</summary>
    private PropertySection SpliceSection(DeviceId splice)
    {
        var count = _attachedStore!.Current.Wires.Values.Count(w => w.Touches(splice));
        _spliceShown = (splice, count);
        return new PropertySection(
            Strings.PropertiesSpliceWires,
            [.. Enumerable.Range(0, count).Select(i => Field(
                Strings.PropertiesWire,
                d => d.Wires.Values.Where(w => w.Touches(splice)).OrderBy(w => w.Number, StringComparer.Ordinal).Select(WireSpec).Skip(i).Take(1).ToList()))]);
    }

    /// <summary>SC-PROP-05: an off-sheet arrow: its wire, the other end, and the way it points.</summary>
    private PropertySection? OffSheetSection(ProjectDocument document, WireGraphicId id)
    {
        var sheet = document.Sheets.Values.FirstOrDefault(s => s.WireGraphics.ContainsKey(id));
        if (sheet is null || !document.Wires.ContainsKey(sheet.WireGraphics[id].WireId)
            || (sheet.WireGraphics[id].Start is not OffSheetAnchor && sheet.WireGraphics[id].End is not OffSheetAnchor))
        {
            return null;
        }

        var sheetId = sheet.Id;
        WireGraphic? Graphic(ProjectDocument d) => d.Sheets.TryGetValue(sheetId, out var s) && s.WireGraphics.TryGetValue(id, out var g) ? g : null;
        static OffSheetAnchor? Arrow(WireGraphic g) => g.Start as OffSheetAnchor ?? g.End as OffSheetAnchor;

        Direction[] directions = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];
        static string DirectionLabel(Direction direction) => direction switch
        {
            Direction.Left => Strings.PropertiesDirectionLeft,
            Direction.Right => Strings.PropertiesDirectionRight,
            Direction.Up => Strings.PropertiesDirectionUp,
            Direction.Down => Strings.PropertiesDirectionDown,
            _ => direction.ToString(),
        };

        string OtherEnd(ProjectDocument d)
        {
            if (Graphic(d) is not { } g || !d.Wires.TryGetValue(g.WireId, out var wire))
            {
                return string.Empty;
            }

            var here = (g.Start as PinGraphicAnchor ?? g.End as PinGraphicAnchor) is { } pin && d.Sheets[sheetId].Symbols.TryGetValue(pin.Symbol, out var symbol)
                ? new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin)
                : wire.A;
            var other = wire.A == here ? wire.B : wire.A;

            // Where the canvas's cross-reference says it continues, also for a break with no drawing on the far page.
            var page = _attachedStore is { } store
                ? CrossReferenceCache.For(d, store.Context.Parts).OffSheetReferences.FirstOrDefault(r => r.Graphic == id)?.Target?.SheetNumber
                : null;
            return page is { } number
                ? string.Create(CultureInfo.InvariantCulture, $"{Strings.PropertiesPage} {number} · {PinText(d, other)}")
                : PinText(d, other);
        }

        return new PropertySection(Strings.PropertiesOffSheet,
        [
            Field(Strings.PropertiesWireNumber, d => Graphic(d) is { } g && d.Wires.TryGetValue(g.WireId, out var w) ? [w.Number] : []),
            Field(Strings.PropertiesOffSheetOther, d => [OtherEnd(d)]),
            Field(Strings.PropertiesOffSheetDirection, d => Graphic(d) is { } g && Arrow(g) is { } a ? [DirectionLabel(a.Direction)] : [],
                (d, v) => Graphic(d) is { } g && Arrow(g) is { } a && directions.Where(x => DirectionLabel(x) == v).Cast<Direction?>().FirstOrDefault() is { } direction
                    ? PropertyEdit.Of([new UpdateWireGraphic(sheetId, g.Start is OffSheetAnchor
                        ? g with { Start = a with { Direction = direction } }
                        : g with { End = a with { Direction = direction } })])
                    : PropertyEdit.Invalid($"'{v}' is not a direction."),
                [.. directions.Select(DirectionLabel)]),
        ]);
    }

    private static IEnumerable<WireGraphic> DrawingsOf(ProjectDocument document, WireId wire) =>
        document.Sheets.Values.SelectMany(s => s.WireGraphics.Values).Where(g => g.WireId == wire);

    /// <summary>Manual if any drawing of the wire is, since that is what a reset would change.</summary>
    private static string RoutingOf(ProjectDocument document, WireId wire) =>
        DrawingsOf(document, wire).Any(g => g.Routing == WireRouting.Manual) ? Strings.PropertiesRoutingManual : Strings.PropertiesRoutingAuto;

    private static string SegmentsOf(ProjectDocument document, WireId wire) =>
        DrawingsOf(document, wire).FirstOrDefault(g => g.Routing == WireRouting.Manual) is { } manual
            ? (manual.Vertices.Count + 1).ToString(CultureInfo.InvariantCulture)
            : "—";

    /// <summary>Only Auto is a choice: going Manual happens by reshaping, because the router's path is not in the document.</summary>
    private static PropertyEdit ResetRouting(ProjectDocument document, List<WireId> ids) =>
        PropertyEdit.Of(document.Sheets.Values.SelectMany(sheet =>
        {
            var manual = sheet.WireGraphics.Values.Where(g => g.Routing == WireRouting.Manual && ids.Contains(g.WireId)).Select(g => g.Id).ToList();
            return manual.Count == 0 ? [] : new IDocumentCommand[] { new SetWireRouting(sheet.Id, ValueList.From(manual), WireRouting.Auto) };
        }));

    private PropertySection WireSection(List<WireId> ids)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Wire, string> value) =>
            ids.Where(d.Wires.ContainsKey).Select(id => value(d.Wires[id])).ToList();

        PropertyEdit Update(ProjectDocument d, Func<Wire, Wire> change) =>
            PropertyEdit.Of(ids.Where(d.Wires.ContainsKey).Select(id => d.Wires[id]).Select(old => (Old: old, New: change(old)))
                .Where(p => p.New != p.Old).Select(p => (IDocumentCommand)new UpdateWire(p.New)));

        static string Pin(ProjectDocument d, PinRef pin) =>
            d.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

        return new PropertySection(Title(Strings.PropertiesWire, ids.Count),
        [
            Field(Strings.PropertiesWireNumber, d => Read(d, w => w.Number),
                ids.Count == 1 ? (d, v) => string.IsNullOrWhiteSpace(v) ? PropertyEdit.Invalid("a wire needs a number.") : Update(d, w => w with { Number = v.Trim() }) : null),
            Field(Strings.PropertiesWireNumberLocked, d => Read(d, w => YesNo(w.NumberLocked)),
                (d, v) => Update(d, w => w with { NumberLocked = v == Strings.PropertiesYes }), [Strings.PropertiesNo, Strings.PropertiesYes]),
            Field(Strings.PropertiesWireFrom, d => Read(d, w => Pin(d, w.A))),
            Field(Strings.PropertiesWireTo, d => Read(d, w => Pin(d, w.B))),
            Field(Strings.PropertiesWireCsa, d => Read(d, w => w.CsaMm2.ToString(CultureInfo.InvariantCulture)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var csa) && csa > 0
                    ? Update(d, w => w with { CsaMm2 = csa }) with { Applied = () => SetLastCsa(csa) }
                    : PropertyEdit.Invalid($"'{v}' is not a cross-section in mm² (e.g. 0.5).")),
            Field(Strings.PropertiesWireColor, d => Read(d, w => w.Color),
                (d, v) => string.IsNullOrWhiteSpace(v)
                    ? PropertyEdit.Invalid("a wire needs a color.")
                    : Update(d, w => w with { Color = v.Trim().ToUpperInvariant() }) with { Applied = () => SetLastColor(v.Trim().ToUpperInvariant()) }),
            Field(Strings.PropertiesWireSignal, d => Read(d, w => w.SignalName ?? string.Empty),
                (d, v) => Update(d, w => w with { SignalName = string.IsNullOrWhiteSpace(v) ? null : v.Trim() })),
            Field(Strings.PropertiesWireMarker, d => Read(d, w => w.MarkerText ?? string.Empty),
                (d, v) => Update(d, w => w with { MarkerText = string.IsNullOrWhiteSpace(v) ? null : v.Trim() })),
            Field(Strings.PropertiesWireType, d => Read(d, w => w.WireTypePartId?.Value ?? string.Empty),
                (d, v) => string.IsNullOrWhiteSpace(v) ? Update(d, w => w with { WireTypePartId = null })
                    : PartId.TryParse(v.Trim(), out var type) ? Update(d, w => w with { WireTypePartId = type })
                    : PropertyEdit.Invalid($"'{v}' is not a valid part id (expected 'manufacturer/mpn').")),
            Field(Strings.PropertiesWireTwist, d => Read(d, w => w.TwistGroup ?? string.Empty),
                (d, v) => Update(d, w => w with { TwistGroup = string.IsNullOrWhiteSpace(v) ? null : v.Trim() })),
            Field(Strings.PropertiesWireShield, d => Read(d, w => w.ShieldGroup ?? string.Empty),
                (d, v) => Update(d, w => w with { ShieldGroup = string.IsNullOrWhiteSpace(v) ? null : v.Trim() })),
            Field(Strings.PropertiesWireRouting, d => Read(d, w => RoutingOf(d, w.Id)),
                (d, v) => v == Strings.PropertiesRoutingAuto ? ResetRouting(d, ids) : PropertyEdit.Of([]),
                [Strings.PropertiesRoutingAuto, Strings.PropertiesRoutingManual]),
            Field(Strings.PropertiesWireSegments, d => Read(d, w => SegmentsOf(d, w.Id))),
        ]);
    }

    // Symbols

    private PropertySection SymbolSection(List<SymbolInstanceId> ids)
    {
        List<(SheetId Sheet, SymbolInstance Symbol)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Symbols.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SymbolInstance, string> value) => Find(d).Select(x => value(x.Symbol)).ToList();

        PropertyEdit PerSymbol(ProjectDocument d, Func<SheetId, SymbolInstance, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Symbol)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool x)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
            }

            return PerSymbol(d, (sheet, s) =>
            {
                var delta = x ? new Point2(target - s.Position.X, 0) : new Point2(0, target - s.Position.Y);
                return delta == Point2.Origin ? null : new MoveSymbols(sheet, [s.Id], delta);
            });
        }

        return new PropertySection(Title(Strings.PropertiesSymbol, ids.Count),
        [
            Field(Strings.PropertiesSymbolDevice, d => Read(d, s => d.Devices.TryGetValue(s.DeviceId, out var device) ? device.Tag : "?")),
            VariantField(Find, Read, PerSymbol),
            .. ChannelFields(ids),
            SecondLineField(Read, PerSymbol),
            Field("X", d => Read(d, s => Mm(s.Position.X)), (d, v) => Coordinate(d, v, x: true)),
            Field("Y", d => Read(d, s => Mm(s.Position.Y)), (d, v) => Coordinate(d, v, x: false)),
            Field(Strings.PropertiesSymbolRotation, d => Read(d, s => s.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerSymbol(d, (sheet, s) => (target - (int)s.Rotation + 4) % 4 is var by and > 0 ? new RotateSymbols(sheet, [s.Id], (Rotation)by) : null)
                    : PropertyEdit.Invalid($"'{v}' is not 0, 90, 180 or 270."),
                Rotations),
            Field(Strings.PropertiesSymbolMirrored, d => Read(d, s => YesNo(s.Mirrored)),
                (d, v) => PerSymbol(d, (sheet, s) => s.Mirrored != (v == Strings.PropertiesYes) ? new MirrorSymbols(sheet, [s.Id]) : null),
                [Strings.PropertiesNo, Strings.PropertiesYes]),
        ]);
    }

    /// <summary>
    /// MD-14: for one bound symbol, a Channel row per symbol pin - the device's pins its kind fits, free ones and the
    /// current one. A change runs <see cref="BindSymbolPins"/>: wire ends move by symbol pin, one undo step.
    /// </summary>
    private IEnumerable<PropertyFieldViewModel> ChannelFields(List<SymbolInstanceId> ids)
    {
        if (ids.Count != 1 || _attachedStore is not { } store)
        {
            yield break;
        }

        var document = store.Current;
        var catalog = store.Context.Parts;
        var found = document.Sheets.Values.SelectMany(s => s.Symbols.Values.Where(x => x.Id == ids[0]).Select(x => (Sheet: s.Id, Symbol: x))).FirstOrDefault();
        if (found.Symbol is not { Library: { } library } symbol
            || !SymbolResolver.TryResolveLibrary(document, catalog, library, out var drawing)
            || !document.Devices.TryGetValue(symbol.DeviceId, out var device)
            || !PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            yield break;
        }

        var free = Dcad.Engine.Devices.DeviceFunctions.Of(document, catalog, device.Id).Where(p => p.Role is null && p.IsFree).Select(p => p.Pins[0]).ToHashSet();
        foreach (var pin in drawing.Pins)
        {
            var symbolPin = pin.Id;
            string Label(LocalPinRef p) => PartPins.FindPinDef(part, p)?.Io is { ChannelName.Length: > 0 } io ? $"{p}  {io.ChannelName}" : p.ToString();
            var options = PartPins.Enumerate(part, device.DynamicPinCount)
                .Where(p => (free.Contains(p) || symbol.Binding.Values.Contains(p))
                    && (pin.IoKind is not { } kind || PartPins.FindPinDef(part, p)?.Io is { } io && io.Supports(kind)))
                .ToDictionary(Label, p => p, StringComparer.Ordinal);
            var none = Dcad.Modules.Schematic.SchematicStrings.ChannelNone;
            yield return Field(
                Dcad.Modules.Schematic.SchematicStrings.PropertiesChannel.Replace("{0}", symbolPin, StringComparison.Ordinal),
                d => [d.Sheets.TryGetValue(found.Sheet, out var s) && s.Symbols.TryGetValue(symbol.Id, out var now) && now.Binding.TryGetValue(symbolPin, out var at) ? Label(at) : none],
                (d, v) =>
                {
                    if (!d.Sheets.TryGetValue(found.Sheet, out var s) || !s.Symbols.TryGetValue(symbol.Id, out var now))
                    {
                        return PropertyEdit.Of([]);
                    }

                    var binding = v == none
                        ? now.Binding.Remove(symbolPin)
                        : options.TryGetValue(v, out var target) ? now.Binding.SetItem(symbolPin, target) : now.Binding;
                    return binding == now.Binding ? PropertyEdit.Of([]) : PropertyEdit.Of([new BindSymbolPins(found.Sheet, symbol.Id, now.DeviceId, library, binding)]);
                },
                pin.Optional ? [.. options.Keys, none] : [.. options.Keys]);
        }
    }

    /// <summary>SY-22: the roles every selected symbol can draw; a symbol with none has only the generated one.</summary>
    private PropertyFieldViewModel VariantField(
        Func<ProjectDocument, List<(SheetId Sheet, SymbolInstance Symbol)>> find,
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        string Label(string? role) => role ?? Strings.PropertiesVariantGenerated;
        IReadOnlyList<string> Roles(ProjectDocument d, SymbolInstance s) =>
            _attachedStore is { } store && d.Devices.TryGetValue(s.DeviceId, out var device) && PartResolver.TryResolve(d, store.Context.Parts, device.PartId, out var part)
                ? SymbolResolver.Roles(d, store.Context.Parts, part)
                : [];

        var document = _attachedStore!.Current;
        var shared = find(document).Select(x => Roles(document, x.Symbol)).Aggregate((IEnumerable<string>?)null, (all, roles) => all is null ? roles : all.Intersect(roles))?.ToList() ?? [];
        return Field(
            Strings.PropertiesSymbolVariant,
            d => read(d, s => Label(s.SymbolId)),
            (d, v) => perSymbol(d, (sheet, s) =>
            {
                var role = v == Strings.PropertiesVariantGenerated ? null : v;
                return s.SymbolId == role ? null : new SetSymbolVariant(sheet, s.Id, role);
            }),
            [.. shared, Strings.PropertiesVariantGenerated]);
    }

    /// <summary>SY-14: an optional second text line under the tag.</summary>
    private PropertyFieldViewModel SecondLineField(
        Func<ProjectDocument, Func<SymbolInstance, string>, IReadOnlyList<string>> read,
        Func<ProjectDocument, Func<SheetId, SymbolInstance, IDocumentCommand?>, PropertyEdit> perSymbol)
    {
        string Label(string? line) => line switch
        {
            SymbolTexts.SecondLineDescription => Strings.PropertiesSecondLineDescription,
            SymbolTexts.SecondLinePart => Strings.PropertiesSecondLinePart,
            SymbolTexts.SecondLineValue => Strings.PropertiesSecondLineValue,
            _ => Strings.PropertiesSecondLineNone,
        };

        // A device whose part is derived from a template shows its value unless the symbol chose another line (SF-04).
        bool DeviceHasValue(ProjectDocument d, SymbolInstance s) =>
            d.Devices.TryGetValue(s.DeviceId, out var device) && ValueOf(d, device) is { Part.DerivedFrom: not null };

        return Field(
            Strings.PropertiesSymbolSecondLine,
            d => read(d, s => Label(SymbolTexts.EffectiveSecondLine(s, DeviceHasValue(d, s)))),
            (d, v) => perSymbol(d, (_, s) =>
            {
                var line = v == Strings.PropertiesSecondLineDescription ? SymbolTexts.SecondLineDescription
                    : v == Strings.PropertiesSecondLinePart ? SymbolTexts.SecondLinePart
                    : v == Strings.PropertiesSecondLineValue ? SymbolTexts.SecondLineValue
                    : null;
                var hasValue = DeviceHasValue(d, s);
                if (SymbolTexts.EffectiveSecondLine(s, hasValue) == line)
                {
                    return null;
                }

                var stored = line ?? (hasValue ? SymbolTexts.SecondLineNone : null);
                return new SetExtensionData(EntityRef.Of(s.Id), SymbolTexts.SecondLineKey, stored is null ? null : $"\"{stored}\"");
            }),
            [Strings.PropertiesSecondLineNone, Strings.PropertiesSecondLineDescription, Strings.PropertiesSecondLinePart, Strings.PropertiesSecondLineValue]);
    }

    // Texts (SC-PROP-07)

    private static readonly string[] TextHeights = ["1.8", "2.5", "3.5", "5.0", "7.0"];
    private static readonly string[] Alignments = ["Left", "Center", "Right"];

    private PropertySection TextSection(List<TextNoteId> ids)
    {
        List<(SheetId Sheet, TextNote Note)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Texts.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<TextNote, string> value) => Find(d).Select(x => value(x.Note)).ToList();

        PropertyEdit PerText(ProjectDocument d, Func<SheetId, TextNote, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Note)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
            }

            return PerText(d, (sheet, t) =>
            {
                var delta = isX ? new Point2(target - t.Position.X, 0) : new Point2(0, target - t.Position.Y);
                return delta == Point2.Origin ? null : new MoveSheetItems(sheet, ValueList.From([EntityRef.Of(t.Id)]), delta);
            });
        }

        return new PropertySection(Title(Strings.PropertiesText, ids.Count),
        [
            Field(Strings.PropertiesText, d => Read(d, t => t.Text),
                (d, v) => PerText(d, (sheet, t) => t.Text == v ? null : new UpdateText(sheet, t with { Text = v }))),
            Field(Strings.PropertiesHeight, d => Read(d, t => Mm(t.HeightMm)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0
                    ? PerText(d, (sheet, t) => Math.Abs(t.HeightMm - h) < 1e-6 ? null : new UpdateText(sheet, t with { HeightMm = h }))
                    : PropertyEdit.Invalid($"'{v}' is not a height in mm."),
                TextHeights),
            Field(Strings.PropertiesAlign, d => Read(d, t => t.HAlign.ToString()),
                (d, v) => Enum.TryParse<HorizontalAlign>(v, true, out var a)
                    ? PerText(d, (sheet, t) => t.HAlign == a ? null : new UpdateText(sheet, t with { HAlign = a }))
                    : PropertyEdit.Invalid($"'{v}' is not a valid alignment."),
                Alignments),
            Field(Strings.PropertiesSymbolRotation, d => Read(d, t => t.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerText(d, (sheet, t) => (int)t.Rotation == target ? null : new UpdateText(sheet, t with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid($"'{v}' is not 0, 90, 180 or 270."),
                Rotations),
            Field(Strings.PropertiesBold, d => Read(d, t => YesNo(t.Bold)),
                (d, v) => PerText(d, (sheet, t) => t.Bold == (v == Strings.PropertiesYes) ? null : new UpdateText(sheet, t with { Bold = v == Strings.PropertiesYes })),
                [Strings.PropertiesNo, Strings.PropertiesYes]),
            Field(Strings.PropertiesItalic, d => Read(d, t => YesNo(t.Italic)),
                (d, v) => PerText(d, (sheet, t) => t.Italic == (v == Strings.PropertiesYes) ? null : new UpdateText(sheet, t with { Italic = v == Strings.PropertiesYes })),
                [Strings.PropertiesNo, Strings.PropertiesYes]),
            Field(Strings.PropertiesFrame, d => Read(d, t => YesNo(t.Framed)),
                (d, v) => PerText(d, (sheet, t) => t.Framed == (v == Strings.PropertiesYes) ? null : new UpdateText(sheet, t with { Framed = v == Strings.PropertiesYes })),
                [Strings.PropertiesNo, Strings.PropertiesYes]),
            Field("X", d => Read(d, t => Mm(t.Position.X)), (d, v) => Coordinate(d, v, isX: true)),
            Field("Y", d => Read(d, t => Mm(t.Position.Y)), (d, v) => Coordinate(d, v, isX: false)),
        ]);
    }

    // Signal labels (SC-PROP-06)

    private static readonly string[] LabelHeights = ["1.8", "2.5", "3.5"];

    private PropertySection LabelSection(List<SignalLabelId> ids)
    {
        List<(SheetId Sheet, SignalLabel Label)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Labels.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SignalLabel, string> value) => Find(d).Select(x => value(x.Label)).ToList();

        PropertyEdit PerLabel(ProjectDocument d, Func<SheetId, SignalLabel, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Label)).OfType<IDocumentCommand>());

        PropertyEdit Coordinate(ProjectDocument d, string v, bool isX)
        {
            if (!double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                return PropertyEdit.Invalid($"'{v}' is not a coordinate in mm.");
            }

            return PerLabel(d, (sheet, l) =>
            {
                var delta = isX ? new Point2(target - l.Position.X, 0) : new Point2(0, target - l.Position.Y);
                return delta == Point2.Origin ? null : new MoveSheetItems(sheet, ValueList.From([EntityRef.Of(l.Id)]), delta);
            });
        }

        return new PropertySection(Title(Strings.PropertiesLabel, ids.Count),
        [
            Field(Strings.PropertiesSignal, d => Read(d, l => l.SignalName),
                (d, v) => string.IsNullOrWhiteSpace(v)
                    ? PropertyEdit.Invalid("A signal name cannot be empty.")
                    : PerLabel(d, (sheet, l) => l.SignalName == v.Trim() ? null : new UpdateLabel(sheet, l with { SignalName = v.Trim() }))),
            Field(Strings.PropertiesHeight, d => Read(d, l => Mm(l.HeightMm)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0
                    ? PerLabel(d, (sheet, l) => Math.Abs(l.HeightMm - h) < 1e-6 ? null : new UpdateLabel(sheet, l with { HeightMm = h }))
                    : PropertyEdit.Invalid($"'{v}' is not a height in mm."),
                LabelHeights),
            Field(Strings.PropertiesSymbolRotation, d => Read(d, l => l.Rotation.ToDegrees().ToString(CultureInfo.InvariantCulture)),
                (d, v) => Array.IndexOf(Rotations, v) is var target and >= 0
                    ? PerLabel(d, (sheet, l) => (int)l.Rotation == target ? null : new UpdateLabel(sheet, l with { Rotation = (Rotation)target }))
                    : PropertyEdit.Invalid($"'{v}' is not 0, 90, 180 or 270."),
                Rotations),
            Field(Strings.PropertiesNet, d => Read(d, l => l.AttachedWireId is { } wid && d.Wires.TryGetValue(wid, out var w) ? (w.SignalName ?? w.Number) : "—")),
            Field("X", d => Read(d, l => Mm(l.Position.X)), (d, v) => Coordinate(d, v, isX: true)),
            Field("Y", d => Read(d, l => Mm(l.Position.Y)), (d, v) => Coordinate(d, v, isX: false)),
        ]);
    }

    // Sheet Graphics (SC-PROP-08)

    private static readonly string[] LineWidths = ["0.25", "0.35", "0.50", "0.70", "1.00"];
    private static readonly string[] DashStyles = ["Solid", "Dash", "Dot", "DashDot"];

    private PropertySection GraphicSection(List<SheetGraphicId> ids)
    {
        List<(SheetId Sheet, SheetGraphic Graphic)> Find(ProjectDocument d) =>
            d.Sheets.Values.SelectMany(s => s.Graphics.Values.Where(x => ids.Contains(x.Id)).Select(x => (s.Id, x))).ToList();

        IReadOnlyList<string> Read(ProjectDocument d, Func<SheetGraphic, string> value) => Find(d).Select(x => value(x.Graphic)).ToList();

        PropertyEdit PerGraphic(ProjectDocument d, Func<SheetId, SheetGraphic, IDocumentCommand?> command) =>
            PropertyEdit.Of(Find(d).Select(x => command(x.Sheet, x.Graphic)).OfType<IDocumentCommand>());

        return new PropertySection(Title(Strings.PropertiesGraphic, ids.Count),
        [
            Field(Strings.PropertiesShapeKind, d => Read(d, g => PrimitiveName(g.Primitive))),
            Field(Strings.PropertiesLineWidth, d => Read(d, g => Mm(g.Primitive.Style?.StrokeWidthMm ?? 0.25)),
                (d, v) => double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && w > 0
                    ? PerGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { StrokeWidthMm = w } } }))
                    : PropertyEdit.Invalid($"'{v}' is not a width in mm."),
                LineWidths),
            Field(Strings.PropertiesDash, d => Read(d, g => (g.Primitive.Style?.Dash ?? DashStyle.Solid).ToString()),
                (d, v) => Enum.TryParse<DashStyle>(v, true, out var ds)
                    ? PerGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Dash = ds == DashStyle.Solid ? null : ds } } }))
                    : PropertyEdit.Invalid($"'{v}' is not a valid dash style."),
                DashStyles),
            Field(Strings.PropertiesStroke, d => Read(d, g => g.Primitive.Style?.Stroke is { } s ? $"#{s:X6}" : string.Empty),
                (d, v) => ParseColorEdit(d, v, (g, color) => g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Stroke = color } } }, PerGraphic, allowNone: false)),
            Field(Strings.PropertiesFill, d => Read(d, g => g.Primitive.Style?.Fill is { } f ? $"#{f:X6}" : "None"),
                (d, v) => ParseColorEdit(d, v, (g, color) => g with { Primitive = g.Primitive with { Style = (g.Primitive.Style ?? new PrimitiveStyle()) with { Fill = color } } }, PerGraphic, allowNone: true)),
        ]);
    }

    private static PropertyEdit ParseColorEdit(
        ProjectDocument d,
        string input,
        Func<SheetGraphic, uint?, SheetGraphic> updater,
        Func<ProjectDocument, Func<SheetId, SheetGraphic, IDocumentCommand?>, PropertyEdit> perGraphic,
        bool allowNone)
    {
        var trimmed = input.Trim();
        if (allowNone && (trimmed.Equals("None", StringComparison.OrdinalIgnoreCase) || trimmed.Length == 0))
        {
            return perGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, updater(g, null)));
        }

        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
        }

        if (uint.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return perGraphic(d, (sheet, g) => new UpdateSheetGraphic(sheet, updater(g, rgb)));
        }

        return PropertyEdit.Invalid($"'{input}' is not a valid hex color (e.g. #FF0000).");
    }

    private static string PrimitiveName(Primitive p) => p switch
    {
        RectanglePrimitive => "Rectangle",
        CirclePrimitive => "Circle",
        EllipsePrimitive => "Ellipse",
        LinePrimitive => "Line",
        PolylinePrimitive => "Polyline",
        ArcPrimitive => "Arc",
        PathPrimitive => "Path",
        TextPrimitive => "Text",
        _ => p.GetType().Name,
    };

    // Sheet

    private PropertySection SheetSection(SheetId id)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Sheet, string> value) =>
            d.Sheets.TryGetValue(id, out var sheet) ? [value(sheet)] : [];

        PropertyEdit UpdateTbField(ProjectDocument d, string fieldKey, string val)
        {
            if (!d.Sheets.TryGetValue(id, out var sheet))
            {
                return PropertyEdit.Of([]);
            }

            var current = sheet.TitleBlock.TryGetValue(fieldKey, out var cur) ? cur : string.Empty;
            if (string.Equals(current, val.Trim(), StringComparison.Ordinal))
            {
                return PropertyEdit.Of([]);
            }

            var updatedSheet = sheet with
            {
                TitleBlock = sheet.TitleBlock.SetItem(fieldKey, val.Trim()),
            };
            return PropertyEdit.Of([new UpdateSheet(updatedSheet)]);
        }

        return new PropertySection(Strings.PropertiesSheet,
        [
            Field(Strings.PropertiesSheetNumber, d => Read(d, s => s.Number.ToString(CultureInfo.InvariantCulture))),
            Field(Strings.PropertiesSheetTitle, d => Read(d, s => s.Title),
                (d, v) => d.Sheets.TryGetValue(id, out var sheet) && sheet.Title != v.Trim() ? PropertyEdit.Of([new RenameSheet(id, v.Trim())]) : PropertyEdit.Of([])),
            Field(Strings.PropertiesSheetTemplate, d => Read(d, s => s.TemplateId)),
            Field(Strings.PropertiesSheetDrawnBy, d => Read(d, s => s.TitleBlock.TryGetValue("CreatedBy", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "CreatedBy", v)),
            Field(Strings.PropertiesSheetCheckedBy, d => Read(d, s => s.TitleBlock.TryGetValue("CheckedBy", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "CheckedBy", v)),
            Field(Strings.PropertiesSheetDate, d => Read(d, s => s.TitleBlock.TryGetValue("DateOfIssue", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "DateOfIssue", v)),
            Field(Strings.PropertiesSheetRevision, d => Read(d, s => s.TitleBlock.TryGetValue("Revision", out var v) ? v : string.Empty),
                (d, v) => UpdateTbField(d, "Revision", v)),
        ]);
    }

    private void SetLastCsa(double csa)
    {
        if (_wireDefaults is not null)
        {
            _wireDefaults.LastCsaMm2 = csa;
        }
    }

    private void SetLastColor(string color)
    {
        if (_wireDefaults is not null)
        {
            _wireDefaults.LastColor = color;
        }
    }

    private static string YesNo(bool value) => value ? Strings.PropertiesYes : Strings.PropertiesNo;

    private static string Mm(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);
}
