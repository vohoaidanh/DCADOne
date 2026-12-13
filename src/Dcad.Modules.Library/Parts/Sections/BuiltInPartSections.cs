// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Parts.Table;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Parts.Sections;

/// <summary>P9: dcad's own tabs of a part's detail, registered like a plugin's (<see cref="IPartSectionContribution"/>).</summary>
public static class BuiltInPartSections
{
    public static IReadOnlyList<IPartSectionContribution> All { get; } =
    [
        new GeneralSection(), new TechnicalSection(), new FunctionsSection(), new HarnessSection(), new MechanicalSection(), new FreeSection(),
    ];

    internal static PartSectionField From(PartColumn column) =>
        new(column.Header, column.Read, column.IsReadOnly ? null : column.Write) { Choices = column.Choices };

    internal static PartFieldWrite Number(string text, Func<double, Part> apply)
    {
        var typed = text.Trim().Replace(',', '.');
        return double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value >= 0
            ? PartFieldWrite.Ok(apply(value))
            : PartFieldWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsNumberInvalid, text.Trim()));
    }

    internal static string Show(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    internal static string Show(bool value) => value ? LibraryStrings.PartsYes : LibraryStrings.PartsNo;

    internal static IReadOnlyList<string> YesNo => [LibraryStrings.PartsYes, LibraryStrings.PartsNo];

    internal static PartFieldWrite Choice<T>(string text, Func<T, Part> apply)
        where T : struct, Enum =>
        Enum.TryParse<T>(text.Trim(), ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? PartFieldWrite.Ok(apply(value))
            : PartFieldWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsValueInvalid, text.Trim(), typeof(T).Name));

    internal static IReadOnlyList<string> Names<T>()
        where T : struct, Enum => Enum.GetNames<T>();
}

/// <summary>Id, product group, maker, part number, description, tag prefix - the table's own columns.</summary>
internal sealed class GeneralSection : IPartSectionContribution
{
    public string Id => "general";

    public string Title => LibraryStrings.TabGeneral;

    public int Order => 0;

    public bool AppliesTo(Part part, PartSectionContext context) => true;

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [.. PartColumns.Own(context.Catalog).Select(BuiltInPartSections.From)];
    }
}

/// <summary>ADR 0023 §8: the fields of the part's group and of its blocks, each in its quantity.</summary>
internal sealed class TechnicalSection : IPartSectionContribution
{
    public string Id => "technical";

    public string Title => LibraryStrings.PartsTabTechnical;

    public int Order => 10;

    public bool AppliesTo(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return PartAttributes.FieldsOf(part, context.Catalog).Count > 0;
    }

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [.. PartAttributes.FieldsOf(part, context.Catalog).Select(key => BuiltInPartSections.From(PartColumns.Field(context.Catalog, context.Definitions, key)))];
    }
}

/// <summary>
/// ADR 0023 §2 (EPLAN's function templates): the part's pins as one list, each function's points on them (<c>A1=86, A2=85</c>;
/// empty removes the function), and a field that adds a function of a block with new pins. No drawing: a function is drawn by
/// its block's symbols.
/// </summary>
internal sealed class FunctionsSection : IPartSectionContribution
{
    public string Id => "functions";

    public string Title => LibraryStrings.PartsTabFunctions;

    public int Order => 20;

    public bool AppliesTo(Part part, PartSectionContext context) => true;

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(context);
        var catalog = context.Catalog;
        var fields = new List<PartSectionField>
        {
            new(LibraryStrings.FieldPins, p => string.Join(", ", PartShape.Pins(p)), (p, text) => Shape(PartShape.WithPins(p, catalog, Split(text))))
            {
                Hint = LibraryStrings.PartsPinsHint,
            },
        };
        foreach (var function in PartFunctions.Of(part, catalog))
        {
            var id = function.Id;
            var block = FunctionTypes.Find(catalog, function.Type);
            var name = function.Name.Length > 0 ? function.Name : block?.NameIn(context.Language) ?? function.Type.Id;
            fields.Add(new PartSectionField(
                $"{name} · {function.Type}",
                p => PartFunctions.Of(p, catalog).FirstOrDefault(f => f.Id == id) is { } f ? PointsText(p, block, f) : string.Empty,
                (p, text) => text.Trim().Length == 0 ? PartFieldWrite.Ok(PartShape.WithoutFunction(p, catalog, id)) : Points(p, catalog, id, text))
            {
                Hint = LibraryStrings.PartsFunctionHint,
            });
        }

