// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The component types of New component (D-88, K-01…K-05): each fills the ports, pins, links and functions of its
/// shape, drawn by the bundled IEC symbols, so the user only names it and fills what the checks still ask. The shapes
/// follow the bundled reference parts (`library/parts/ref`, `library/parts/generic`).
/// </summary>
internal static class PartTypes
{
    public static readonly SymbolRef RelayCoil = SymbolRef.Parse("dcad.iec/relay-coil");
    public static readonly SymbolRef ContactChangeover = SymbolRef.Parse("dcad.iec/contact-changeover");
    public static readonly SymbolRef ContactMake = SymbolRef.Parse("dcad.iec/contact-no");
    public static readonly SymbolRef Fuse = SymbolRef.Parse("dcad.iec/fuse");
    public static readonly SymbolRef Lamp = SymbolRef.Parse("dcad.iec/lamp");
    public static readonly SymbolRef Motor = SymbolRef.Parse("dcad.iec/motor");
    public static readonly SymbolRef Switch = SymbolRef.Parse("dcad.iec/switch-toggle");

    public static Part Base(PartStartInput input) => new()
    {
        Id = PartStarts.IdFor(input.Maker, input.PartNumber) ?? throw new ArgumentException("The maker and the part number give no valid id.", nameof(input)),
        Manufacturer = input.Maker.Trim(),
        Mpn = input.PartNumber.Trim(),
        Group = input.Category,
        Provenance = new Provenance("manual"),
    };

    public static PinDef Pin(string id, string name = "", double? maxA = null) => new() { Id = id, Name = name, MaxCurrentA = maxA };

    public static InternalLink Link(string a, string b, InternalLinkKind kind) => new(new LocalPinRef("P", a), new LocalPinRef("P", b), kind);

    /// <summary>The function types of the bundled symbols the starting types draw with (ADR 0023: a function has a type).</summary>
    private static readonly Dictionary<SymbolRef, FunctionTypeId> TypeOfSymbol = new()
    {
        [RelayCoil] = FunctionTypeId.Parse("dcad/coil"),
        [ContactChangeover] = FunctionTypeId.Parse("dcad/contact-co"),
        [ContactMake] = FunctionTypeId.Parse("dcad/contact-no"),
        [Fuse] = FunctionTypeId.Parse("dcad/fuse"),
        [Lamp] = FunctionTypeId.Parse("dcad/lamp"),
        [Motor] = FunctionTypeId.Parse("dcad/motor"),
        [Switch] = FunctionTypeId.Parse("dcad/switch-toggle"),
    };

    /// <summary>A function <paramref name="role"/> drawn by <paramref name="symbol"/>: symbol pin → part pin of port P, in pairs.</summary>
    public static PartFunction Map(string role, SymbolRef symbol, params string[] pairs) => new()
    {
        Id = role,
        Type = TypeOfSymbol.GetValueOrDefault(symbol, FunctionTypes.BlackBox),
        Symbol = symbol,
        Points = ValueDictionary.Create(Enumerable.Range(0, pairs.Length / 2)
            .Select(i => new KeyValuePair<string, LocalPinRef>(pairs[2 * i], new LocalPinRef("P", pairs[(2 * i) + 1])))),
    };

    /// <summary>A two-pin load or protection drawn by one symbol (1, 2), with its link.</summary>
    public static Part TwoPin(PartStartInput input, PortKind kind, SymbolRef symbol, InternalLinkKind link) => Base(input) with
    {
        ConnectionPoints = [new PortDef { Id = "P", Kind = kind, Pins = [Pin("1"), Pin("2")] }],
        InternalLinks = [Link("1", "2", link)],
        Functions = [Map("symbol", symbol, "1", "1", "2", "2")],
    };
}

/// <summary>K-01: a relay, ISO 7588 numbering - coil 85 / 86, contacts 30 / 87 (/ 87a), as the reference mini relays.</summary>
internal sealed class RelayType : IPartStart
{
    public const string ContactsKey = "contacts";

    public string Id => "relay";

    public string Label => LibraryStrings.TypeRelay;

    public ProductGroupId? Category => ProductGroupId.Relay;

