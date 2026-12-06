// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 f: the save preview (K-06, D-79) and *Edit the symbol* for a shared drawing (D-86, SD-09).</summary>
public sealed class SaveFlowTests
{
    private static readonly PartId RelayId = PartId.Parse("acme/relay-4p");

    private static Device Device(int n, string tag) => new() { Id = new DeviceId(Guid.Parse($"00000000-0000-7000-8000-{n:D12}")), Tag = tag, Parts = DeviceParts.Only(RelayId) };

    /// <summary>K-06: the project holds acme/relay-4p (pins 30, 87a); K1 and K2 use it; one wire K1.87a - K2.30.</summary>
    private static (TestHost Host, PartEditorViewModel Editor, List<SavePreview> Asked) RelayInProject(bool answer = true)
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var relay = Samples.Part(RelayId.Value, "relay-4p", "ACME", ProductGroupId.Relay, 0) with
        {
            ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "30" }, new PinDef { Id = "87a" }] }],
        };
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        var k1 = Device(1, "K1");
        var k2 = Device(2, "K2");
        Assert.True(store.Execute(new AddLocalPart(relay)).Succeeded);
        Assert.True(store.Execute(new AddDevice(k1)).Succeeded);
        Assert.True(store.Execute(new AddDevice(k2)).Succeeded);
        var wire = new Wire { Id = new WireId(Guid.Parse("00000000-0000-7000-8000-000000001001")), Number = "1", A = new PinRef(k1.Id, "P", "87a"), B = new PinRef(k2.Id, "P", "30"), CsaMm2 = 0.5, Color = "RD" };
        Assert.True(store.Execute(new AddWire(wire)).Succeeded);
        host.Store = store;
        var session = new PartEditSession(store.Current.LocalParts[RelayId], PartEditorOpening.TargetOf(host, LibraryIndex.ProjectId));
        var asked = new List<SavePreview>();
        var editor = new PartEditorViewModel(host, session, (t, id) => PartEditorOpening.IsTaken(host, t, id))
        {
            ConfirmSave = preview =>
            {
                asked.Add(preview);
                return Task.FromResult(answer);
            },
        };
        return (host, editor, asked);
    }

    [Fact]
    public async Task K06_RenamingAPinTheProjectUses_SavesAfterThePreview_AndTheWireMovesToIt()
    {
        var (host, editor, asked) = RelayInProject();
        editor.Session.Apply(PinEdits.Rename(editor.Session.Draft, new("P", "87a"), "87b")!);

        Assert.True(await editor.SaveAsync());

        var lines = Assert.Single(asked).Lines;
        Assert.Equal([
            LibraryStrings.Format(LibraryStrings.PreviewPinRenamed, "87a", "87b"),
            LibraryStrings.Format(LibraryStrings.PreviewDevices, 2),
            LibraryStrings.Format(LibraryStrings.PreviewWiresMove, 1)], lines);
        var document = host.Store!.Current;
        Assert.Equal(new LocalPinRef("P", "87b"), document.Wires.Values.Single().A.Local);
        Assert.Equal(["30", "87b"], document.LocalParts[RelayId].ConnectionPoints[0].Pins.Select(p => p.Id));
    }

    [Fact]
    public async Task CancelInThePreview_SavesNothing()
    {
        var (host, editor, _) = RelayInProject(answer: false);
        editor.Session.Apply(PinEdits.Rename(editor.Session.Draft, new("P", "87a"), "87b")!);

        Assert.False(await editor.SaveAsync());

        Assert.True(editor.Session.IsDirty);
        Assert.Equal("87a", host.Store!.Current.Wires.Values.Single().A.Pin);
    }

    [Fact]
    public async Task RemovingAPinAWireIsOn_StopsTheSave_WithTheReason_AndAsksNothing()
    {
        var (host, editor, asked) = RelayInProject();
        editor.Session.Apply(PinEdits.Delete([new LocalPinRef("P", "87a")]));

        Assert.False(await editor.SaveAsync());

        Assert.Empty(asked);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PreviewWiresOnRemovedPins, 1), editor.Message);
        Assert.Equal(2, host.Store!.Current.LocalParts[RelayId].ConnectionPoints[0].Pins.Count);
    }

    [Fact]
    public async Task ASaveThatChangesNoPinOrSharedSymbol_ShowsNoPreview()
    {
        var (_, editor, asked) = RelayInProject();
        editor.Session.Apply(PartEdits.Description("Relay with 4 pins"));

        Assert.True(await editor.SaveAsync());

        Assert.Empty(asked);
    }

    /// <summary>A writable library symbol user.sym/coil that the part and another part of the same library map.</summary>
    private static (FakeLibraryService Library, PartEditorViewModel Editor, List<SavePreview> Asked) SharedCoil()
    {
        var library = Samples.Service();
        var coil = new LibrarySymbol
        {
            Id = SymbolRef.Parse("user.sym/coil"),
            SourceLibrary = "user.local",
            Graphics = [new RectanglePrimitive(new Point2(-5, -5), new Point2(5, 5))],
            Pins = [new LibrarySymbolPin("A1", new Point2(0, 7.5), Direction.Up), new LibrarySymbolPin("A2", new Point2(0, -7.5), Direction.Down)],
        };
        PartFunction Map() => new()
        {
            Id = "coil",
            Type = FunctionTypes.BlackBox,
            Symbol = coil.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("A1", new("P", "1")), new KeyValuePair<string, LocalPinRef>("A2", new("P", "2"))]),
        };
        var mine = Samples.Part("user/relay-a", "relay-a", "ACME", ProductGroupId.Relay, source: "user.local") with { Functions = [Map()] };
        var other = Samples.Part("user/relay-b", "relay-b", "ACME", ProductGroupId.Relay, source: "user.local") with { Functions = [Map()] };
        library.Catalog = new InMemoryPartCatalog([.. library.Catalog.Parts, mine, other], [coil]);
        var host = new TestHost(library);
        var asked = new List<SavePreview>();
        var editor = new PartEditorViewModel(host, new PartEditSession(mine, PartEditorOpening.TargetOf(host, "user.local")))
        {
            ConfirmSave = preview =>
            {
                asked.Add(preview);
                return Task.FromResult(true);
            },
        };
        return (library, editor, asked);
    }

    [Fact]
    public async Task EditTheSymbol_DrawsOnTheSharedDrawing_AndThePreviewNamesTheOtherParts()
    {
        var (library, editor, asked) = SharedCoil();
        var function = editor.CurrentFunction!;
        Assert.Equal(DrawingSource.Shared, function.Source);

        Assert.True(editor.DrawingCards.Single().CanEditShared);
        editor.EditSharedDrawingCommand.Execute(editor.DrawingCards.Single()); // the card's menu (D-96)
        Assert.True(editor.CurrentFunction!.CanDraw);
        editor.Session.Apply(SymbolEdits.Add(editor.CurrentFunction.Symbol!, new LinePrimitive(new Point2(-5, 5), new Point2(5, -5)), "line"));

        Assert.True(await editor.SaveAsync());

        Assert.Equal([LibraryStrings.Format(LibraryStrings.PreviewSharedSymbol, "user.sym/coil", 1, "relay-b")], Assert.Single(asked).Lines);
        Assert.Contains(("user.local", function.SymbolId), library.SavedSymbols);
    }

    [Fact]
    public async Task EditTheSymbol_RefusesToRemoveAPin_AnotherPartMaps()
    {
        var (_, editor, asked) = SharedCoil();
        editor.Session.Apply(FunctionEdits.EditShared(editor.CurrentFunction!));
        editor.Session.Apply(SymbolEdits.Delete(editor.CurrentFunction!.Symbol!, SymbolItems.Of(pins: ["A2"]), "coil"));

        Assert.False(await editor.SaveAsync());

        Assert.Empty(asked);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SymbolPinMapped, "A2", "relay-b"), editor.Message);
    }
}