        fields.Add(new PartSectionField(LibraryStrings.PartsAddFunction, _ => string.Empty, (p, text) =>
            FunctionTypeId.TryParse(text.Trim(), out var type) && FunctionTypes.Find(catalog, type) is not null
                ? PartFieldWrite.Ok(PartShape.WithFunction(p, catalog, type))
                : PartFieldWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsFunctionUnknownType, text.Trim())))
        {
            Choices = [.. catalog.FunctionTypes.Select(b => b.Id.Value).Order(StringComparer.Ordinal)],
        });
        return fields;
    }

    /// <summary>The function's points in its block's order (then any other), each with its pin: <c>A1=86, A2=85</c>.</summary>
    private static string PointsText(Part part, FunctionDefinition? block, PartFunction function)
    {
        var order = (block?.PointNames(function.Points.Count) ?? []).Where(function.Points.ContainsKey)
            .Concat(function.Points.Keys.Order(StringComparer.Ordinal)).Distinct(StringComparer.Ordinal);
        var several = PartPins.PortCount(part) > 1;
        return string.Join(", ", order.Select(point => function.Points[point] is var pin ? $"{point}={(several ? $"{pin.Port}.{pin.Pin}" : pin.Pin)}" : point));
    }

    private static List<string> Split(string text) => [.. text.Split([',', ';', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    private static PartFieldWrite Points(Part part, IPartCatalog catalog, string id, string text)
    {
        var pairs = new List<(string, string)>();
        foreach (var item in Split(text))
        {
            var at = item.IndexOf('=', StringComparison.Ordinal);
            if (at <= 0 || at == item.Length - 1)
            {
                return PartFieldWrite.Fail(LibraryStrings.PartsFunctionHint);
            }

            pairs.Add((item[..at].Trim(), item[(at + 1)..].Trim()));
        }

        return Shape(PartShape.WithPoints(part, catalog, id, pairs));
    }

    private static PartFieldWrite Shape(PartShapeEdit edit) => edit.Part is { } part ? PartFieldWrite.Ok(part) : PartFieldWrite.Fail(edit.Error switch
    {
        "PART_PIN_IN_USE" => LibraryStrings.Format(LibraryStrings.PartsPinInUse, edit.Subject),
        "PART_PIN_DUPLICATE" => LibraryStrings.Format(LibraryStrings.PartsPinDuplicate, edit.Subject),
        "PART_PIN_UNKNOWN" => LibraryStrings.Format(LibraryStrings.PartsPinUnknown, edit.Subject),
        _ => LibraryStrings.PartsPointsWrong,
    });
}

/// <summary>The harness data of a housing, terminal, wire or cable (the kind of the group decides).</summary>
internal sealed class HarnessSection : IPartSectionContribution
{
    public string Id => "harness";

    public string Title => LibraryStrings.PartsTabHarness;

    public int Order => 30;

    public bool AppliesTo(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(context);
        var kind = ProductGroups.KindOf(context.Catalog, part.Group);
        return kind == PartKind.Housing || kind == PartKind.Terminal || kind == PartKind.Wire || kind == PartKind.Cable;
    }

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(context);
        var kind = ProductGroups.KindOf(context.Catalog, part.Group);
        if (kind == PartKind.Housing)
        {
            static ConnectorHousingData H(Part p) => p.Housing ?? new ConnectorHousingData();
            return
            [
                new(LibraryStrings.PartsGender, p => H(p).Gender.ToString(), (p, t) => BuiltInPartSections.Choice<HousingGender>(t, v => p with { Housing = H(p) with { Gender = v } }))
                {
                    Choices = BuiltInPartSections.Names<HousingGender>(),
                },
                new(LibraryStrings.PartsSealed, p => BuiltInPartSections.Show(H(p).Sealed), (p, t) => PartFieldWrite.Ok(p with { Housing = H(p) with { Sealed = t.Trim() == LibraryStrings.PartsYes } }))
                {
                    Choices = BuiltInPartSections.YesNo,
                },
                new(LibraryStrings.PartsCavities, p => H(p).Cavities.Count.ToString(CultureInfo.InvariantCulture)),
                new(LibraryStrings.PartsMating, p => string.Join(", ", H(p).MatingHousingIds.Select(i => i.Value)), (p, t) => Ids(t, ids => p with { Housing = H(p) with { MatingHousingIds = ids } })),
            ];
        }

        if (kind == PartKind.Terminal)
        {
            static TerminalData T(Part p) => p.Terminal ?? new TerminalData();
            return
            [
                new(LibraryStrings.PartsTerminalKind, p => T(p).Kind.ToString(), (p, t) => BuiltInPartSections.Choice<TerminalKind>(t, v => p with { Terminal = T(p) with { Kind = v } }))
                {
                    Choices = BuiltInPartSections.Names<TerminalKind>(),
                },
                new(LibraryStrings.PartsCsaMin, p => BuiltInPartSections.Show(T(p).CsaMinMm2), (p, t) => BuiltInPartSections.Number(t, v => p with { Terminal = T(p) with { CsaMinMm2 = v } })),
                new(LibraryStrings.PartsCsaMax, p => BuiltInPartSections.Show(T(p).CsaMaxMm2), (p, t) => BuiltInPartSections.Number(t, v => p with { Terminal = T(p) with { CsaMaxMm2 = v } })),
                new(LibraryStrings.PartsStripLength, p => T(p).StripLengthMm is { } v ? BuiltInPartSections.Show(v) : string.Empty,
                    (p, t) => t.Trim().Length == 0 ? PartFieldWrite.Ok(p with { Terminal = T(p) with { StripLengthMm = null } }) : BuiltInPartSections.Number(t, v => p with { Terminal = T(p) with { StripLengthMm = v } })),
            ];
        }

        if (kind == PartKind.Wire)
        {
            static WireTypeData W(Part p) => p.WireType ?? new WireTypeData { CsaMm2 = 0, OuterDiaMm = 0 };
            return
            [
                new(LibraryStrings.PartsWireCsa, p => BuiltInPartSections.Show(W(p).CsaMm2), (p, t) => BuiltInPartSections.Number(t, v => p with { WireType = W(p) with { CsaMm2 = v } })),
                new(LibraryStrings.PartsOuterDia, p => BuiltInPartSections.Show(W(p).OuterDiaMm), (p, t) => BuiltInPartSections.Number(t, v => p with { WireType = W(p) with { OuterDiaMm = v } })),
                new(LibraryStrings.PartsStandard, p => W(p).Standard, (p, t) => PartFieldWrite.Ok(p with { WireType = W(p) with { Standard = t.Trim() } })),
                new(LibraryStrings.PartsDesignation, p => W(p).Designation, (p, t) => PartFieldWrite.Ok(p with { WireType = W(p) with { Designation = t.Trim() } })),
                new(LibraryStrings.PartsTempClass, p => W(p).TempClass ?? string.Empty, (p, t) => PartFieldWrite.Ok(p with { WireType = W(p) with { TempClass = t.Trim().Length == 0 ? null : t.Trim() } })),
            ];
        }

        if (kind == PartKind.Cable)
        {
            static CableData C(Part p) => p.Cable ?? new CableData();
            return
            [
                new(LibraryStrings.PartsShielded, p => BuiltInPartSections.Show(C(p).Shielded), (p, t) => PartFieldWrite.Ok(p with { Cable = C(p) with { Shielded = t.Trim() == LibraryStrings.PartsYes } }))
                {
                    Choices = BuiltInPartSections.YesNo,
                },
                new(LibraryStrings.PartsOuterDia, p => BuiltInPartSections.Show(C(p).OuterDiaMm), (p, t) => BuiltInPartSections.Number(t, v => p with { Cable = C(p) with { OuterDiaMm = v } })),
                new(LibraryStrings.PartsCores, p => C(p).Cores.Count.ToString(CultureInfo.InvariantCulture)),
            ];
        }

        return [];
    }

    private static PartFieldWrite Ids(string text, Func<Core.Collections.ValueList<PartId>, Part> apply)
    {
        var ids = new List<PartId>();
        foreach (var item in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!PartId.TryParse(item, out var id))
            {
                return PartFieldWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsValueInvalid, item, LibraryStrings.PartsMating));
            }

            ids.Add(id);
        }

        return PartFieldWrite.Ok(apply([.. ids]));
    }
}

