// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser.Details;

/// <summary>What a details tab may use: the index, the open project, the catalog and two ways out (show devices, select an
/// entry) the manager gives - a tab never reaches the host or another region itself (D-70).</summary>
public sealed record DetailContext(
    LibraryIndex Index,
    ProjectDocument? Project,
    IPartCatalog Catalog,
    Action<IReadOnlyCollection<DeviceId>> ShowDevices,
    Action<LibraryEntry> Select);

/// <summary>One tab of the details pane (D-67). The view picks a template by the section's type.</summary>
public abstract class DetailSection : ObservableObject
{
    public abstract string Id { get; }

    public abstract string Title { get; }

    /// <summary>A count shown after the title (functions, uses), empty for none.</summary>
    public virtual string Count => string.Empty;
}

public sealed record DetailField(string Label, string Value);

public sealed class GeneralSection(IReadOnlyList<DetailField> fields) : DetailSection
{
    public override string Id => "general";

    public override string Title => LibraryStrings.TabGeneral;

    public IReadOnlyList<DetailField> Fields { get; } = fields;
}

public sealed record PinRow(string Pin, string Name, string MaxCurrent);

public sealed class PinsSection(IReadOnlyList<PinRow> rows) : DetailSection
{
    public override string Id => "pins";

    public override string Title => LibraryStrings.TabPins;

    public IReadOnlyList<PinRow> Rows { get; } = rows;
}

public sealed record FunctionRow(string Role, string Symbol, SymbolDef? Preview);

public sealed class FunctionsSection(IReadOnlyList<FunctionRow> rows) : DetailSection
{
    public static string Hint => LibraryStrings.FunctionsHint;

    public override string Id => "functions";

    public override string Title => LibraryStrings.TabFunctions;

    public override string Count => Rows.Count.ToString(CultureInfo.CurrentCulture);

    public IReadOnlyList<FunctionRow> Rows { get; } = rows;
}

public sealed record AttributeRow(string Name, string Value);

public sealed class AttributesSection(IReadOnlyList<AttributeRow> rows) : DetailSection
{
    public override string Id => "attributes";

    public override string Title => LibraryStrings.TabAttributes;

    public IReadOnlyList<AttributeRow> Rows { get; } = rows;

    public bool IsEmpty => Rows.Count == 0;
}

public sealed record UsageRow(string Tag, string Where, IReadOnlyCollection<DeviceId> Devices);

public sealed partial class UsedInSection(IReadOnlyList<UsageRow> rows, string note, Action<IReadOnlyCollection<DeviceId>> show) : DetailSection
{
    public override string Id => "used";

    public override string Title => LibraryStrings.TabUsedIn;

    public override string Count => Rows.Count.ToString(CultureInfo.CurrentCulture);

    public IReadOnlyList<UsageRow> Rows { get; } = rows;

    /// <summary>The line under the rows: how to use them, or why there are none.</summary>
    public string Note { get; } = note;

    [RelayCommand]
    private void Show(UsageRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        show(row.Devices);
    }
}

public sealed record EntryLink(string Title, LibraryEntry Entry);

public sealed partial class UsedBySection(IReadOnlyList<EntryLink> links, Action<LibraryEntry> select) : DetailSection
{
    public override string Id => "usedby";

    public override string Title => LibraryStrings.TabUsedBy;

    public override string Count => Links.Count.ToString(CultureInfo.CurrentCulture);

    public IReadOnlyList<EntryLink> Links { get; } = links;

    public bool IsEmpty => Links.Count == 0;

    [RelayCommand]
    private void Open(EntryLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        select(link.Entry);
    }
}

/// <summary>
/// The tabs of an entry, in order. D-70: adding a tab is adding one factory here and one data template in the view; a
/// factory returns null when its tab does not apply to the entry.
/// </summary>
public static class DetailSections
{
    private static readonly Func<LibraryEntry, DetailContext, DetailSection?>[] Factories =
    [
        PartGeneral, Pins, Functions, Attributes, UsedIn, SymbolGeneral, UsedBy,
    ];

    private static ProjectDocument EmptyDocument { get; } = ProjectDocument.Create("library", DateTimeOffset.UnixEpoch);

