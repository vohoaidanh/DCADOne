// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.Tests;

/// <summary>D-76, D-77, PE-01, PE-02: the part editing without any screen - named edits, undo, checks, the save pipeline
/// and its targets, the start choices.</summary>
public sealed class PartEditSessionTests
{
    private static Part Fuse() => Samples.Part("acme/f-20", "F-20", "ACME", ProductGroupId.Fuse);

    private static (PartEditSession Session, FakeLibraryService Library) InMyLibrary(Part part, bool isNew = false)
    {
        var library = Samples.Service();
        return (new PartEditSession(part, new LibraryPartTarget(library, "user.local"), isNew), library);
    }

    [Fact]
    public void AnEdit_IsOneNamedUndoStep_AndRedoGivesItBack()
    {
        var (session, _) = InMyLibrary(Fuse());
        var changes = 0;
        session.Changed += (_, _) => changes++;

        Assert.True(session.Apply(PartEdits.Description("Blade fuse 20 A")));

        Assert.True(session.IsDirty);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SetField, LibraryStrings.FieldDescription, "Blade fuse 20 A"), session.UndoDescription);
        session.Undo();
        Assert.Equal(string.Empty, session.Draft.Description);
        Assert.False(session.IsDirty);
        session.Redo();
        Assert.Equal("Blade fuse 20 A", session.Draft.Description);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void AnEditThatChangesNothing_IsNoStep()
    {
        var (session, _) = InMyLibrary(Fuse());

        Assert.False(session.Apply(PartEdits.Maker("ACME")));
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void TheHistory_KeepsTheLastHundredSteps()
    {
        var (session, _) = InMyLibrary(Fuse());
        for (var i = 0; i < PartEditSession.UndoLimit + 5; i++)
        {
            session.Apply(PartEdits.Description($"d{i}"));
        }

        var undone = 0;
        while (session.CanUndo)
        {
            session.Undo();
            undone++;
        }

        Assert.Equal(PartEditSession.UndoLimit, undone);
        Assert.Equal("d4", session.Draft.Description);
    }

    [Fact]
    public async Task AReadOnlyLibrary_TakesNoEdit_AndNoSave()
    {
        var library = Samples.Service();
        var session = new PartEditSession(Fuse(), new LibraryPartTarget(library, "acme"));

        Assert.True(session.IsReadOnly);
        Assert.False(session.Apply(PartEdits.Description("x")));
        Assert.False((await session.SaveAsync()).Succeeded);
        Assert.Empty(library.SavedParts);
    }

    [Fact]
    public async Task AnError_StopsTheSave_AndSaysTheFirstError()
    {
        var (session, library) = InMyLibrary(Fuse());
        session.Apply(PartEdits.PartNumber(" "));

        var result = await session.SaveAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(LibraryStrings.CheckMpnEmpty, result.Message);
        Assert.Contains(session.Checks, c => c is { Severity: PartCheckSeverity.Error, Field: "mpn" });
        Assert.Empty(library.SavedParts);
    }

    [Fact]
    public async Task ASaveToALibrary_WritesThePart_RaisesTheRevision_AndMakesItTheBaseline()
    {
        var (session, library) = InMyLibrary(Fuse());
        session.Apply(PartEdits.Description("Blade fuse 20 A"));

        var result = await session.SaveAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(("user.local", "Blade fuse 20 A"), (library.SavedParts.Single().Source, library.SavedParts.Single().Part.Description));
        Assert.Equal(2, session.Baseline.Revision);
        Assert.False(session.IsDirty);
        Assert.True(session.CanUndo); // the history is kept
    }

    [Fact]
    public async Task AStepCanStopTheSave_BeforeTheTargetWrites()
    {
        var (session, library) = InMyLibrary(Fuse());
        session.Apply(PartEdits.Description("x"));
        var asked = new List<PartSaveContext>();

        var result = await session.SaveAsync([new ChecksStep(), new Asking(asked, PartSaveResult.Stopped(string.Empty))]);

        Assert.False(result.Succeeded);
        Assert.Equal(string.Empty, result.Message); // the user's Cancel
        Assert.Equal("x", Assert.Single(asked).Draft.Description);
        Assert.Equal(Fuse(), asked[0].Previous);
        Assert.Empty(library.SavedParts);
    }

    private sealed class Asking(List<PartSaveContext> seen, PartSaveResult answer) : IPartSaveStep
    {
        public Task<PartSaveResult> RunAsync(PartSaveContext context, PartEditSession session)
        {
            seen.Add(context);
            return Task.FromResult(answer);
        }
    }

    [Fact]
    public async Task ASaveToTheProject_AddsANewPart_ThenUpdatesIt_OneUndoStepEach()
    {
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);
        var session = new PartEditSession(Fuse(), new ProjectPartTarget(() => store), isNew: true);

        Assert.True((await session.SaveAsync()).Succeeded);
        Assert.True(store.Current.LocalParts.ContainsKey(Fuse().Id));
        session.Apply(PartEdits.Description("Blade fuse 20 A"));
        Assert.True((await session.SaveAsync()).Succeeded);

        Assert.Equal("Blade fuse 20 A", store.Current.LocalParts[Fuse().Id].Description);
        store.Undo();
        Assert.Equal(string.Empty, store.Current.LocalParts[Fuse().Id].Description);
    }

    [Fact]
    public async Task ASaveToTheProject_WithNoProjectOpen_IsSaid()
    {
        var session = new PartEditSession(Fuse(), new ProjectPartTarget(() => null), isNew: true);

        var result = await session.SaveAsync();

        Assert.Equal(LibraryStrings.NoProject, result.Message);
        Assert.True(session.IsDirty);
    }

    [Fact]
    public void ACheckSource_AddsItsChecks()
    {
        var session = new PartEditSession(Fuse(), new ProjectPartTarget(() => null), checkSources: [new NoRating()]);

        Assert.Contains(session.Checks, c => c.Code == "TEST_RATING");
    }

    private sealed class NoRating : IPartCheckSource
    {
        public IEnumerable<PartCheck> Check(Part part) => part.Properties.ContainsKey("ratingA") ? [] : [new PartCheck(PartCheckSeverity.Warning, "TEST_RATING", "No rated current")];
    }

    [Theory]
    [InlineData("ACME", "F-20", "acme/f-20")]
    [InlineData("  Bosch GmbH ", "0 986 / 332", "bosch-gmbh/0-986-332")]
    [InlineData("TE", "1-1418-7", "te/1-1418-7")]
    public void TheId_IsTheSlugOfMakerAndPartNumber(string maker, string number, string id) =>
        Assert.Equal(PartId.Parse(id), PartStarts.IdFor(maker, number));

    [Fact]
    public void AnEmptySlug_GivesNoId() => Assert.Null(PartStarts.IdFor("ACME", " / "));

    [Theory]
    [InlineData("electrical/protection/fuse-ato", PortKind.Blade)]
    [InlineData("electrical/relays/mini", PortKind.Blade)]
    [InlineData("electrical/lighting", PortKind.Connector)]
    public void FromASymbol_AGroupUnderFusesOrRelays_HasBladesToo(string group, PortKind kind)
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/fuse"), Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left)] };

        var part = PartStarts.All.Single(s => s.Id == "symbol").Create(new PartStartInput("ACME", "F-20", ProductGroupId.Parse(group), Symbol: symbol));

        Assert.Equal(kind, Assert.Single(part.ConnectionPoints).Kind);
    }

    [Fact]
    public void FromASymbol_APortP_APinPerSymbolPin_AndAnIdentityMap()
    {
        var symbol = new LibrarySymbol
        {
            Id = SymbolRef.Parse("dcad.iec/fuse"),
            Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(10, 0), Direction.Right)],
        };
        var start = PartStarts.All.Single(s => s.Id == "symbol");

        var part = start.Create(new PartStartInput("ACME", "F-20", ProductGroupId.Fuse, Symbol: symbol));

        var port = Assert.Single(part.ConnectionPoints);
        Assert.Equal(("P", PortKind.Blade), (port.Id, port.Kind));
        Assert.Equal(["1", "2"], port.Pins.Select(p => p.Id));
        var map = Assert.Single(part.Functions);
        Assert.Equal(("symbol", new LocalPinRef("P", "2")), (map.Id, map.Points["2"]));
        Assert.Empty(PartValidator.Validate(part).Errors);
    }

    [Fact]
    public void ACopy_KeepsEverythingButIdMakerNumberRevisionAndProvenance()
    {
        var source = Fuse() with { Description = "Blade fuse", Revision = 7, Properties = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("ratingA", "20")]) };
        var copy = PartStarts.All.Single(s => s.Id == "copy").Create(new PartStartInput("Littel", "ATO-20", ProductGroupId.Fuse, Source: source));

        Assert.Equal((PartId.Parse("littel/ato-20"), "Littel", "ATO-20", 1), (copy.Id, copy.Manufacturer, copy.Mpn, copy.Revision));
        Assert.Equal(("Blade fuse", "20"), (copy.Description, copy.Properties["ratingA"]));
        Assert.Equal("copy", copy.Provenance?.Source);
    }
}
