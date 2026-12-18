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

/// <summary>A tab whose fields can be edited in place (D-68).</summary>
public interface IEditableSection
{
    IReadOnlyList<EditField> Fields { get; }
}

public sealed record CategoryChoice(string Value, string Label);

/// <summary>One field of a tab: read-only, or edited in place (D-68) with what it was before, so the save bar knows what
/// changed. A category field is a choice.</summary>
public sealed partial class EditField : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty), nameof(SelectedChoice))]
    private string _value;

    public EditField(string key, string label, string value, bool isEditable, IReadOnlyList<CategoryChoice>? choices = null)
    {
        Key = key;
        Label = label;
        _value = value;
        Original = value;
        IsEditable = isEditable;
        Choices = choices;
    }

    public event EventHandler? Edited;

    public string Key { get; }

    public string Label { get; }

    public string Original { get; private set; }

    public bool IsEditable { get; }

    public bool IsReadOnly => !IsEditable;

    public IReadOnlyList<CategoryChoice>? Choices { get; }

    public bool IsChoice => Choices is not null && IsEditable;

    /// <summary>Edited as text; a read-only field is shown as plain text.</summary>
    public bool IsTyped => IsEditable && !IsChoice;

    public CategoryChoice? SelectedChoice
    {
        get => Choices?.FirstOrDefault(c => c.Value == Value);
        set
        {
            if (value is not null)
            {
                Value = value.Value;
            }
        }
    }

    public bool IsDirty => IsEditable && Value != Original;

    /// <summary>The value is saved: it is what the field was.</summary>
    public void Accept() => Original = Value;

    partial void OnValueChanged(string value) => Edited?.Invoke(this, EventArgs.Empty);
}

public sealed class GeneralSection(IReadOnlyList<EditField> fields) : DetailSection, IEditableSection
{
    public override string Id => "general";

    public override string Title => LibraryStrings.TabGeneral;

    public IReadOnlyList<EditField> Fields { get; } = fields;
}

public sealed record PinRow(string Pin, string Name, string MaxCurrent, PinRole Role = PinRole.Signal)
{
    /// <summary>CR-17: the pin's kind as a tag - power, ground, bus or signal.</summary>
    public string FunctionText => Dcad.Modules.Library.PartEditor.Editor.PinSection.PinFunctionName(Role);

    public bool IsPower => Role == PinRole.Power;

    public bool IsGround => Role is PinRole.Ground or PinRole.Shield;

    public bool IsBus => Role is PinRole.CanH or PinRole.CanL or PinRole.LinBus;
}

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

public sealed class AttributesSection(IReadOnlyList<EditField> fields) : DetailSection, IEditableSection
{
    public override string Id => "attributes";

    public override string Title => LibraryStrings.TabAttributes;

    public IReadOnlyList<EditField> Fields { get; } = fields;

    public bool IsEmpty => Fields.Count == 0;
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
    public const string Mpn = "mpn";
    public const string Maker = "maker";
    public const string Description = "description";
    public const string Category = "category";
    public const string AttributePrefix = "attr:";

    private static readonly Func<LibraryEntry, DetailContext, DetailSection?>[] Factories =
    [
        PartGeneral, Pins, Functions, Attributes, UsedIn, SymbolGeneral, UsedBy,
    ];

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectDocument, Dictionary<DeviceId, List<int>>> PagesCache = new();

    private static ProjectDocument EmptyDocument { get; } = ProjectDocument.Create("library", DateTimeOffset.UnixEpoch);