/// <summary>Size and mounting (the layout plugin's data, ADR 0015).</summary>
internal sealed class MechanicalSection : IPartSectionContribution
{
    public string Id => "mechanical";

    public string Title => LibraryStrings.PartsTabMechanical;

    public int Order => 40;

    public bool AppliesTo(Part part, PartSectionContext context) => true;

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        static MechanicalData M(Part p) => p.Mechanical ?? new MechanicalData();
        return
        [
            new(LibraryStrings.PartsWidth, p => BuiltInPartSections.Show(M(p).WidthMm), (p, t) => BuiltInPartSections.Number(t, v => p with { Mechanical = M(p) with { WidthMm = v } })),
            new(LibraryStrings.PartsHeight, p => BuiltInPartSections.Show(M(p).HeightMm), (p, t) => BuiltInPartSections.Number(t, v => p with { Mechanical = M(p) with { HeightMm = v } })),
            new(LibraryStrings.PartsDepth, p => BuiltInPartSections.Show(M(p).DepthMm), (p, t) => BuiltInPartSections.Number(t, v => p with { Mechanical = M(p) with { DepthMm = v } })),
            new(LibraryStrings.PartsMounting, p => M(p).Mounting.ToString(), (p, t) => BuiltInPartSections.Choice<MountingKind>(t, v => p with { Mechanical = M(p) with { Mounting = v } }))
            {
                Choices = BuiltInPartSections.Names<MountingKind>(),
            },
        ];
    }
}