    public static IReadOnlyList<DetailSection> For(LibraryEntry entry, DetailContext context)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(context);
        return [.. Factories.Select(f => f(entry, context)).OfType<DetailSection>()];
    }

    private static GeneralSection? PartGeneral(LibraryEntry entry, DetailContext context) =>
        entry.Part is not { } part ? null : new GeneralSection(
        [
            new(LibraryStrings.FieldMpn, part.Mpn),
            new(LibraryStrings.FieldMaker, Dash(part.Manufacturer)),
            new(LibraryStrings.FieldDescription, Dash(part.Description)),
            new(LibraryStrings.FieldCategory, CategoryNames.Of(part.Category)),
            new(LibraryStrings.FieldValue, Dash(entry.Value)),
            new(LibraryStrings.FieldId, part.Id.Value),
            new(LibraryStrings.FieldStatus, StatusTexts.Of(entry.Status)),
            new(LibraryStrings.FieldRevision, part.Revision.ToString(CultureInfo.CurrentCulture)),
            new(LibraryStrings.FieldLibrary, context.Index.SourceName(entry.SourceId)),
            new(LibraryStrings.FieldAlsoIn, AlsoIn(entry, context.Index)),
        ]);

    private static PinsSection? Pins(LibraryEntry entry, DetailContext context) =>
        entry.Part is not { } part ? null : new PinsSection(
        [
            .. part.Ports.SelectMany(port => port.Pins.Select(pin => new PinRow(
                port.Id + "." + pin.Id,
                pin.Name,
                pin.MaxCurrentA is { } amps ? amps.ToString("0.##", CultureInfo.CurrentCulture) : string.Empty))),
        ]);

    private static FunctionsSection? Functions(LibraryEntry entry, DetailContext context)
    {
        if (entry.Part is not { } part)
        {
            return null;
        }

        var document = context.Project ?? EmptyDocument;
        var maps = SymbolResolver.Maps(document, context.Catalog, part);
        return new FunctionsSection(maps.Count == 0
            ? [new FunctionRow(LibraryStrings.GeneratedBox, string.Empty, Previews.Generated(part))]
            : [.. maps.Select(m => new FunctionRow(m.Role, m.Symbol.Value, SymbolResolver.Find(document, context.Catalog, part, m.Role)))]);
    }

    private static AttributesSection? Attributes(LibraryEntry entry, DetailContext context) =>
        entry.Part is not { } part ? null : new AttributesSection(
        [
            .. part.Attributes.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => new AttributeRow(a.Key, a.Value)),
        ]);

    private static UsedInSection? UsedIn(LibraryEntry entry, DetailContext context)
    {
        if (entry.Part is not { } part)
        {
            return null;
        }

        if (context.Project is not { } project)
        {
            return new UsedInSection([], LibraryStrings.NoProject, context.ShowDevices);
        }

        var rows = new List<UsageRow>();
        foreach (var device in project.Devices.Values.Where(d => d.PartId == part.Id).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var pages = project.Sheets.Values.Where(s => s.Symbols.Values.Any(y => y.DeviceId == device.Id)).Select(s => s.Number).Order().ToList();
            var where = pages.Count == 0 ? LibraryStrings.NotPlaced
                : LibraryStrings.Format(LibraryStrings.OnPages, string.Join(", ", pages.Select(p => p.ToString(CultureInfo.CurrentCulture))));
            rows.Add(new UsageRow(device.Tag, where, [device.Id]));
        }

        return new UsedInSection(rows, rows.Count == 0 ? LibraryStrings.NotUsed : LibraryStrings.UsedInHint, context.ShowDevices);
    }

    private static GeneralSection? SymbolGeneral(LibraryEntry entry, DetailContext context) =>
        entry.Symbol is not { } symbol ? null : new GeneralSection(
        [
            new(LibraryStrings.FieldName, entry.Title),
            new(LibraryStrings.FieldId, symbol.Id.Value),
            new(LibraryStrings.FieldDescription, Dash(symbol.Description)),
            new(LibraryStrings.FieldCategory, symbol.Category is { } c ? CategoryNames.Of(c) : "—"),
            new(LibraryStrings.FieldPins, symbol.Pins.Count.ToString(CultureInfo.CurrentCulture)),
            new(LibraryStrings.FieldKeywords, symbol.Keywords.Count == 0 ? "—" : string.Join(", ", symbol.Keywords)),
            new(LibraryStrings.FieldRevision, symbol.Revision.ToString(CultureInfo.CurrentCulture)),
            new(LibraryStrings.FieldLibrary, context.Index.SourceName(entry.SourceId)),
        ]);

    private static UsedBySection? UsedBy(LibraryEntry entry, DetailContext context) =>
        entry.Symbol is null ? null : new UsedBySection(
        [
            .. context.Index.Parts.Where(p => !p.IsShadowed && p.Part!.SymbolMaps.Any(m => m.Symbol.Value == entry.Id))
                .Select(p => new EntryLink(p.Title, p)),
        ], context.Select);

    private static string AlsoIn(LibraryEntry entry, LibraryIndex index)
    {
        var others = index.Of(entry.Kind).Where(e => e.Id == entry.Id && e.SourceId != entry.SourceId).Select(e => index.SourceName(e.SourceId)).ToList();
        return others.Count == 0 ? "—" : string.Join(", ", others);
    }

    private static string Dash(string text) => string.IsNullOrWhiteSpace(text) ? "—" : text;
}