    public static IReadOnlyList<DetailSection> For(LibraryEntry entry, DetailContext context)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(context);
        return [.. Factories.Select(f => f(entry, context)).OfType<DetailSection>()];
    }

    /// <summary>D-68: a part shown as it is held (not hidden) by the project or a user library that can be written.</summary>
    public static bool CanEdit(LibraryEntry entry, LibraryIndex index)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(index);
        return entry.Part is not null && !entry.IsShadowed
            && index.Source(entry.SourceId) is { Role: SourceRole.Project or SourceRole.User, IsReadOnly: false, IsMissing: false };
    }

    /// <summary>The part with the edited fields of these sections applied.</summary>
    public static Part Apply(Part part, IEnumerable<EditField> fields)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(fields);
        var attributes = part.Properties.ToDictionary(a => a.Key, a => a.Value, StringComparer.Ordinal);
        foreach (var field in fields.Where(f => f.IsDirty))
        {
            switch (field.Key)
            {
                case Mpn:
                    part = part with { Mpn = field.Value.Trim() };
                    break;
                case Maker:
                    part = part with { Manufacturer = field.Value.Trim() };
                    break;
                case Description:
                    part = part with { Description = field.Value.Trim() };
                    break;
                case Category:
                    part = part with { Group = ProductGroupId.Parse(field.Value) };
                    break;
                default:
                    if (field.Key.StartsWith(AttributePrefix, StringComparison.Ordinal))
                    {
                        attributes[field.Key[AttributePrefix.Length..]] = field.Value.Trim();
                    }

                    break;
            }
        }

        return part with { Properties = Dcad.Core.Collections.ValueDictionary.Create(attributes) };
    }

    private static GeneralSection? PartGeneral(LibraryEntry entry, DetailContext context)
    {
        if (entry.Part is not { } part)
        {
            return null;
        }

        var edit = CanEdit(entry, context.Index);
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        IReadOnlyList<CategoryChoice> categories =
        [
            .. context.Index.Parts.Select(p => p.Part?.Group).OfType<ProductGroupId>().Append(part.Group).Distinct()
                .Select(c => new CategoryChoice(c.Value, CategoryNames.Of(context.Catalog, c))).OrderBy(c => c.Label, order),
        ];
        return new GeneralSection(
        [
            new(Mpn, LibraryStrings.FieldMpn, part.Mpn, edit),
            new(Maker, LibraryStrings.FieldMaker, part.Manufacturer, edit),
            new(Description, LibraryStrings.FieldDescription, part.Description, edit),
            new(Category, LibraryStrings.FieldCategory, edit ? part.Group.Value : CategoryNames.Of(context.Catalog, part.Group), edit, edit ? categories : null),
            new("value", LibraryStrings.FieldValue, Dash(entry.Value), isEditable: false),
            new("id", LibraryStrings.FieldId, part.Id.Value, isEditable: false),
            new("status", LibraryStrings.FieldStatus, StatusTexts.Of(entry.Status), isEditable: false),
            new("revision", LibraryStrings.FieldRevision, part.Revision.ToString(CultureInfo.CurrentCulture), isEditable: false),
            new("library", LibraryStrings.FieldLibrary, context.Index.SourceName(entry.SourceId), isEditable: false),
            new("alsoin", LibraryStrings.FieldAlsoIn, AlsoIn(entry, context.Index), isEditable: false),
        ]);
    }

    private static PinsSection? Pins(LibraryEntry entry, DetailContext context) =>
        entry.Part is not { } part ? null : new PinsSection(
        [
            .. PartPins.Fixed(part).Select(p => new PinRow(
                p.Pin.ToString(),
                p.Definition.Name,
                p.Definition.MaxCurrentA is { } amps ? amps.ToString("0.##", CultureInfo.CurrentCulture) : string.Empty,
                p.Definition.Role)),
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
            : [.. maps.Select(m => new FunctionRow(m.Id, SymbolResolver.SymbolOf(document, context.Catalog, m)?.Value ?? string.Empty, SymbolResolver.Find(document, context.Catalog, part, m.Id)))]);
    }

    private static AttributesSection? Attributes(LibraryEntry entry, DetailContext context)
    {
        if (entry.Part is not { } part)
        {
            return null;
        }

        var edit = CanEdit(entry, context.Index);
        return new AttributesSection(
        [
            .. part.Properties.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => new EditField(AttributePrefix + a.Key, a.Key, a.Value, edit)),
        ]);
    }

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

        var pagesOf = PagesOfDevices(project);
        var rows = new List<UsageRow>();
        foreach (var device in project.Devices.Values.Where(d => DeviceParts.Uses(d, part.Id)).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var pages = pagesOf.TryGetValue(device.Id, out var drawn) ? drawn : [];
            var where = pages.Count == 0 ? LibraryStrings.NotPlaced
                : LibraryStrings.Format(LibraryStrings.OnPages, string.Join(", ", pages.Select(p => p.ToString(CultureInfo.CurrentCulture))));
            rows.Add(new UsageRow(device.Tag, where, [device.Id]));
        }

        return new UsedInSection(rows, rows.Count == 0 ? LibraryStrings.NotUsed : LibraryStrings.UsedInHint, context.ShowDevices);
    }

    private static GeneralSection? SymbolGeneral(LibraryEntry entry, DetailContext context) =>
        entry.Symbol is not { } symbol ? null : new GeneralSection(
        [
            new("id", LibraryStrings.FieldId, symbol.Id.Value, isEditable: false),
            new("name", LibraryStrings.FieldName, entry.Title, isEditable: false),
            new(Description, LibraryStrings.FieldDescription, Dash(symbol.Description), isEditable: false),
            new("function", LibraryStrings.FieldFunctionType, Dash(entry.FunctionName), isEditable: false),
            new("pins", LibraryStrings.FieldPins, PinsText(symbol), isEditable: false),
            new("prefix", LibraryStrings.FieldTagPrefix, "-" + entry.TagPrefix, isEditable: false),
            new("variant", LibraryStrings.ColumnVariant, entry.Variant, isEditable: false),
            new("standard", LibraryStrings.FieldStandard, Dash(SymbolFacts.StandardOf(symbol.Id) ?? string.Empty), isEditable: false),
            new("keywords", LibraryStrings.FieldKeywords, symbol.Keywords.Count == 0 ? "—" : string.Join(", ", symbol.Keywords), isEditable: false),
            new("library", LibraryStrings.FieldLibrary, context.Index.SourceName(entry.SourceId), isEditable: false),
            new("revision", LibraryStrings.FieldRevision, symbol.Revision.ToString(CultureInfo.CurrentCulture), isEditable: false),
        ]);

    private static string PinsText(LibrarySymbol symbol)
    {
        const int Named = 12;
        var names = string.Join(", ", symbol.Pins.Take(Named).Select(p => p.Id)) + (symbol.Pins.Count > Named ? ", …" : string.Empty);
        return symbol.Pins.Count.ToString(CultureInfo.CurrentCulture) + (names.Length > 0 ? $" ({names})" : string.Empty);
    }

    private static UsedBySection? UsedBy(LibraryEntry entry, DetailContext context) =>
        entry.Symbol is null ? null : new UsedBySection(
        [
            .. context.Index.Parts.Where(p => !p.IsShadowed && p.DrawnBy.Contains(entry.Id))
                .Select(p => new EntryLink(p.Title, p)),
        ], context.Select);

    /// <summary>The pages each device is drawn on, read once per snapshot (one pass over the symbols), not once per device
    /// per selection.</summary>
    private static Dictionary<DeviceId, List<int>> PagesOfDevices(ProjectDocument project) =>
        PagesCache.GetValue(project, document =>
        {
            var map = new Dictionary<DeviceId, SortedSet<int>>();
            foreach (var sheet in document.Sheets.Values)
            {
                foreach (var symbol in sheet.Symbols.Values)
                {
                    if (!map.TryGetValue(symbol.DeviceId, out var pages))
                    {
                        map[symbol.DeviceId] = pages = [];
                    }

                    pages.Add(sheet.Number);
                }
            }

            return map.ToDictionary(p => p.Key, p => p.Value.ToList());
        });

    private static string AlsoIn(LibraryEntry entry, LibraryIndex index)
    {
        var others = index.Of(entry.Kind).Where(e => e.Id == entry.Id && e.SourceId != entry.SourceId).Select(e => index.SourceName(e.SourceId)).ToList();
        return others.Count == 0 ? "—" : string.Join(", ", others);
    }

    private static string Dash(string text) => string.IsNullOrWhiteSpace(text) ? "—" : text;
}
