// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Harnesses;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>Commands that address a missing container fail with a precise NOT_FOUND code and change nothing.</summary>
public sealed class CommandPreconditionTests
{
    private static readonly SheetId MissingSheet = S(99);
    private static readonly TopologyId MissingTopology = Tp(99);

    public static TheoryData<string, IDocumentCommand> MissingSheetCommands => new()
    {
        { "RenameSheet", new RenameSheet(MissingSheet, "x") },
        { "PlaceSymbol", new PlaceSymbol(MissingSheet, new SymbolInstance { Id = Sym(50), DeviceId = D(1) }) },
        { "RotateSymbols", new RotateSymbols(MissingSheet, [Sym(1)], Rotation.R90) },
        { "MirrorSymbols", new MirrorSymbols(MissingSheet, [Sym(1)]) },
        { "SetSymbolPins", new SetSymbolPins(MissingSheet, Sym(1), []) },
        { "RemoveSymbol", new RemoveSymbol(MissingSheet, Sym(1)) },
        { "AddWireGraphic", new AddWireGraphic(MissingSheet, new WireGraphic { Id = Gr(50), WireId = W(1), Start = new OffSheetAnchor(Point2.Origin, Direction.Left), End = new OffSheetAnchor(Point2.Origin, Direction.Left) }) },
        { "UpdateWireGraphic", new UpdateWireGraphic(MissingSheet, new WireGraphic { Id = Gr(1), WireId = W(1), Start = new OffSheetAnchor(Point2.Origin, Direction.Left), End = new OffSheetAnchor(Point2.Origin, Direction.Left) }) },
        { "RemoveWireGraphic", new RemoveWireGraphic(MissingSheet, Gr(1)) },
        { "AddLabel", new AddLabel(MissingSheet, new SignalLabel { Id = Lbl(1), SignalName = "X" }) },
        { "RemoveLabel", new RemoveLabel(MissingSheet, Lbl(1)) },
        { "AddText", new AddText(MissingSheet, new TextNote { Id = Txt(1), Text = "x" }) },
        { "RemoveText", new RemoveText(MissingSheet, Txt(1)) },
    };

    [Theory]
    [MemberData(nameof(MissingSheetCommands))]
    public void SheetCommands_OnMissingSheet(string name, IDocumentCommand command)
    {
        SampleProject.Build().Fails(command, "SHEET_NOT_FOUND");
        Assert.False(string.IsNullOrEmpty(command.Description), name);
    }

    public static TheoryData<string, IDocumentCommand> MissingTopologyCommands => new()
    {
        { "AddNode", new AddNode(MissingTopology, new TopologyNode { Id = N(50) }) },
        { "MoveNode", new MoveNode(MissingTopology, N(1), Point2.Origin) },
        { "DeleteNode", new DeleteNode(MissingTopology, N(1)) },
        { "SetSegmentLength", new SetSegmentLength(MissingTopology, Sg(1), 10) },
        { "DeleteSegment", new DeleteSegment(MissingTopology, Sg(1)) },
    };

    [Theory]
    [MemberData(nameof(MissingTopologyCommands))]
    public void TopologyCommands_OnMissingTopology(string name, IDocumentCommand command)
    {
        SampleProject.Build().Fails(command, "TOPOLOGY_NOT_FOUND");
        Assert.False(string.IsNullOrEmpty(command.Description), name);
    }

    [Fact]
    public void AssignConnectorToHarness_OnMissingDeviceOrPort()
    {
        var doc = SampleProject.Build();

        doc.Fails(new AssignConnectorToHarness(new DevicePortRef(D(99), "X1"), H(1)), "DEVICE_NOT_FOUND");
        doc.Fails(new AssignConnectorToHarness(new DevicePortRef(D(SampleProject.Lamp1), "X9"), H(1)), "CONNECTOR_NOT_FOUND");
    }

    [Fact]
    public void Commands_RejectNullArguments()
    {
        var command = new RenameSheet(S(1), "x");

        Assert.Throws<ArgumentNullException>(() => command.Apply(null!, Context));
        Assert.Throws<ArgumentNullException>(() => command.Apply(Empty(), null!));
        Assert.Throws<ArgumentNullException>(() => new ReorderSheets(null!).Apply(Empty(), Context));
        Assert.Throws<ArgumentNullException>(() => new MoveSymbols(S(1), null!, Point2.Origin).Apply(SampleProject.Build(), Context));
        Assert.Throws<ArgumentNullException>(() => new RotateSymbols(S(1), null!, Rotation.R90).Apply(SampleProject.Build(), Context));
        Assert.Throws<ArgumentNullException>(() => ValueList<int>.Empty.UpdateAll(null!));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary<int, int>.Empty.UpdateAll(null!));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary<int, int>.Empty.RemoveWhere(null!));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary<int, int>.Empty.Update(1, null!));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary.Create<int, int>(null!));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary.FromValues<int, int>(null!, i => i));
        Assert.Throws<ArgumentNullException>(() => ValueDictionary.FromValues<int, int>([], null!));
    }
}
