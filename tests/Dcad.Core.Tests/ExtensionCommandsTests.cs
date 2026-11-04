// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Electrical;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class ExtensionCommandsTests
{
    private const string Key = "org.example.plc.terminal-level";

    [Fact]
    public void SetExtensionData_StoresCompactJson_AndSurvivesOtherEdits()
    {
        var doc = Build().Run(new SetExtensionData(EntityRef.Of(D(Lamp1)), Key, "{ \"schemaVersion\": 1, \"level\": 2 }"));

        Assert.Equal("{\"schemaVersion\":1,\"level\":2}", doc.Devices[D(Lamp1)].Ext[Key]);
        doc = doc.Run(new RenameDeviceTag(D(Lamp1), "E5"));
        Assert.True(doc.Devices[D(Lamp1)].Ext.ContainsKey(Key));

        doc = doc.Run(new SetExtensionData(EntityRef.Of(D(Lamp1)), Key, null));
        Assert.Empty(doc.Devices[D(Lamp1)].Ext);
    }

    [Fact]
    public void SetExtensionData_OnEveryEntityKind()
    {
        var doc = Build()
            .Run(new AddNetwork(new BusNetwork { Id = Net(1), Name = "CAN1" }))
            .Run(new AddCable(new Cable { Id = C(1), Tag = "C1", CablePartId = TestParts.CanCable.Id }));

        foreach (var target in new[] { EntityRef.Of(W(1)), EntityRef.Of(C(1)), EntityRef.Of(H(1)), EntityRef.Of(S(1)), EntityRef.Of(Net(1)) })
        {
            doc = doc.Run(new SetExtensionData(target, Key, "null"));
        }

        Assert.Equal("null", doc.Wires[W(1)].Ext[Key]);
        Assert.Equal("null", doc.Cables[C(1)].Ext[Key]);
        Assert.Equal("null", doc.Harnesses[H(1)].Ext[Key]);
        Assert.Equal("null", doc.Sheets[S(1)].Ext[Key]);
        Assert.Equal("null", doc.Networks[Net(1)].Ext[Key]);
    }

    [Fact]
    public void SetExtensionData_OnAWireDrawingAndALabel_FindsTheirSheet()
    {
        var doc = Build().Run(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "S" }));

        doc = doc.Run(new SetExtensionData(EntityRef.Of(Gr(1)), Key, "null")).Run(new SetExtensionData(EntityRef.Of(Lbl(1)), Key, "null"));

        Assert.Equal("null", doc.Sheets[S(1)].WireGraphics[Gr(1)].Ext[Key]);
        Assert.Equal("null", doc.Sheets[S(1)].Labels[Lbl(1)].Ext[Key]);
        doc.Fails(new SetExtensionData(EntityRef.Of(Lbl(9)), Key, "null"), "ENTITY_NOT_FOUND");
    }

    [Fact]
    public void SetExtensionData_OnAPlacedSymbol_FindsItsSheet_AndRemoves()
    {
        var doc = Build();
        var symbol = doc.Sheets[S(1)].Symbols.Keys.First();

        var set = doc.Run(new SetExtensionData(EntityRef.Of(symbol), Key, "1"));
        Assert.Equal("1", set.Sheets[S(1)].Symbols[symbol].Ext[Key]);

        var removed = set.Run(new SetExtensionData(EntityRef.Of(symbol), Key, null));
        Assert.Equal(doc.Sheets[S(1)], removed.Sheets[S(1)]);

        doc.Fails(new SetExtensionData(EntityRef.Of(Sym(999)), Key, "1"), "ENTITY_NOT_FOUND");
    }

    [Theory]
    [InlineData("plc")]
    [InlineData("Org.Example.x")]
    [InlineData(".x")]
    [InlineData("a..b")]
    [InlineData("")]
    public void SetExtensionData_RejectsInvalidKeys(string key) =>
        Build().Fails(new SetExtensionData(EntityRef.Of(D(Lamp1)), key, "1"), "EXT_KEY_INVALID");

    [Fact]
    public void SetExtensionData_RejectsInvalidJsonAndUnknownEntities()
    {
        Build().Fails(new SetExtensionData(EntityRef.Of(D(Lamp1)), Key, "{ not json"), "EXT_JSON_INVALID");
        Build().Fails(new SetExtensionData(EntityRef.Of(D(99)), Key, "1"), "ENTITY_NOT_FOUND");
        Build().Fails(new SetExtensionData(new EntityRef(EntityKind.Device, D(Lamp1).Value, "pin:X1/1"), Key, "1"), "ENTITY_NOT_FOUND"); // a part has no data of its own, and must not land on the device
        Assert.True(ExtensionKeys.IsValid("dcad.panel.placement"));
        Assert.False(ExtensionKeys.IsValid(null));
    }
}