/// <summary>CR-19: the fields the part defines itself and any other value it has, then a row that adds one as <c>name = value</c>.</summary>
internal sealed class FreeSection : IPartSectionContribution
{
    public string Id => "free";

    public string Title => LibraryStrings.PartsTabFree;

    public int Order => 50;

    public bool AppliesTo(Part part, PartSectionContext context) => true;

    public IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(context);
        var catalog = context.Catalog;
        var fields = PartAttributes.FieldsOf(part, catalog);
        var definitions = (IReadOnlyList<AttributeDef>)[.. context.Definitions, .. PartAttributes.OwnDefinitions(part)];
        var rows = PartAttributes.Keys(part, catalog).Where(k => !fields.Contains(k)).Select(key =>
        {
            var column = PartColumns.Field(catalog, definitions, key);
            return new PartSectionField(column.Header, column.Read, (p, text) => text.Trim().Length == 0 ? PartFieldWrite.Ok(PartAttributes.WithoutField(p, key)) : column.Write(p, text));
        }).ToList();
        rows.Add(new PartSectionField(LibraryStrings.FieldAddAttribute, _ => string.Empty, (p, text) => Add(p, catalog, context, text))
        {
            Hint = LibraryStrings.PartsAddFieldHint,
        });
        return rows;
    }

    private static PartFieldWrite Add(Part part, IPartCatalog catalog, PartSectionContext context, string text)
    {
        var at = text.IndexOf('=', StringComparison.Ordinal);
        var taken = PartAttributes.Keys(part, catalog).Concat(context.Definitions.Select(d => d.Key));
        return at > 0 && FreeAttributes.Read(text[..at], text[(at + 1)..], context.Language, taken) is var (definition, value)
            ? PartFieldWrite.Ok(PartAttributes.WithOwnField(part, definition, value))
            : PartFieldWrite.Fail(LibraryStrings.PartsAddFieldHint);
    }
}
