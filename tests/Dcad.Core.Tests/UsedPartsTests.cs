// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>ADR 0012: parts used by the project are copied into it, so it opens without the library.</summary>
public sealed class UsedPartsTests
{
    private static readonly PartId Terminal = PartId.Parse("te/terminal-1");
    private static readonly PartId Seal = PartId.Parse("te/seal-1");
    private static readonly PartId WireType = PartId.Parse("dcad/flry-b-0.5");
    private static readonly PartId Clip = PartId.Parse("acme/clip");
    private static readonly PartId Tape = PartId.Parse("acme/tape");

    [Fact]
    public void Commands_EmbedLibraryPartsTheyUse()
    {
        var doc = Build();

        // The lamp's connector gets its housing from the part's mating list, so the housing is used too.
        Assert.Equal([TestParts.Ecu.Id, TestParts.Relay.Id, TestParts.Lamp.Id, TestParts.Housing2.Id], doc.LocalParts.Keys);
        Assert.Equal(TestParts.Lamp, doc.LocalParts[TestParts.Lamp.Id]);
    }

    [Fact]
    public void Commands_DoNotEmbedBuiltInParts()
    {
        var doc = Build().Run(new AddDevice(NewDevice(40, "X40", BuiltInParts.InlineConnector, 2)));

        Assert.DoesNotContain(BuiltInParts.Splice, doc.LocalParts.Keys);
        Assert.DoesNotContain(BuiltInParts.InlineConnector, doc.LocalParts.Keys);
        Assert.Equal(Build().LocalParts, doc.LocalParts);
    }

    [Fact]
    public void Embed_NeverReplacesAnExistingLocalCopy()
    {
        var local = TestParts.Lamp with { Description = "edited in the project", Revision = 7 };
        var doc = Build() with { LocalParts = Build().LocalParts.SetItem(local.Id, local) };

        var after = doc.Run(new UpdateDevice(doc.Devices[D(Lamp1)] with { Description = "left" }));

        Assert.Same(local, after.LocalParts[local.Id]);
    }

    [Fact]
    public void Embed_ReturnsTheSameDocumentWhenNothingIsMissing()
    {
        var doc = Build();

        Assert.Same(doc, UsedParts.Embed(doc, Context.Parts));
    }

    [Fact]
    public void Embed_AddsPartsThatBecameAvailable()
    {
        var doc = Build() with { LocalParts = ValueDictionary<PartId, Part>.Empty };

        var embedded = UsedParts.Embed(doc, Context.Parts);

        Assert.Equal(Build().LocalParts, embedded.LocalParts);
    }

    [Fact]
    public void Referenced_CoversEveryPartReference()
    {
        var doc = Build();
        var lamp = doc.Devices[D(Lamp1)];
        lamp = lamp with
        {
            HarnessConnectors = lamp.HarnessConnectors.Update("X1", c => c with
            {
                HousingPartId = TestParts.Housing2.Id,
                Cavities = ValueDictionary.FromValues([new CavityAssignment { CavityId = "1", TerminalPartId = Terminal, SealPartId = Seal }], a => a.CavityId),
            }),
        };
        var topology = doc.Topologies[Tp(1)];
        topology = topology with
        {
            Nodes = topology.Nodes.Update(N(1), n => n with { PartId = Clip }),
            Segments = topology.Segments.Update(Sg(1), s => s with { Protections = [new Protection(ProtectionKind.Tape) { PartId = Tape }, new Protection(ProtectionKind.Sleeve)] }),
        };
        doc = doc with
        {
            Devices = doc.Devices.SetItem(lamp.Id, lamp),
            Wires = doc.Wires.Update(W(1), w => w with { WireTypePartId = WireType }),
            Cables = doc.Cables.Add(C(1), new Cable { Id = C(1), Tag = "C1", CablePartId = TestParts.CanCable.Id }),
            Topologies = doc.Topologies.SetItem(topology.Id, topology),
        };

        var referenced = UsedParts.Referenced(doc);

        Assert.Equal(
            new[]
            {
                Clip, Tape, TestParts.Ecu.Id, TestParts.Relay.Id, BuiltInParts.GroundPoint, BuiltInParts.Splice, WireType,
                TestParts.Lamp.Id, TestParts.CanCable.Id, TestParts.Housing2.Id, PartId.Parse("te/48way"), Seal, Terminal,
            }.Order(),
            referenced);
    }

    [Fact]
    public void Embed_RejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => UsedParts.Embed(null!, Context.Parts));
        Assert.Throws<ArgumentNullException>(() => UsedParts.Embed(Empty(), null!));
        Assert.Throws<ArgumentNullException>(() => UsedParts.Referenced(null!));
    }
}
