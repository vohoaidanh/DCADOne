// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Upkeep;

namespace Dcad.Modules.Library.Tests;

/// <summary>S6 b (LB-30): Update from library - the outdated items, a choice per used removed pin, one project step.</summary>
public sealed class UpdateFromLibraryTests
{
    private static readonly PartId Lamp = PartId.Parse("acme/lamp");

    private static Part LampPart(int revision, params string[] pins) =>
        Samples.Part(Lamp.Value, "lamp", "ACME", ProductGroupId.Lamp, 0, source: "acme") with
        {
            Revision = revision,
            ConnectionPoints = [new PortDef { Id = "P", Pins = [.. pins.Select(id => new PinDef { Id = id, Name = "pin " + id })] }],
        };

    /// <summary>The project holds acme/lamp r1 (pins 1, 2) for E1 and E2 with a wire E1.2 - E2.1; the library has r2 (pins 1, 3).</summary>
    private static (TestHost Host, DocumentStore Store) Setup(Part inLibrary)
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog([.. library.Catalog.Parts, inLibrary]);
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        Device D(int n, string tag) => new() { Id = new DeviceId(Guid.Parse($"00000000-0000-7000-8000-{n:D12}")), Tag = tag, Parts = DeviceParts.Only(Lamp) };
        Assert.True(store.Execute(new AddLocalPart(LampPart(1, "1", "2"))).Succeeded);
        Assert.True(store.Execute(new AddDevice(D(1, "E1"))).Succeeded);
        Assert.True(store.Execute(new AddDevice(D(2, "E2"))).Succeeded);
        var wire = new Wire { Id = new WireId(Guid.Parse("00000000-0000-7000-8000-000000001001")), Number = "1", A = new PinRef(D(1, "E1").Id, "P", "2"), B = new PinRef(D(2, "E2").Id, "P", "1"), CsaMm2 = 0.5, Color = "RD" };
        Assert.True(store.Execute(new AddWire(wire)).Succeeded);
        host.Store = store;
        return (host, store);
    }

    [Fact]
    public void ARemovedPinWithAWire_NeedsAChoice_ThenTheWireMovesToTheMappedPin_InOneStep()
    {
        var (host, store) = Setup(LampPart(2, "1", "3"));
        var dialog = new UpdateFromLibraryViewModel(host);

        var row = Assert.Single(dialog.Rows);
        Assert.Equal(("acme/lamp", "1 → 2"), (row.Id, row.Revisions));
        Assert.Equal("+ 3 · − 2 (1)", row.Changes);
        Assert.True(row.NeedsChoice);
        Assert.False(dialog.UpdateCommand.CanExecute(null));

        var choice = Assert.Single(row.Choices);
        choice.Choice = choice.Targets.Single(t => t.Value == "P.3");
        Assert.True(dialog.UpdateCommand.CanExecute(null));
        dialog.UpdateCommand.Execute(null);

        Assert.Equal("3", store.Current.Wires.Values.Single().A.Pin);
        Assert.Equal(2, store.Current.LocalParts[Lamp].Revision);
        store.Undo(1);
        Assert.Equal("2", store.Current.Wires.Values.Single().A.Pin);
        Assert.Equal(1, store.Current.LocalParts[Lamp].Revision);
    }

    [Fact]
    public void DeleteTheseWires_RemovesThem_WithTheUpdate()
    {
        var (host, store) = Setup(LampPart(2, "1"));
        var dialog = new UpdateFromLibraryViewModel(host);
        var choice = dialog.Rows.Single().Choices.Single();

        choice.Choice = choice.Targets.Single(t => t.Value == RemovedPinChoice.DeleteWires);
        dialog.UpdateCommand.Execute(null);

        Assert.Empty(store.Current.Wires);
    }

    [Fact]
    public async Task NothingOutdated_SaysEverythingIsUpToDate()
    {
        var (host, _) = Setup(LampPart(1, "1", "2"));

        await UpdateFromLibraryViewModel.RunAsync(host);

        Assert.Contains(LibraryStrings.UpdateNothing, host.Reports);
    }
}
