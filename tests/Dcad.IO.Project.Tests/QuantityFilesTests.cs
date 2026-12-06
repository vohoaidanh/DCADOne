// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-19: a part's own attribute definitions, the template's quantity, and files written before CR-19.</summary>
public sealed class QuantityFilesTests
{
    private static Part Valve => new()
    {
        Id = PartId.Parse("acme/sv-12"),
        Manufacturer = "ACME",
        Mpn = "SV-12",
        Group = ProductGroupId.Parse("actuator"),
        Ports = [new PortDef { Id = "X1", Kind = PortKind.Connector, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        Attributes = ValueDictionary.Create([new KeyValuePair<string, string>("coilResistance", "7.2"), new KeyValuePair<string, string>("ip", "IP67")]),
        OwnAttributes =
        [
            new AttributeDef("coilResistance", AttributeKind.Number)
            {
                Quantity = "resistance",
                Names = ValueDictionary.Create([new KeyValuePair<string, string>("vi", "Điện trở cuộn")]),
            },
        ],
    };

    [Fact]
    public void APartsOwnAttributes_AreWrittenAndReadBack()
    {
        var bytes = PartFile.Write(Valve);

        Assert.Contains("\"ownAttributes\"", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.Equal(Valve, PartFile.Read(bytes, "parts/acme/sv-12.json"));
    }

    [Fact]
    public void APartWrittenBeforeCr19_IsReadWithTheNewKeys_AndItsTemplatesQuantity()
    {
        const string old = """
            {"formatVersion":1,"id":"generic/fuse-x","manufacturer":"Generic","mpn":"FUSE-X","group":"electrical/protection",
             "attributes":{"ratingA":"20"},
             "ports":[{"id":"P","kind":"blade","pins":[{"id":"1"},{"id":"2"}]}],
             "template":{"valueAttribute":"ratingA","unit":"A","presets":["10","20"]},"completeness":"complete","revision":1}
            """;

        var part = PartFile.Read(Encoding.UTF8.GetBytes(old), "parts/generic/fuse-x.json");

        Assert.Equal("20", part.Attributes["rating"]);
        Assert.False(part.Attributes.ContainsKey("ratingA"));
        Assert.Equal(("rating", "current"), (part.Template!.ValueAttribute, part.Template.Quantity));
        Assert.Equal("20 A", PartTemplates.DisplayValue(PartTemplates.Derive(part, "20")));
    }

    [Fact]
    public void ALibraryDefinition_WinsOverThePartsOwn_AndAFreeKeyIsShownAsItIs()
    {
        var library = new[] { new AttributeDef("ip", AttributeKind.Choice) { Choices = ["IP67"], Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Protection")]) } };

        Assert.Equal("7.2 Ω", PartAttributes.ValueOf(Valve, library, "coilResistance"));
        Assert.Equal("Điện trở cuộn", PartAttributes.NameOf(Valve, library, "coilResistance", "vi"));
        Assert.Equal("Protection", PartAttributes.NameOf(Valve, library, "ip", "en"));
        Assert.Equal(["coilResistance", "ip"], PartAttributes.Keys(Valve, library));
        Assert.Equal("IP67", PartAttributes.ValueOf(Valve with { OwnAttributes = [] }, [], "ip"));
    }
}
