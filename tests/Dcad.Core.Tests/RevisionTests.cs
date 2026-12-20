// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>CR-48: revisions are made in dcad.</summary>
public sealed class RevisionTests
{
    private static Revision Rev(string index) => new(index, Now, "dcad", "Text of " + index) { Fingerprint = "f-" + index };

    [Theory]
    [InlineData(null, "A")]
    [InlineData(" ", "A")]
    [InlineData("A", "B")]
    [InlineData("Z", "AA")]
    [InlineData("AZ", "BA")]
    [InlineData("b", "c")]
    [InlineData("1", "2")]
    [InlineData("09", "10")]
    [InlineData("01", "02")]
    [InlineData("99", "100")]
    [InlineData("A1", "A2")]
    [InlineData("1.A", "1.B")]
    [InlineData("A-", "A-1")]
    [InlineData("99999999999999999999", "999999999999999999991")]
    public void TheNextIndex_CountsOn(string? index, string next) => Assert.Equal(next, RevisionIndex.After(index));

    [Fact]
    public void TheNextIndex_OfAProject_IsOneItDoesNotHave()
    {
        var document = Build();
        Assert.Equal("A", RevisionIndex.NextOf(document));

        document = document.Run(new AddRevision(Rev("B"))).Run(new AddRevision(Rev("A")));

        Assert.Equal("C", RevisionIndex.NextOf(document));
    }

    [Fact]
    public void Release_AddsTheRevision_AndLocksEveryWireNumber()
    {
        var document = Build();
        Assert.Contains(document.Wires.Values, w => !w.NumberLocked);

        var released = document.Run(new ReleaseRevision(Rev("A")));

        Assert.Equal(Rev("A"), Assert.Single(released.Revisions));
        Assert.All(released.Wires.Values, w => Assert.True(w.NumberLocked));
        Assert.Equal(document.Wires.Values.Select(w => w.Number), released.Wires.Values.Select(w => w.Number));
        var wire = released.Wires.Values.First();
        released.Fails(new RenumberWires(Dcad.Core.Collections.ValueDictionary.Create([KeyValuePair.Create(wire.Id, "999")])), "WIRE_NUMBER_LOCKED");
        released.Fails(new ReleaseRevision(Rev("a")), "REVISION_DUPLICATE");
        released.Fails(new ReleaseRevision(Rev(" ")), "REVISION_INDEX_EMPTY");
    }

    [Fact]
    public void TheHistory_IsWrittenByHand_EveryRowOfIt_AndARowKeepsWhatWasReleased()
    {
        var document = Build().Run(new ReleaseRevision(Rev("A"))).Run(new ReleaseRevision(Rev("B") with { ReleasedHarnessIds = [H(1)] }));
        ValueList<Revision> written = [document.Revisions[0] with { Description = "As sent" }, document.Revisions[1] with { Rev = "B1" }, new("C", Now, "Ann", "Fuse F3")];

        var edited = document.Run(new SetRevisions(written));

        Assert.Equal(written, edited.Revisions);
        Assert.Equal(("f-B", H(1)), (edited.Revisions[1].Fingerprint, Assert.Single(edited.Revisions[1].ReleasedHarnessIds)));
        Assert.Equal(document.Wires, edited.Wires);
        Assert.Empty(edited.Run(new SetRevisions([])).Revisions);
    }

    [Fact]
    public void ARowOfTheHistory_NeedsAnIndexOfItsOwn()
    {
        var document = Build();

        document.Fails(new SetRevisions([Rev("A"), Rev(" ")]), "REVISION_INDEX_EMPTY");
        document.Fails(new SetRevisions([Rev("A"), Rev("a")]), "REVISION_DUPLICATE");
    }
}
