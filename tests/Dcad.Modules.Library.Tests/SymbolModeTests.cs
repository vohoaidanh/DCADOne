// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 f: a library symbol on its own in the same editor (K-07, D-89) and its save rules (SD-09).</summary>
public sealed class SymbolModeTests
{
    private static readonly SymbolRef Horn = SymbolRef.Parse("user.sym/horn");

    private static LibrarySymbol HornSymbol(string? source) => new()
    {
        Id = Horn,
        SourceLibrary = source,
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Horn")]),
        Graphics = [new CirclePrimitive(new Point2(0, 0), 4)],
        Pins = [new LibrarySymbolPin("1", new Point2(-7.5, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(7.5, 0), Direction.Right)],
    };

    private static Part HornPart(string? source) => Samples.Part("bosch/horn-twin", "horn-twin", "Bosch", ProductGroupId.Motor, source: source) with
    {
        Functions =
        [
            new PartFunction
            {
                Id = "horn",
                Type = FunctionTypes.BlackBox,
                Symbol = Horn,
                Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "1")), new KeyValuePair<string, LocalPinRef>("2", new("P", "2"))]),
            },
        ],
    };

    /// <summary>user.sym/horn in My library, mapped by the library part horn-twin of the same library.</summary>
    private static (FakeLibraryService Library, TestHost Host, PartEditorViewModel Editor, List<SavePreview> Asked) LibraryHorn()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog([.. library.Catalog.Parts, HornPart("user.local")], [HornSymbol("user.local")]);
        var host = new TestHost(library);
        var asked = new List<SavePreview>();
        var editor = new PartEditorViewModel(host, PartEditorOpening.OpenSymbol(host, PartEditorOpening.SymbolKeyOf("user.local", Horn)))
        {
            ConfirmSave = preview =>
            {
                asked.Add(preview);
                return Task.FromResult(true);
            },
        };
        return (library, host, editor, asked);
    }

    [Fact]
    public void EditSymbol_OpensTheSymbolTab_InTheSourceThatHoldsIt()
    {
        var (_, host, _, _) = LibraryHorn();

        Assert.True(PartEditorOpening.EditSymbol(host, "user.sym/horn"));
        Assert.False(PartEditorOpening.EditSymbol(host, "user.sym/nothing"));

        Assert.Equal("library.symbol:user.local|user.sym/horn", Assert.Single(host.Opened));
    }

    [Fact]
    public void TheSymbolMode_ShowsTheSymbolsFields_AndItsPinsAsThePinTable()
    {
        var (_, _, editor, _) = LibraryHorn();

        Assert.True(editor.IsSymbolMode);
        var section = Assert.IsType<SymbolSection>(Assert.Single(editor.VisibleSections));
        Assert.Equal("Horn", section.Fields.Single(f => f.Key == "nameEn").Value);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SymbolUsedByCount, "1", "bosch/horn-twin"), section.Fields.Single(f => f.Key == "usedBy").Value);
        Assert.EndsWith("(dcad/black-box)", section.Fields.Single(f => f.Key == "functionType").Value, StringComparison.Ordinal);
        Assert.Equal(["1", "2"], editor.Pins.Select(p => p.Pin));
        Assert.True(editor.CurrentFunction!.CanDraw);
        Assert.Equal("Horn", editor.Title);
    }

    [Fact]
    public void P9_PinsThatAreNotTheFunctionTypesPoints_OrATypeNotInTheLibrary_AreWarnings()
    {
        var checks = new FunctionTypeChecks(() => Samples.Service().Catalog);
        var points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "1")), new KeyValuePair<string, LocalPinRef>("3", new("P", "2"))]);
        var part = HornPart(null) with
        {
            Functions =
            [
                new PartFunction { Id = "x", Type = FunctionTypes.InlineConnector, Symbol = Horn, Points = points },
                new PartFunction { Id = "y", Type = FunctionTypeId.Parse("user/nothing"), Points = points },
            ],
        };

        var found = checks.Check(part).ToList();

        Assert.All(found, c => Assert.Equal(PartCheckSeverity.Warning, c.Severity));
        Assert.Equal(["PART_FUNCTION_POINTS_TYPE", "PART_FUNCTION_TYPE_UNKNOWN"], found.Select(c => c.Code));
        Assert.Empty(checks.Check(HornPart(null)));
    }

    [Fact]
    public async Task K07_RenamingAPin_RewritesTheMapsOfTheSameLibrarysParts_InTheSameSave()
    {
        var (library, _, editor, asked) = LibraryHorn();
        editor.Session.Apply(PinEdits.Rename(editor.Session.Draft, new("P", "2"), "B")!);

        Assert.True(await editor.SaveAsync());

        Assert.Equal([LibraryStrings.Format(LibraryStrings.PreviewPinRenamed, "2", "B"), LibraryStrings.Format(LibraryStrings.PreviewMapsRewritten, 1, "horn-twin")],
            Assert.Single(asked).Lines);
        Assert.Contains(("user.local", Horn), library.SavedSymbols);
        var saved = Assert.Single(library.SavedParts).Part;
        Assert.Equal(new LocalPinRef("P", "2"), saved.Functions[0].Points["B"]);
        Assert.False(saved.Functions[0].Points.ContainsKey("2"));
    }

    [Fact]
    public async Task RemovingAPinAPartMaps_RefusesTheSave()
    {
        var (library, _, editor, _) = LibraryHorn();
        editor.Session.Apply(SymbolEdits.Delete(editor.CurrentFunction!.Symbol!, SymbolItems.Of(pins: ["2"]), SymbolMode.Role));

        Assert.False(await editor.SaveAsync());

        Assert.Equal(LibraryStrings.Format(LibraryStrings.SymbolPinMapped, "2", "horn-twin"), editor.Message);
        Assert.Empty(library.SavedSymbols);
    }

    [Fact]
    public async Task AddingAPin_SavesOnlyTheSymbol_WithNoPreview()
    {
        var (library, _, editor, asked) = LibraryHorn();
        editor.KeyPressed("N", ToolModifiers.None);
        editor.PointerPressed(new Point2(0, 7.5), ToolModifiers.None, 1, 0.5);
        editor.PointerReleased(new Point2(0, 7.5), ToolModifiers.None);

        Assert.True(await editor.SaveAsync());

        Assert.Empty(asked);
        Assert.Contains(("user.local", Horn), library.SavedSymbols);
        Assert.Empty(library.SavedParts); // the carrying part is never saved
    }

    [Fact]
    public async Task AProjectSymbol_SavesInOneProjectStep_WithTheProjectsPartsFollowing()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        Assert.True(store.Execute(new Transaction("setup", [new AddLocalSymbol(HornSymbol(null)), new AddLocalPart(HornPart(null))])).Succeeded);
        host.Store = store;
        Assert.True(PartEditorOpening.EditSymbol(host, Horn.Value));

        var editor = new PartEditorViewModel(host, PartEditorOpening.OpenSymbol(host, PartEditorOpening.SymbolKeyOf(LibraryIndex.ProjectId, Horn)))
        {
            ConfirmSave = _ => Task.FromResult(true),
        };
        editor.Session.Apply(PinEdits.Rename(editor.Session.Draft, new("P", "1"), "A")!);

        Assert.True(await editor.SaveAsync());

        Assert.Equal(["A", "2"], store.Current.LocalSymbols[Horn].Pins.Select(p => p.Id));
        Assert.Equal(new LocalPinRef("P", "1"), store.Current.LocalParts[PartId.Parse("bosch/horn-twin")].Functions[0].Points["A"]);
        Assert.Equal("library.symbol:" + LibraryIndex.ProjectId + "|user.sym/horn", host.Opened.Single());
        store.Undo(1); // one project step: the symbol and the part's map together
        Assert.Equal(["1", "2"], store.Current.LocalSymbols[Horn].Pins.Select(p => p.Id));
        Assert.True(store.Current.LocalParts[PartId.Parse("bosch/horn-twin")].Functions[0].Points.ContainsKey("1"));
    }

    [Fact]
    public void NewSymbol_OpensAnEmptySymbol_InTheFirstWritableLibrary_AndRefusesATakenId()
    {
        var (_, host, _, _) = LibraryHorn();

        Assert.False(PartEditorOpening.NewSymbol(host, "user.sym/horn"));
        Assert.False(PartEditorOpening.NewSymbol(host, "dcad.iec/mine"));
        Assert.True(PartEditorOpening.NewSymbol(host, "user.sym/buzzer"));

        Assert.Equal("library.symbol:user.local|user.sym/buzzer", Assert.Single(host.Opened));
        var session = PartEditorOpening.OpenSymbol(host, "user.local|user.sym/buzzer");
        Assert.True(session.IsNew);
        Assert.Equal("buzzer", SymbolMode.SymbolOf(session.State)!.Names["en"]);
    }
}
