// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What the New part dialog asked (PE-01, D-88): the maker, the number, the category, the symbol or part to
/// start from when the type needs one, and the type's own answers (<see cref="IPartStart.Options"/>).</summary>
public sealed record PartStartInput(string Maker, string PartNumber, PartCategory Category, LibrarySymbol? Symbol = null, Part? Source = null)
{
    /// <summary>The answers to the type's options, by key.</summary>
    public IReadOnlyDictionary<string, string> Options { get; init; } = new Dictionary<string, string>();

    /// <summary>Where symbol ids are looked up (a type that draws its own symbol picks a free id).</summary>
    public ISymbolLookup? Lookup { get; init; }

    public string Option(string key, string fallback) => Options.TryGetValue(key, out var value) ? value : fallback;
}

/// <summary>A choice of a type's option.</summary>
public sealed record OptionChoice(string Value, string Label);

/// <summary>A question a component type asks (D-88): a text box, or a choice when <see cref="Choices"/> is given.</summary>
public sealed record StartOption(string Key, string Label, string Default, IReadOnlyList<OptionChoice>? Choices = null);

/// <summary>One component type of New component (D-78, D-88): it fills the functions, symbols, pins and links of its
/// shape. The dialog lists them; adding one touches the list only.</summary>
public interface IPartStart
{
    string Id { get; }

    string Label { get; }

    /// <summary>The category the type pre-selects (null keeps the dialog's).</summary>
    PartCategory? Category => null;

    /// <summary>What the type asks besides maker and number (relay contacts, connector rows…).</summary>
    IReadOnlyList<StartOption> Options => [];

    bool NeedsSymbol => false;

    bool NeedsPart => false;

    /// <summary>Why these answers cannot make a part (shown under the options), else null.</summary>
    string? Check(PartStartInput input) => null;

    Part Create(PartStartInput input);

    /// <summary>The draft to edit: the part, and the symbols it draws itself when the type makes one.</summary>
    ComponentDraft CreateDraft(PartStartInput input) => new(Create(input));
}

/// <summary>The component types of D-88, and the id rule.</summary>
public static class PartStarts
{
    public static IReadOnlyList<IPartStart> All { get; } =
    [
        new RelayType(),
        new TwoPinType("fuse", LibraryStrings.TypeFuse, PartCategory.Fuse, PortKind.Blade, PartTypes.Fuse, InternalLinkKind.Fuse),
        new TwoPinType("lamp", LibraryStrings.TypeLamp, PartCategory.Lamp, PortKind.Connector, PartTypes.Lamp, InternalLinkKind.Load),
        new TwoPinType("motor", LibraryStrings.TypeMotor, PartCategory.Motor, PortKind.Connector, PartTypes.Motor, InternalLinkKind.Load),
        new TwoPinType("switch", LibraryStrings.TypeSwitch, PartCategory.Switch, PortKind.Connector, PartTypes.Switch, InternalLinkKind.ContactNO),
        new ConnectorType(),
        new ModuleType(),
        new NodeType("splice", LibraryStrings.TypeSplice, PartCategory.Splice, PortKind.Solder),
        new NodeType("ground", LibraryStrings.TypeGround, PartCategory.GroundPoint, PortKind.Stud),
        new Blank(),
        new FromSymbol(),
        new CopyOf(),
    ];

    /// <summary>PE-01: lower case; every run of characters outside <c>a-z 0-9 . _ - +</c> becomes one <c>-</c>; trimmed of <c>-</c>.</summary>
    public static string Slug(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var slug = new StringBuilder();
        var gap = false;
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-' or '+')
            {
                slug.Append(c);
                gap = false;
            }
            else if (!gap)
            {
                slug.Append('-');
                gap = true;
            }
        }

        return slug.ToString().Trim('-');
    }

    /// <summary><c>slug(maker)/slug(part number)</c>; null when either slug is empty or the id is not valid.</summary>
    public static PartId? IdFor(string maker, string partNumber)
    {
        var (a, b) = (Slug(maker), Slug(partNumber));
        return a.Length > 0 && b.Length > 0 && PartId.TryParse($"{a}/{b}", out var id) ? id : null;
    }

    private static Part Base(PartStartInput input) => PartTypes.Base(input);

    private sealed class Blank : IPartStart
    {
        public string Id => "blank";

        public string Label => LibraryStrings.StartBlank;

        public Part Create(PartStartInput input) => Base(input);
    }

    /// <summary>One port P (blade for a fuse or relay, else a connector), one pin per symbol pin, one map (role
    /// <c>symbol</c>, identity).</summary>
    private sealed class FromSymbol : IPartStart
    {
        public string Id => "symbol";

        public string Label => LibraryStrings.StartFromSymbol;

        public bool NeedsSymbol => true;

        public Part Create(PartStartInput input)
        {
            var symbol = input.Symbol ?? throw new ArgumentException("A symbol is needed.", nameof(input));
            var kind = input.Category == PartCategory.Fuse || input.Category == PartCategory.Relay ? PortKind.Blade : PortKind.Connector;
            return Base(input) with
            {
                Ports = [new PortDef { Id = "P", Kind = kind, Pins = ValueList.From(symbol.Pins.Select(p => new PinDef { Id = p.Id })) }],
                SymbolMaps =
                [
                    new SymbolMap
                    {
                        Role = "symbol",
                        Symbol = symbol.Id,
                        PinMap = ValueDictionary.Create(symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef("P", p.Id)))),
                    },
                ],
            };
        }
    }

    /// <summary>Every field of the part except id, maker, number, revision (1) and provenance (<c>copy</c>, LB-09).</summary>
    private sealed class CopyOf : IPartStart
    {
        public string Id => "copy";

        public string Label => LibraryStrings.StartCopy;

        public bool NeedsPart => true;

        public Part Create(PartStartInput input)
        {
            var source = input.Source ?? throw new ArgumentException("A part to copy is needed.", nameof(input));
            var start = Base(input);
            return source with
            {
                Id = start.Id,
                Manufacturer = start.Manufacturer,
                Mpn = start.Mpn,
                Category = input.Category,
                Revision = 1,
                SourceLibrary = null,
                Provenance = new Provenance("copy") { File = source.Id.Value, License = source.Provenance?.License },
            };
        }
    }
}

/// <summary>The categories a part can take (PE-04): the device categories, then the harness ones.</summary>
public static class PartCategories
{
    public static IReadOnlyList<PartCategory> Known { get; } =
    [
        PartCategory.Ecu, PartCategory.Controller, PartCategory.Relay, PartCategory.Fuse, PartCategory.Switch, PartCategory.Lamp,
        PartCategory.Motor, PartCategory.Sensor, PartCategory.Battery, PartCategory.Actuator, PartCategory.FuseRelayBox,
        PartCategory.Splice, PartCategory.GroundPoint, PartCategory.InlineConnector, PartCategory.Generic,
        PartCategory.ConnectorHousing, PartCategory.Terminal, PartCategory.Seal, PartCategory.WireType, PartCategory.Cable,
    ];
}
