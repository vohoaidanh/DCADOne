// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Engine.Connectivity;
using Dcad.Engine.CrossReferences;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;

namespace Dcad.Engine.Tests;

/// <summary>
/// M3-T1/T4: nets and cross-references against samples/headlamp.dcad (relay K1 coil/contact on sheet 1,
/// ground point GP1 on both sheets, wire 1009 crossing sheet 1 to sheet 2 via off-sheet anchors).
/// </summary>
public sealed class SampleProjectTests
{
    [Fact]
    public void Nets_ResolveExplicitSignalNameOfHeadlampWire()
    {
        var library = LibraryStore.Load([Repo.Library]);
        var doc = ProjectStorage.Load(Repo.HeadlampSample).Document;

        var nets = NetBuilder.Build(doc, library);

        var headlampWire = doc.Wires.Values.Single(w => w.Number == "1009");
        Assert.Equal("HEADLAMP", nets.TryGetByWire(headlampWire.Id)?.SignalName);
    }

    [Fact]
    public void CrossReferences_RelayCoilAndContact_ReferenceEachOther()
    {
        var library = LibraryStore.Load([Repo.Library]);
        var doc = ProjectStorage.Load(Repo.HeadlampSample).Document;

        var crossRefs = CrossReferenceBuilder.Build(doc, library);

        var relay = doc.Devices.Values.Single(d => d.Tag == "K1");
        var relaySymbols = doc.Sheets.Values.SelectMany(s => s.Symbols.Values).Where(s => s.DeviceId == relay.Id).ToList();
        Assert.Equal(2, relaySymbols.Count);

        var coil = relaySymbols.Single(s => s.SymbolId == "coil");
        var contact = relaySymbols.Single(s => s.SymbolId == "contact");
        var coilRef = crossRefs.DeviceReferences.Single(r => r.SymbolInstance == coil.Id);
        var contactRef = crossRefs.DeviceReferences.Single(r => r.SymbolInstance == contact.Id);

        Assert.NotEmpty(coilRef.Others);
        Assert.NotEmpty(contactRef.Others);
        Assert.NotEqual(coilRef.Location, contactRef.Location);
    }

    [Fact]
    public void CrossReferences_GroundPointOnTwoSheets_ListsTheOtherLocation()
    {
        var library = LibraryStore.Load([Repo.Library]);
        var doc = ProjectStorage.Load(Repo.HeadlampSample).Document;

        var crossRefs = CrossReferenceBuilder.Build(doc, library);

        var ground = doc.Devices.Values.Single(d => d.Tag == "GP1");
        var groundSymbols = doc.Sheets.Values.SelectMany(s => s.Symbols.Values).Where(s => s.DeviceId == ground.Id).ToList();
        Assert.Equal(2, groundSymbols.Count);

        foreach (var symbol in groundSymbols)
        {
            var reference = crossRefs.DeviceReferences.Single(r => r.SymbolInstance == symbol.Id);
            Assert.Single(reference.Others);
        }
    }

    [Fact]
    public void CrossReferences_OffSheetWire_ResolvesTargetZoneOnTheOtherSheet()
    {
        var library = LibraryStore.Load([Repo.Library]);
        var doc = ProjectStorage.Load(Repo.HeadlampSample).Document;

        var crossRefs = CrossReferenceBuilder.Build(doc, library);

        Assert.Contains(crossRefs.OffSheetReferences, r => r.Target is not null);
    }
}
