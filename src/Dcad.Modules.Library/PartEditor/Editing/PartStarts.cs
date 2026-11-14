// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What the New part dialog asked (PE-01): the maker, the number, the category, and the symbol or part to start
/// from when the start choice needs one.</summary>
public sealed record PartStartInput(string Maker, string PartNumber, PartCategory Category, LibrarySymbol? Symbol = null, Part? Source = null);

/// <summary>One way to start a new part (D-78): blank, from a symbol, a copy of a part; the connector wizard is one
/// more (S4 f). The dialog lists them; adding one touches the list only.</summary>
public interface IPartStart
{
    string Id { get; }

    string Label { get; }

    bool NeedsSymbol => false;

    bool NeedsPart => false;

    Part Create(PartStartInput input);
}

/// <summary>The start choices of PE-01, and the id rule.</summary>
public static class PartStarts
{
    public static IReadOnlyList<IPartStart> All { get; } = [new Blank(), new FromSymbol(), new CopyOf()];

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

    private static Part Base(PartStartInput input) => new()
    {
        Id = IdFor(input.Maker, input.PartNumber) ?? throw new ArgumentException("The maker and the part number give no valid id.", nameof(input)),
        Manufacturer = input.Maker.Trim(),
        Mpn = input.PartNumber.Trim(),
        Category = input.Category,
        Provenance = new Provenance("manual"),
    };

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
