// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 f: functions from a library symbol (DL-09, CE §9) and *Generate box drawing* (K-04).</summary>
public sealed class FunctionToolsTests
{
    private static readonly LibrarySymbol Coil = new()
    {
        Id = SymbolRef.Parse("dcad.iec/relay-coil"),
        SourceLibrary = "dcad.base",
        Description = "Relay coil",
        Pins = [new LibrarySymbolPin("A1", new Point2(0, 7.5), Direction.Up), new LibrarySymbolPin("A2", new Point2(0, -7.5), Direction.Down)],
    };

    private static readonly LibrarySymbol Lamp = new() { Id = SymbolRef.Parse("dcad.iec/lamp"), SourceLibrary = "dcad.base", Keywords = ["bulb"] };

    private static PartEditorViewModel Editor(Part part)
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [Coil, Lamp]);
        var host = new TestHost(library);
        return new PartEditorViewModel(host, new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local")));
    }

    [Fact]
    public async Task AddFromALibrarySymbol_AddsARoleNamedAfterIt_AutoMapped_AndShowsIt()
    {
        var editor = Editor(Samples.Part("user/k", "K", "ACME", ProductGroupId.Relay, source: "user.local"));
        IReadOnlyList<LibrarySymbol>? offered = null;
        editor.PickSymbol = symbols =>
        {
            offered = symbols;
            return Task.FromResult<LibrarySymbol?>(symbols.Single(s => s.Id == Coil.Id));
        };

        await editor.AddFunctionFromSymbolAsync();
        await editor.AddFunctionFromSymbolAsync();

        Assert.Contains(offered!, s => s.Id == Lamp.Id);
        Assert.Equal(["relay-coil", "relay-coil-2"], editor.Session.Draft.Functions.Select(m => m.Id));
        Assert.Equal(new LocalPinRef("P", "1"), editor.Session.Draft.Functions[0].Points["A1"]);
        Assert.Equal(EditorSelection.Function("relay-coil-2"), editor.Selection);
        Assert.Equal(DrawingSource.ReadOnly, editor.CurrentFunction!.Source); // a bundled drawing: the copy bar (D-86)
    }

    [Fact]
    public void ThePicker_FiltersOnIdNameAndKeywords_AndPreviewsTheSelection()
    {
        var picker = new SymbolPickerViewModel([Lamp, Coil]);
        Assert.Equal([Lamp.Id, Coil.Id], picker.Rows.Select(r => r.Symbol.Id)); // by id, the first selected
        picker.Selected = picker.Rows[1];
        picker.Search = "bulb";

        Assert.Equal([Lamp.Id], picker.Rows.Select(r => r.Symbol.Id));
        Assert.Equal(Lamp.Id, picker.Selected!.Symbol.Id);
        Assert.NotNull(picker.Preview);
        picker.ChooseCommand.Execute(null);
        Assert.Equal(Lamp.Id, picker.Result!.Id);
    }

    [Fact]
    public void RoleFor_MakesARoleName_FromTheSymbolId()
    {
        var part = Samples.Part("user/x", "X", "ACME", ProductGroupId.Relay);

        Assert.Equal("relay-coil", FunctionEdits.RoleFor(part, Coil.Id));
        Assert.Equal("contact-no", FunctionEdits.RoleFor(part, SymbolRef.Parse("dcad.iec/contact_no")));
    }
}