    public IReadOnlyList<StartOption> Options { get; } =
    [
        new(ContactsKey, LibraryStrings.TypeOptionContacts, "changeover",
            [new OptionChoice("changeover", LibraryStrings.TypeContactsChangeover), new OptionChoice("make", LibraryStrings.TypeContactsMake)]),
    ];

    public Part Create(PartStartInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var changeover = input.Option(ContactsKey, "changeover") != "make";
        return PartTypes.Base(input) with
        {
            ConnectionPoints =
            [
                new PortDef
                {
                    Id = "P",
                    Kind = PortKind.Blade,
                    Pins =
                    [
                        PartTypes.Pin("30", LibraryStrings.PinCommon), PartTypes.Pin("85", LibraryStrings.PinCoilMinus), PartTypes.Pin("86", LibraryStrings.PinCoilPlus),
                        PartTypes.Pin("87", LibraryStrings.PinNormallyOpen), .. changeover ? new[] { PartTypes.Pin("87a", LibraryStrings.PinNormallyClosed) } : [],
                    ],
                },
            ],
            InternalLinks =
            [
                PartTypes.Link("85", "86", InternalLinkKind.Coil), PartTypes.Link("30", "87", InternalLinkKind.ContactNO),
                .. changeover ? new[] { PartTypes.Link("30", "87a", InternalLinkKind.ContactNC) } : [],
            ],
            Functions =
            [
                PartTypes.Map("coil", PartTypes.RelayCoil, "A1", "86", "A2", "85"),
                changeover
                    ? PartTypes.Map("contact", PartTypes.ContactChangeover, "11", "30", "12", "87a", "14", "87")
                    : PartTypes.Map("contact", PartTypes.ContactMake, "13", "30", "14", "87"),
            ],
        };
    }
}

/// <summary>A fuse, a lamp, a motor or a switch: two pins 1 / 2 drawn by the bundled symbol, with its link.</summary>
internal sealed class TwoPinType(string id, string label, ProductGroupId category, PortKind kind, SymbolRef symbol, InternalLinkKind link) : IPartStart
{
    public string Id => id;

    public string Label => label;

    public ProductGroupId? Category => category;

    public Part Create(PartStartInput input) => PartTypes.TwoPin(input, kind, symbol, link);
}

/// <summary>K-05 (PE-10): a connector of rows × columns pins numbered by the wizard's rules, in one port; drawn by the
/// generated box until the user maps a symbol (it is placed in pieces, MD-14).</summary>
internal sealed class ConnectorType : IPartStart
{
    public string Id => "connector";

    public string Label => LibraryStrings.TypeConnector;

    public ProductGroupId? Category => ProductGroupId.InlineConnector;

    public IReadOnlyList<StartOption> Options { get; } =
    [
        new("rows", LibraryStrings.TypeOptionRows, "2"),
        new("columns", LibraryStrings.TypeOptionColumns, "6"),
        new("order", LibraryStrings.TypeOptionNumbering, nameof(ConnectorOrder.RowByRow),
        [
            new OptionChoice(nameof(ConnectorOrder.RowByRow), LibraryStrings.TypeOrderRows),
            new OptionChoice(nameof(ConnectorOrder.ColumnByColumn), LibraryStrings.TypeOrderColumns),
            new OptionChoice(nameof(ConnectorOrder.Snake), LibraryStrings.TypeOrderSnake),
        ]),
        new("start", LibraryStrings.TypeOptionStart, "1"),
        new("pattern", LibraryStrings.TypeOptionPattern, "{n}"),
        new("port", LibraryStrings.TypeOptionPort, "X1"),
    ];

    public string? Check(PartStartInput input) => Numbered(input).Error;

    public Part Create(PartStartInput input)
    {
        var (ids, error) = Numbered(input);
        if (ids is null)
        {
            throw new ArgumentException(error, nameof(input));
        }

        var port = input.Option("port", "X1").Trim();
        return PartTypes.Base(input) with
        {
            ConnectionPoints = [new PortDef { Id = port.Length == 0 ? "X1" : port, Kind = PortKind.Connector, Pins = [.. ids.Select(id => new PinDef { Id = id })] }],
        };
    }

