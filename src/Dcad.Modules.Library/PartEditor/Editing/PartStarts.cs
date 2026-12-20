// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What the New part dialog asked (PE-01, D-88): the maker, the number, the category, the symbol or part to
/// start from when the type needs one, and the type's own answers (<see cref="IPartStart.Options"/>).</summary>
public sealed record PartStartInput(string Maker, string PartNumber, ProductGroupId Category, Part? Source = null)
{
    /// <summary>The answers to the type's options, by key.</summary>
    public IReadOnlyDictionary<string, string> Options { get; init; } = new Dictionary<string, string>();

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
    ProductGroupId? Category => null;

    /// <summary>What the type asks besides maker and number (relay contacts, connector rows…).</summary>
    IReadOnlyList<StartOption> Options => [];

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
        new TwoPinType("fuse", () => LibraryStrings.TypeFuse, ProductGroupId.Fuse, PortKind.Blade, PartTypes.Fuse),
        new TwoPinType("lamp", () => LibraryStrings.TypeLamp, ProductGroupId.Lamp, PortKind.Connector, PartTypes.Lamp),
        new TwoPinType("motor", () => LibraryStrings.TypeMotor, ProductGroupId.Motor, PortKind.Connector, PartTypes.Motor),
        new TwoPinType("switch", () => LibraryStrings.TypeSwitch, ProductGroupId.Switch, PortKind.Connector, PartTypes.Switch),
        new ConnectorType(),
        new ModuleType(),
        new Blank(),
        new CopyOf(),
    ];

    /// <summary>The group of the ECUs, the controllers, the I/O modules: what is made of I/O channels (CR-53).</summary>
    public static ProductGroupId Controllers { get; } = ProductGroupId.Parse("electrical/control");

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

    /// <summary>CR-52 c: a kind from the product groups of the libraries - the functions its group starts with, on pins 1…n.</summary>
    public static IPartStart OfGroup(IPartCatalog catalog, ProductGroup group) => new GroupStart(catalog, group);

    private sealed class GroupStart(IPartCatalog catalog, ProductGroup group) : IPartStart
    {
        public string Id => group.Id.Value;

        public string Label => group.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

        public ProductGroupId? Category => group.Id;

        public Part Create(PartStartInput input)
        {
            ArgumentNullException.ThrowIfNull(input);
            var id = IdFor(input.Maker, input.PartNumber) ?? throw new ArgumentException("The maker and the part number give no valid id.", nameof(input));
            return group.Id.IsWithin(Controllers)
                ? ModuleType.Make(input) // its channels are its functions, not the box its group starts with (CR-53)
                : ProductGroups.NewPart(catalog, group.Id, id, input.Maker, input.PartNumber) with { Group = input.Category };
        }
    }

    private sealed class Blank : IPartStart
    {
        public string Id => "blank";

        public string Label => LibraryStrings.StartBlank;

        public Part Create(PartStartInput input) => Base(input);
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
                Group = input.Category,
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
    /// <summary>The product groups a part may be put in: the catalog's, and the ones dcad's code names.</summary>
    public static IReadOnlyList<ProductGroupId> Of(IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return [.. catalog.ProductGroups.Select(g => g.Id).Concat(ProductGroupId.BuiltIn).Distinct().Order()];
    }
}
