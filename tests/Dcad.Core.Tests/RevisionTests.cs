// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
    public void TheNewest_IsCorrected_AndKeepsWhatWasReleased()
    {
        var document = Build().Run(new ReleaseRevision(Rev("A"))).Run(new ReleaseRevision(Rev("B") with { ReleasedHarnessIds = [H(1)] }));

        var corrected = document.Run(new CorrectRevision("B1", Now.AddDays(1), "Ann", "As sent"));

        Assert.Equal(Rev("A"), corrected.Revisions[0]);
        Assert.Equal(new Revision("B1", Now.AddDays(1), "Ann", "As sent") { ReleasedHarnessIds = [H(1)], Fingerprint = "f-B" }, corrected.Revisions[1]);
        document.Fails(new CorrectRevision("A", Now, "Ann", "x"), "REVISION_DUPLICATE");
        document.Fails(new CorrectRevision("", Now, "Ann", "x"), "REVISION_INDEX_EMPTY");
        Build().Fails(new CorrectRevision("A", Now, "Ann", "x"), "REVISION_NOT_FOUND");
    }

    [Fact]
    public void TheNewest_IsTakenBack_AnOlderOneIsNot()
    {
        var document = Build().Run(new ReleaseRevision(Rev("A"))).Run(new ReleaseRevision(Rev("B")));

        document.Fails(new TakeBackRevision("A"), "REVISION_NOT_FOUND");

        Assert.Equal(["A"], document.Run(new TakeBackRevision("B")).Revisions.Select(r => r.Rev));
    }
}