    private static (IReadOnlyList<string>? Ids, string? Error) Numbered(PartStartInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        static int Number(string text) => int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : -1;
        var order = Enum.TryParse<ConnectorOrder>(input.Option("order", nameof(ConnectorOrder.RowByRow)), out var o) ? o : ConnectorOrder.RowByRow;
        return ConnectorNumbering.Ids(Number(input.Option("rows", "2")), Number(input.Option("columns", "6")), order, Number(input.Option("start", "1")), input.Option("pattern", "{n}"));
    }
}

/// <summary>K-04: an ECU / module - one connector port to paste the pins into and an own empty drawing, function
/// <c>module</c>, for *Generate box drawing*.</summary>
internal sealed class ModuleType : IPartStart
{
    public const string Role = "module";

    public string Id => "module";

    public string Label => LibraryStrings.TypeModule;

    public ProductGroupId? Category => ProductGroupId.Ecu;

    public Part Create(PartStartInput input) => PartTypes.Base(input) with
    {
        ConnectionPoints = [new PortDef { Id = "X1", Kind = PortKind.Connector }],
    };

    public ComponentDraft CreateDraft(PartStartInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var draft = new ComponentDraft(Create(input));
        var id = input.Lookup is { } lookup ? FunctionEdits.FreeSymbolId(draft, Role, lookup) : FunctionEdits.OwnSymbolId(draft.Part, Role);
        return FunctionEdits.DrawNew(Role, id, string.IsNullOrWhiteSpace(input.PartNumber) ? Role : input.PartNumber.Trim()).Apply(draft);
    }
}

/// <summary>A splice or a ground point: one dynamic port whose pins are one node, as the built-in ones.</summary>
internal sealed class NodeType(string id, string label, ProductGroupId category, PortKind kind) : IPartStart
{
    public string Id => id;

    public string Label => label;

    public ProductGroupId? Category => category;

    public Part Create(PartStartInput input) => PartTypes.Base(input) with
    {
        ConnectionPoints = [new PortDef { Id = "P", Kind = kind, IsDynamic = true }],
        DynamicLinks = DynamicLinkRule.ShortWithinPort,
    };
}

/// <summary>How the connector wizard counts the cells (PE-10).</summary>
public enum ConnectorOrder
{
    /// <summary>Left to right, top row first.</summary>
    RowByRow,

    /// <summary>Top to bottom, left column first.</summary>
    ColumnByColumn,

    /// <summary>Row by row, every second row right to left.</summary>
    Snake,
}

/// <summary>PE-10's numbering: <c>{n}</c> the running number from the start, <c>{r}</c> the row letter, <c>{c}</c> the
/// column number. Rows and columns 1–40, at most 400 pins; a pattern that gives one id twice is refused.</summary>
public static class ConnectorNumbering
{
    public const int MaxSide = 40;

    public const int MaxPins = 400;

    public static (IReadOnlyList<string>? Ids, string? Error) Ids(int rows, int columns, ConnectorOrder order, int start, string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (rows is < 1 or > MaxSide || columns is < 1 or > MaxSide || rows * columns > MaxPins || start < 0)
        {
            return (null, LibraryStrings.ConnectorSizeInvalid);
        }

        var cells = new List<(int Row, int Column)>();
        if (order == ConnectorOrder.ColumnByColumn)
        {
            for (var c = 0; c < columns; c++)
            {
                for (var r = 0; r < rows; r++)
                {
                    cells.Add((r, c));
                }
            }
        }
        else
        {
            for (var r = 0; r < rows; r++)
            {
                for (var i = 0; i < columns; i++)
                {
                    cells.Add((r, order == ConnectorOrder.Snake && r % 2 == 1 ? columns - 1 - i : i));
                }
            }
        }

        var text = pattern.Trim().Length == 0 ? "{n}" : pattern.Trim();
        var ids = cells.Select((cell, k) => text
            .Replace("{n}", (start + k).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{r}", ((char)('A' + cell.Row)).ToString(), StringComparison.Ordinal)
            .Replace("{c}", (cell.Column + 1).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)).ToList();
        return ids.Distinct(StringComparer.Ordinal).Count() == ids.Count ? (ids, null) : (null, LibraryStrings.ConnectorPatternRepeats);
    }
}
